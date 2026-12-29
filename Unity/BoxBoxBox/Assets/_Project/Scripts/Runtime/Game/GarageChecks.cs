#if UNITY_EDITOR_WIN
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BoxBoxBox
{
    // Batch only. Enter through the shipped scene, menu callbacks and SimInput.
    public sealed class GarageChecks : MonoBehaviour
    {
        public static void Run()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/PitGarage.unity");
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!Application.isBatchMode || !System.Environment.GetCommandLineArgs().Contains("BoxBoxBox.GarageChecks.Run")) return;
            PitStopSession.NoSave = true;
            Time.captureFramerate = 45;
            new GameObject("Garage checks").AddComponent<GarageChecks>();
        }

        PitStopSession s;
        PitCar car => s.car;
        GameInput.SimInput input;
        int errors;
        float deadline;
        void Check(bool ok, string test)
        {
            Debug.Log("[NIGHT] " + (ok ? "PASS " : "FAIL ") + test);
            if (!ok) ++errors;
        }
        void Update()
        {
            if (deadline > 0 && Time.realtimeSinceStartup >= deadline) EditorApplication.Exit(5);
        }

        IEnumerator Aim(Vector3 feet, Vector3 target)
        {
            feet.y = .035f;
            var d = target - (feet + Vector3.up * s.player.standEye);
            float yaw = Mathf.Atan2(d.x,d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude) * Mathf.Rad2Deg;
            s.player.Teleport(feet,yaw);
            s.playerCamera.SetYawPitch(yaw,pitch);
            yield return new WaitForSeconds(.38f);
        }

        IEnumerator Click(bool use = false)
        {
            input.interact = !use;
            input.use = use;
            yield return null;
            input.use = input.interact = false;
            yield return new WaitForSeconds(.45f);
        }

        IEnumerator WaitPhase(SessionPhase phase)
        {
            float end = Time.time + 22f;
            while (s.Phase != phase && Time.time < end) yield return null;
            Check(s.Phase == phase, "expect " + phase + ", got " + s.Phase);
            yield return new WaitForSeconds(.45f);
        }

        IEnumerator TestRack(PitMenu menu)
        {
            var plan = new ServicePlan { Options = BayOptions.Heater | BayOptions.Gauge };
            plan.Wear[0] = 100;
            menu.StartRun(plan, 0);
            yield return WaitPhase(SessionPhase.Service);
            var slots = s.rackSlots.OrderByDescending(slot => slot.transform.position.y).Take(2).ToArray();
            foreach (var slot in slots)
            {
                var p = slot.transform.position;
                yield return Aim(p - Vector3.right * 1.05f,p);
                Check(s.hands.Target as Tire == slot.Tire && !slot.Tire.Preparation.Ready,"target cold rack");
                yield return Click();
                Check(!s.hands.PrimaryPrompt.enabled && s.hands.HandsFree,"heating blocks early pickup");
            }
            yield return new WaitForSeconds(3f);
            int picked = 0;
            foreach (var slot in slots)
            {
                var p = slot.transform.position;
                var tire = slot.Tire;
                yield return Aim(p - Vector3.right * 1.05f,p);
                Check(s.hands.PrimaryPrompt.label == "BASINCI ÖLÇ","parallel heaters finish");
                yield return Click();
                if (!tire.Preparation.Ready) yield return Click();
                Check(tire.Preparation.Ready && tire.Rack == slot,"pressure corrected");
                yield return Click();
                ++picked;
                Check(s.hands.TireCount == picked && !tire.Rack,"prepared pickup");
            }
            Check(ServicePlan.Shuffle(plan).Options == plan.Options,"equipment settings persist");
            s.ResetRound();
            yield return new WaitForSeconds(.35f);
            Check(s.hands.HandsFree && s.rackSlots.All(slot => slot.Tire && !slot.Tire.Preparation.Ready),"restocked cold wheels");
            plan.Options |= BayOptions.Inspect;
            menu.StartRun(plan,1);
            yield return WaitPhase(SessionPhase.Service);
            Check(car.Plan.NeedsInspection && !car.Serviced,"inspection pending");
            yield return Aim(new Vector3(-2.35f,0,-3.01f),s.Board.Monitor.transform.position);
            yield return Click();
            Check(!car.Plan.NeedsInspection && s.Board.Monitor.Label.text.Contains("LASTİK"),"inspect on real desk");
            foreach (var control in new[]{s.Board.Lower,s.Board.Upper})
            {
                yield return Aim(new Vector3(2.57f,0,-4.02f),control.transform.position);
                Check(s.hands.Target as GarageStation == control,"access " + control.name);
                yield return Click();
            }
            yield return new WaitForSeconds(3.1f);
            Check(s.rackSlots.All(slot => slot.Tire.Preparation.Hot),"both rows heated");
            s.ResetRound();
            yield return null;
            Check(car.Plan.NeedsInspection,"R requires a new inspection");
        }

        IEnumerator TestAir(PitMenu menu)
        {
            var plan = new ServicePlan { Options = BayOptions.Breaker };
            plan.Wear[0] = plan.Wear[1] = 100;
            menu.StartRun(plan,1);
            yield return WaitPhase(SessionPhase.Service);
            var left = car.hubs[0];
            var right = car.hubs[1];
            var here = left.transform.position - left.transform.right * .70f;
            var there = right.transform.position - right.transform.right * .70f;
            Check(!s.Air.Shared && s.Air.Active,"independent breaker");
            s.hands.TakeGun(s.gun);
            yield return Aim(here,left.NutPosition);
            yield return new WaitForSeconds(.18f);
            input.use = true;
            yield return new WaitForSeconds(1.56f);
            input.use = false;
            Check(s.Air.Tripped && left.NutTight && !s.gun.Working,"interruption under load");
            yield return new WaitForSeconds(.55f);
            yield return Click();
            Check(s.hands.HandsFree,"release disabled wrench");
            yield return Aim(new Vector3(2.07f,0,-3.68f),s.Board.Breaker.transform.position);
            yield return Click();
            Check(!s.Air.Tripped && s.Air.Pressure > .6f,"compressor repaired at switch");
            s.hands.TakeGun(s.gun);
            yield return Aim(here,left.NutPosition);
            yield return new WaitForSeconds(.2f);
            input.use = true;
            yield return new WaitForSeconds(1.68f);
            input.use = false;
            Check(!left.NutTight && !s.Air.Tripped,"repaired wrench completes without retrip");

            plan.Options = BayOptions.SharedAir;
            menu.StartRun(plan,1);
            yield return WaitPhase(SessionPhase.Service);
            var coop = s.GetComponent<CoopRig>();
            var rt = new RenderTexture(64,36,16);
            coop.Connect(rt);
            var guest = s.Guest;
            guest.cam.cam.enabled = false; // no GPU render in the input test
            yield return new WaitForSeconds(.2f);
            Check(guest && s.Air.Shared && s.Air.Spare && !s.Air.Spare.IsHeld,"second mechanic and gun");
            var second = s.Air.Spare;
            yield return Aim(second.transform.position + Vector3.back * 1.12f,second.transform.position);
            yield return Click();
            Check(s.hands.Gun == second,"spare reachable with E");
            guest.TakeGun(s.gun);
            yield return Aim(here,left.NutPosition);
            there.y = .035f;
            var d = right.NutPosition - (there + Vector3.up * guest.motor.standEye);
            float yaw = Mathf.Atan2(d.x,d.z) * Mathf.Rad2Deg;
            guest.motor.Teleport(there,yaw);
            guest.cam.SetYawPitch(yaw,-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude) * Mathf.Rad2Deg);
            yield return new WaitForSeconds(.53f);
            Check(guest.GunTarget == right && s.hands.GunTarget == left,"independent wrench targets");
            float low = 1, overlap = 0;
            input.use = true;
            for (int frame=0; frame<120; ++frame)
            {
                coop.Feed(Vector2.zero,Vector2.zero,16,frame == 0 ? 16 : 0);
                yield return null;
                if (guest.GunEngaged && s.hands.GunEngaged) overlap += Time.deltaTime;
                low = Mathf.Min(low,s.Air.Pressure);
            }
            input.use = false;
            coop.Feed(Vector2.zero,Vector2.zero,0,0);
            Check(low < .4f && overlap > .5f,$"concurrent load low={low:F2} overlap={overlap:F2}");
            Check(!left.NutTight && !right.NutTight,"independent jobs completed");
            yield return new WaitForSeconds(1.6f);
            Check(s.Air.Pressure > .99f,"reservoir refills");
            s.ResetRound();
            yield return new WaitForSeconds(.25f);
            Check(s.hands.HandsFree && guest.HandsFree && second == s.Air.Spare && !second.IsHeld,"dual reset returns both wrenches");
            coop.Disconnect();
            rt.Release();
            Destroy(rt);
        }

        IEnumerator Wing(WingSocket socket)
        {
            bool front = socket == car.FrontWing;
            var spot = socket.transform.TransformPoint(new Vector3(.44f,front ? -.055f : .19f,front ? .125f : -.11f));
            var feet = spot + socket.transform.forward * (front ? 1.02f : -1.02f);
            yield return Aim(feet,spot);
            yield return Click();
            Check(!socket.Wing && s.hands.HeldWing && s.hands.HeldWing.Damaged,"take damaged " + socket.End);
            yield return Aim(new Vector3(-1.64f,0,-3.50f),s.Board.Salvage.transform.position);
            yield return Click();
            Check(s.hands.HandsFree,"sort damaged " + socket.End);
            var spare = socket.Spare;
            var target = spare.transform.TransformPoint(front ? new Vector3(.37f,-.06f,.145f) : new Vector3(.4f,.07f,.09f));
            yield return Aim(target + Vector3.forward * 1.14f,target);
            yield return Click();
            Check(s.hands.HeldWing == spare,"retrieve " + socket.End);
            yield return Aim(feet,spot);
            yield return Click();
            Check(socket.Ready && socket.Wing == spare,"install " + socket.End);
        }

        IEnumerator Jack(JackPoint point, bool raise)
        {
            var j = s.jacks[point.axle == Axle.Front ? 0 : 1];
            var forward = point.DockForward;
            if (raise)
            {
                var approach = point.transform.position + .10f * Vector3.Cross(Vector3.up,forward);
                var rotation = Quaternion.LookRotation(-forward,Vector3.up) * Quaternion.Euler(0,4,0);
                var start = approach - forward*1.25f - rotation*j.transform.InverseTransformPoint(j.saddle.position);
                start.y = .012f;
                j.ResetTo(start,rotation);
                var feet = approach - forward*3.1f;
                yield return Aim(feet,feet + forward*2 + Vector3.up*.6f);
                s.hands.GrabJack(j);
                yield return new WaitForSeconds(.4f);
                input.move = Vector2.up*.5f;
                float end = Time.time + 2f;
                while (!j.SnapTarget && !j.DockedAt && Time.time < end) yield return null;
                input.move = Vector2.zero;
                Check(j.SnapTarget == point && !j.DockedAt,"W reaches green " + point.axle);
                yield return Click();
                input.use = true;
                yield return new WaitForSeconds(1.95f);
                input.use = false;
                Check(j.DockedAt == point && j.Lift01 >= .99f,"dock and raise " + point.axle);
                yield return Click();
                Check(s.hands.HandsFree && j.DockedAt == point && j.Lift01 >= .99f,"E lets go of raised jack " + point.axle);
            }
            else
            {
                yield return Aim(j.GripPoint-forward*.6f,j.GripPoint);
                s.hands.GrabJack(j);
                yield return new WaitForSeconds(.2f);
                input.use = true;
                yield return new WaitForSeconds(.08f);
                input.use = false;
                yield return new WaitForSeconds(1.15f);
                input.move = Vector2.down*.75f;
                yield return new WaitForSeconds(.68f);
                input.move = Vector2.zero;
                Check(!j.DockedAt && !point.Docked && j.Down,"lower " + point.axle);
                s.hands.ReleaseJack();
                j.ResetTo(new Vector3(point.axle == Axle.Front ? -3f : 3f,.02f,-1),Quaternion.identity);
            }
        }

        // Hold the jack with its saddle resting at the point plus an offset.
        IEnumerator HoldJack(FloorJack j, JackPoint point, Vector3 offset, float height = .012f)
        {
            var forward = point.DockForward;
            var rotation = Quaternion.LookRotation(-forward,Vector3.up);
            var saddle = point.transform.position + offset;
            s.hands.ReleaseJack();
            // Near the car first: the jack stops colliding with it before it goes under.
            var place = saddle - rotation*j.transform.InverseTransformPoint(j.saddle.position);
            place.y = height;
            j.ResetTo(place - forward,rotation);
            var feet = saddle - forward*1.85f;
            yield return Aim(feet,feet + forward*2 + Vector3.up*.6f);
            j.ResetTo(place,rotation);
            s.hands.GrabJack(j);
            if (height > .02f) yield break;
            // The arms decide where the handle rests. Shift the feet by the remaining gap.
            for (int i=0; i<2; i++)
            {
                yield return new WaitForSeconds(.35f);
                var gap = saddle - j.saddle.position;
                gap.y = 0;
                s.player.Teleport(s.player.transform.position + gap,s.player.transform.eulerAngles.y);
            }
            yield return new WaitForSeconds(.35f);
        }

        static float Gap(FloorJack j, JackPoint point) =>
            Vector3.ProjectOnPlane(point.transform.position - j.saddle.position,Vector3.up).magnitude;

        IEnumerator TestJackSnap(PitMenu menu)
        {
            var plan = new ServicePlan();
            plan.Wear[0] = plan.Wear[2] = 100;
            menu.StartRun(plan,1);
            yield return WaitPhase(SessionPhase.Service);
            foreach (var point in new[]{car.frontPoint,car.rearPoint})
            {
                string end = " " + point.axle;
                var j = s.jacks[point.axle == Axle.Front ? 0 : 1];
                var forward = point.DockForward;
                var side = Vector3.Cross(Vector3.up,forward);

                yield return HoldJack(j,point,-forward*.9f);
                Check(j.IsGrabbed && !j.SnapTarget && s.hands.PrimaryPrompt.label == "KRİKOYU BIRAK",$"far is not a target gap={Gap(j,point):F2}" + end);
                yield return Click();
                Check(s.hands.HandsFree && !j.DockedAt,"far E lets go" + end);

                yield return HoldJack(j,point,side*.42f - forward*.1f);
                Check(j.IsGrabbed && !j.SnapTarget,$"beside the socket is not a target gap={Gap(j,point):F2}" + end);
                yield return Click();
                Check(s.hands.HandsFree && !j.DockedAt,"wrong spot E lets go" + end);

                yield return HoldJack(j,point,-forward*.1f,.16f);
                int air = 0;
                bool early = false;
                while (j.transform.position.y > point.transform.position.y + .011f && air < 60)
                {
                    if (j.SnapTarget) early = true;
                    air++;
                    yield return null;
                }
                yield return new WaitForSeconds(.3f);
                Check(air > 2 && air < 60 && !early,$"airborne jack is not offered frames={air}" + end);
                s.hands.ReleaseJack();

                yield return HoldJack(j,point,side*.08f - forward*.14f);
                var color = new MaterialPropertyBlock();
                point.marker.GetPropertyBlock(color);
                var tint = color.GetColor("_Color");
                Check(j.SnapTarget == point && !j.DockedAt && tint.g > .9f && tint.r < .4f && s.hands.MainPrompt.label == "KRİKOYU HİZALA",
                    $"green target waits for E gap={Gap(j,point):F2}" + end);

                // Something standing only where the frame would end up.
                var frame = j.GetComponent<BoxCollider>();
                var nose = j.transform.TransformPoint(frame.center - Vector3.forward*(frame.size.z*.5f));
                float ahead = Vector3.Dot(nose - j.saddle.position,forward);
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.transform.localScale = Vector3.one*.05f;
                var spot = point.transform.position + forward*(ahead-.045f);
                spot.y = nose.y;
                block.transform.position = spot;
                yield return null;
                yield return null;
                Check(!j.SnapTarget && !j.DockedAt,"obstacle in the dock pose blocks it" + end);
                Destroy(block);
                yield return new WaitForSeconds(.1f);
                Check(j.SnapTarget == point,"clear again" + end);

                float before = Gap(j,point), widest = 0, last = before;
                input.interact = true;
                yield return null;
                input.interact = false;
                Check(j.DockedAt == point && j.IsGrabbed && Gap(j,point) > before*.7f,"E starts from rest" + end);
                for (int i=0; i<20; i++)
                {
                    yield return null;
                    widest = Mathf.Max(widest,last - Gap(j,point));
                    last = Gap(j,point);
                }
                Check(last < .003f && widest < before*.5f && Vector3.Angle(-j.transform.forward,forward) < .5f && j.Down,
                    $"glides onto the socket from {before:F2}, widest step {widest:F3}" + end);

                input.move = Vector2.down*.75f;
                yield return new WaitForSeconds(.2f);
                Check(j.IsGrabbed && !j.DockedAt && !j.SnapTarget && !point.Docked,"S cancels" + end);
                input.move = Vector2.zero;
                yield return Click();
                Check(s.hands.HandsFree && !j.DockedAt,"E lets go after cancel" + end);

                yield return HoldJack(j,point,-forward*.2f);
                input.move = Vector2.up;
                yield return new WaitForSeconds(1.4f);
                Check(!j.DockedAt && j.SnapTarget == point && Gap(j,point) < .05f,$"W stops at the socket without docking gap={Gap(j,point):F3}" + end);
                input.move = Vector2.zero;
                yield return new WaitForSeconds(.5f);
                Check(!j.DockedAt && j.SnapTarget == point,$"still green after W gap={Gap(j,point):F3}" + end);
                s.hands.ReleaseJack();
                j.ResetTo(new Vector3(point.axle == Axle.Front ? -3f : 3f,.02f,-1),Quaternion.identity);
            }
        }

        IEnumerator Nut(WheelHub hub, bool tighten)
        {
            yield return Aim(hub.transform.position - hub.transform.right*.7f,hub.NutPosition);
            s.hands.TakeGun(s.gun);
            yield return new WaitForSeconds(.5f);
            input.use = true;
            yield return new WaitForSeconds(1.68f);
            input.use = false;
            yield return new WaitForSeconds(.45f);
            Check(hub.NutTight == tighten,hub.cornerName + (tighten ? " tight" : " loose"));
            s.hands.ClearHands();
            s.gun.transform.position = s.gun.body.position = new Vector3(3f,.3f,-2f);
        }

        IEnumerator Wheel(WheelHub hub)
        {
            yield return Nut(hub,false);
            var feet = hub.transform.position - hub.transform.right*.70f;
            yield return Aim(feet,hub.transform.position);
            yield return Click();
            Check(s.hands.TireCount == 1 && !hub.Tire,"remove " + hub.cornerName);
            yield return Aim(new Vector3(-1.64f,0,-3.50f),s.Board.Salvage.transform.position);
            yield return Click();
            Check(s.hands.HandsFree,"sort worn " + hub.cornerName);
            var slot = s.rackSlots.Where(r => r.Tire).OrderByDescending(r => r.transform.position.y).First();
            var wheel = slot.Tire;
            yield return Aim(slot.transform.position-Vector3.right*1.05f,slot.transform.position);
            if (wheel.Preparation != null && wheel.Preparation.Cold)
            {
                yield return Click();
                yield return new WaitForSeconds(3.1f);
            }
            if (wheel.Preparation != null && !wheel.Preparation.Ready) yield return Click();
            if (wheel.Preparation != null && !wheel.Preparation.Ready) yield return Click();
            yield return Click();
            Check(s.hands.stack.Top == wheel,"fresh wheel pickup");
            yield return Aim(feet,hub.transform.position);
            yield return Click();
            Check(hub.Tire == wheel && !hub.Fitting,"mount " + hub.cornerName);
            yield return Nut(hub,true);
            Check(hub.GunAction == 0,"completed hub locked");
        }

        IEnumerator TestSeries(PitMenu menu)
        {
            Random.InitState(3721);
            var first = new ServicePlan { Front = true, Fuel = 20, Options = BayOptions.Heater | BayOptions.Gauge };
            first.Wear[1] = 100;
            first.Wear[2] = 80;
            menu.StartRun(first,3);
            var pool=s.SpawnedTires.ToArray();
            uint generation=s.BayGeneration;
            int total = 0;
            float seconds = 0;
            for (int n=1; n<=3; n++)
            {
                yield return WaitPhase(SessionPhase.Service);
                var jobs = car.Plan;
                Debug.Log("[NIGHT] order " + n + " " + jobs.Summary());
                Check(s.CarNumber == n && s.hands.HandsFree && s.rackSlots.All(slot => slot.Tire),"stock and next car " + n);
                Check(s.BayGeneration==generation+n-1 && pool.SequenceEqual(s.SpawnedTires) &&
                    pool.Distinct().Count()==PitLayout.TireCount,"stable series IDs and one generation per order "+n);
                Check(car.hubs.All(h=>h.Tire && h.NutTight && h.Tire.MountedOn==h && !h.Fitting) &&
                    s.rackSlots.All(r=>r.Tire && !r.Tire.IsWorn && r.Tire.Rack==r),
                    "secured hubs and recycled stock "+n);
                if (jobs.Front) yield return Wing(car.FrontWing);
                if (jobs.Rear) yield return Wing(car.RearWing);
                if (jobs.Refuel)
                {
                    var can = car.Fuel;
                    var pos = can.transform.position;
                    yield return Aim(pos+Vector3.forward*1.1f,pos+Vector3.up*.25f);
                    yield return Click();
                    yield return Aim(can.Inlet.position+Vector3.back*1.05f,can.Inlet.position);
                    input.use = true;
                    yield return new WaitForSeconds(5.2f);
                    input.use = false;
                    yield return new WaitForSeconds(.42f);
                    Check(can.Full && !can.Connected, "complete fuel");
                    yield return Aim(new Vector3(0,0,-2.4f),new Vector3(.12f,0,-1.2f));
                    if (s.hands.HeldFuel) yield return Click();
                    Check(s.hands.HandsFree,"set can down");
                }
                bool front = jobs.Replace(0) || jobs.Replace(1);
                bool rear = jobs.Replace(2) || jobs.Replace(3);
                if (front) yield return Jack(car.frontPoint,true);
                if (rear) yield return Jack(car.rearPoint,true);
                for (int i=0; i<4; i++)
                    if (jobs.Replace(i)) yield return Wheel(car.hubs[i]);
                if (front) yield return Jack(car.frontPoint,false);
                if (rear) yield return Jack(car.rearPoint,false);
                yield return Aim(new Vector3(0,0,-2.8f),car.boxPosition);
                yield return WaitPhase(SessionPhase.Results);
                total += jobs.Jobs;
                seconds += s.PitTime;
                Check(s.JobsDone == total && Mathf.Abs(s.SeriesTime-seconds) < .01f && s.AnotherCar == (n < 3),
                    $"series {n} totals jobs={s.JobsDone}/{total}, elapsed={s.SeriesTime:F2}/{seconds:F2}");
                if (s.Phase != SessionPhase.Results) yield break;
            }
        }

        IEnumerator Start()
        {
            deadline = Time.realtimeSinceStartup + 125f;
            s = PitStopSession.I;
            GameInput.Sim = input = new GameInput.SimInput();
            yield return null;
            s.gameObject.AddComponent<SteamPit>();
            var menu = s.gameObject.AddComponent<PitMenu>();
            yield return null;
            yield return null;
            Check(menu.Visible && s.Paused, "menu boot");
            var plan = new ServicePlan { Fuel = 40, Options=BayOptions.Heater | BayOptions.Gauge |
                BayOptions.SharedAir | BayOptions.Breaker };
            menu.StartRun(plan, 0);
            AudioListener.volume = 0;
            plan.Front = true;
            yield return WaitPhase(SessionPhase.Service);
            Check(!menu.Visible && car.Plan.Jobs == 1 && car.NeedsFuel && car.FrontWing.Ready && car.RearWing.Ready, "fuel order copied");
            Check(car.hubs.All(h => !h.Tire.IsWorn && h.GunAction == 0) &&
                !car.FrontWing.GetInteractPrompt(s.hands).enabled, "healthy parts protected");
            var can = car.Fuel;
            var p = can.transform.position;
            yield return Aim(p + Vector3.forward * 1.1f, p + Vector3.up * .25f);
            yield return Click();
            Check(s.hands.HeldFuel == can && Mathf.Abs(can.Level - .4f) < .01f, "pickup and initial fuel");
            p = can.Inlet.position;
            yield return Aim(p + Vector3.back * 1.05f, p);
            input.use = true;
            yield return new WaitForSeconds(.8f);
            Check(can.Connected && !can.Full && car.Phase == CarPhase.Stopped, "partial fuel holds departure");
            yield return new WaitForSeconds(3.5f);
            input.use = false;
            yield return WaitPhase(SessionPhase.Results);
            Check(s.SeriesTime > 0 && s.JobsDone == 1 && s.AnotherCar, "fuel result");
            var pool=s.SpawnedTires.ToArray();
            var hostPosition=s.player.transform.position;
            var ready=s.rackSlots[1].Tire;
            var prep=ready.Preparation;
            Check(prep!=null && s.Air.Shared && s.Air.Active,"series equipment available before first tire order");
            prep?.Advance();
            var partner=s.GetComponent<CoopRig>();
            var target=new RenderTexture(64,36,16);
            partner.Connect(target);
            s.Guest.cam.cam.enabled=false;
            var wrench=s.Air.Spare;
            if(wrench) s.Guest.TakeGun(wrench);
            yield return new WaitForSeconds(3.1f);
            prep?.Advance(); // slot 1 is already at the target pressure
            Check(prep!=null && prep.Ready,"prepared during intermission");
            while(s.Phase==SessionPhase.Results && s.Intermission>.14f) yield return null;
            var flying=s.rackSlots[0].Tire;
            flying.SetWorn(true);
            flying.transform.position=new Vector3(0,1.25f,-2.8f);
            flying.SetFree(Vector3.up*2.4f,Vector3.zero,true);
            yield return WaitPhase(SessionPhase.WaitingForCar);
            Check(flying.State==TireState.Free && flying.IsWorn && !flying.Rack && !s.rackSlots[0].Tire,
                "airborne wheel keeps its identity and vacated cradle stays empty");
            yield return WaitPhase(SessionPhase.Service);
            Check(s.CarNumber == 2 && (!car.Plan.Refuel || car.Plan.Jobs > 1) &&
                pool.SequenceEqual(s.SpawnedTires) && s.hands.HeldFuel==can && !can.Connected &&
                Mathf.Abs(can.Level-car.Plan.Fuel*.01f)<.01f, "held can remains, vehicle fuel replaced");
            Check(ready.Preparation==prep && prep!=null && prep.Ready && s.rackSlots[1].Tire==ready,
                "heat and measured pressure preserved");
            Check(Vector3.ProjectOnPlane(s.player.transform.position-hostPosition,Vector3.up).sqrMagnitude<.04f,
                "no intermission teleport");
            Check(wrench && s.Air.Spare==wrench && s.Guest.Gun==wrench && wrench.IsHeld,"guest retains shared wrench");
            partner.Disconnect();
            Check(!s.Guest && wrench && !wrench.IsHeld && s.hands.HeldFuel==can,"disconnect releases only guest equipment");
            target.Release();
            Destroy(target);
            s.ResetRound();
            Check(s.CarNumber==1 && s.JobsDone==0 && s.SeriesTime==0 && s.hands.HandsFree &&
                s.rackSlots.All(r=>r.Tire && r.Tire.Preparation?.Cold==true) && s.Air.Pressure==1 && !s.Air.Tripped,
                "full reset clears retained preparation and totals");

            menu.StartRun(new ServicePlan { Rear = true }, 1);
            yield return WaitPhase(SessionPhase.Service);
            var rear = car.RearWing;
            Check(!rear.Ready && rear.Wing.Damaged && car.FrontWing.Ready && !car.NeedsFuel, "rear only");
            var spot = rear.transform.TransformPoint(new Vector3(.44f,.19f,-.11f));
            var standing = spot - rear.transform.forward * 1.02f;
            yield return Aim(standing,spot);
            yield return Click();
            Check(!rear.Wing && s.hands.HeldWing && s.hands.HeldWing.Damaged, "remove rear");
            yield return Aim(new Vector3(-1.64f,0,-3.50f),s.Board.Salvage.transform.position);
            yield return Click();
            Check(s.hands.HandsFree,"damaged rear wing separated");
            var spare = rear.Spare;
            p = spare.transform.TransformPoint(new Vector3(.4f,.07f,.09f));
            yield return Aim(p + Vector3.forward * 1.14f,p);
            yield return Click();
            Check(s.hands.HeldWing == spare, "pick rear spare");
            yield return Aim(standing,spot);
            yield return Click();
            Check(rear.Ready && rear.Wing == spare, "install rear spare");
            yield return WaitPhase(SessionPhase.Results);
            Check(s.JobsDone == 1 && !s.AnotherCar, "single stop finished");

            var wear = new ServicePlan { Front = true, Rear = true, Fuel = 60 };
            wear.Wear[0] = 74;
            wear.Wear[3] = 75;
            menu.StartRun(wear, 3);
            yield return WaitPhase(SessionPhase.Service);
            Check(car.Plan.Jobs == 3 && !car.NeedsFuel && car.hubs[3].Tire.IsWorn &&
                !car.hubs[0].Tire.IsWorn && !car.FrontWing.Ready && !car.RearWing.Ready, "combined damage and boundaries");
            yield return TestRack(menu);
            yield return TestAir(menu);
            yield return TestJackSnap(menu);
            yield return TestSeries(menu);
            s.PrepareCrewGarage();
            var staged=s.SpawnedTires.ToArray();
            uint beforePark=s.BayGeneration;
            s.hands.TakeGun(s.gun);
            yield return new WaitForSeconds(s.arriveDelay+1f);
            Check(s.Phase==SessionPhase.Preparation && car.Phase==CarPhase.Away && car.Plan==null &&
                !s.AdmitCrewCar(wear,CrewStage.Parking) && s.BayGeneration==beforePark,
                "prep suppresses classic countdown and rolling admission");
            Check(s.AdmitCrewCar(wear,CrewStage.Service) && !s.AdmitCrewCar(wear,CrewStage.Service),
                "admit one parked car");
            yield return WaitPhase(SessionPhase.Service);
            Check(s.hands.Gun==s.gun && s.gun.IsHeld && staged.SequenceEqual(s.SpawnedTires) &&
                s.BayGeneration==beforePark+1 && car.Plan.Jobs==3 && car.hubs[3].Tire.IsWorn &&
                !car.hubs[0].Tire.IsWorn && !s.AnotherCar,"same inventory with actual park damage");
            menu.StartRun(null, 0);
            yield return WaitPhase(SessionPhase.Service);
            Check(!s.Board.gameObject.activeSelf && !s.Air.Active && !s.Air.Shared,"garage controls hidden for classic");
            Check(car.Plan == null && car.hubs.All(h => h.Tire.IsWorn) && car.FrontWing.Ready &&
                car.RearWing.Ready && !car.NeedsFuel && s.JobsDone == 0, "classic reset");
            GameInput.Sim = null;
            Debug.Log("[NIGHT] finished errors=" + errors);
            EditorApplication.Exit(errors == 0 ? 0 : 3);
        }
    }
}
#endif
