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

        IEnumerator Start()
        {
            deadline = Time.realtimeSinceStartup + 95f;
            s = PitStopSession.I;
            GameInput.Sim = input = new GameInput.SimInput();
            yield return null;
            s.gameObject.AddComponent<SteamPit>();
            var menu = s.gameObject.AddComponent<PitMenu>();
            yield return null;
            yield return null;
            Check(menu.Visible && s.Paused, "menu boot");
            var plan = new ServicePlan { Fuel = 40 };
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
            yield return WaitPhase(SessionPhase.Service);
            Check(s.CarNumber == 2 && (!car.Plan.Refuel || car.Plan.Jobs > 1) &&
                s.rackSlots.All(slot => slot.Tire) && s.hands.HandsFree, "endless different order and fresh stock");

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
