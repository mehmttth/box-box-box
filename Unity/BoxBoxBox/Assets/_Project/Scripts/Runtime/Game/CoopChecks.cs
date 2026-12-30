#if UNITY_EDITOR_WIN
using System.Collections;
using System.Linq;
using Steamworks;
using UnityEngine;
using UnityEditor;

namespace BoxBoxBox
{
    // Offline play-mode checks. No Steam login, matchmaking or live network packets.
    public sealed class CoopChecks : MonoBehaviour
    {
        public static void Run()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/PitGarage.unity");
            EditorApplication.EnterPlaymode();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!Application.isBatchMode || !System.Environment.GetCommandLineArgs().Contains("BoxBoxBox.CoopChecks.Run")) return;
            PitStopSession.NoSave = true;
            Time.captureFramerate = 45;
            new GameObject("Offline duo").AddComponent<CoopChecks>();
        }

        int failures, checks;
        PitStopSession s;
        SteamPit link;
        PlayerHands Host => s.hands;
        PlayerHands Guest => s.Guest;
        GameInput.SimInput sim;
        float deadline;
        readonly CSteamID user = new(76561198000000001ul);
        void Update()
        {
            if (deadline > 0 && Time.realtimeSinceStartup > deadline) EditorApplication.Exit(5);
        }
        void Check(bool ok, string label)
        {
            checks++;
            if (!ok) failures++;
            Debug.Log("[DUO] " + (ok ? "PASS " : "FAIL ") + label);
        }

        void Feed(int held=0, float forward=0)
        {
            var msg = new byte[18];
            msg[0] = (byte)held;
            System.BitConverter.GetBytes(forward).CopyTo(msg,6);
            link.ApplyInput(msg);
        }

        IEnumerator Connect()
        {
            link.ChangePeer(user);
            Feed();
            Guest.cam.cam.enabled = false;
            yield return new WaitForSeconds(.25f);
            Check(Guest != Host && Guest.cam.cam.targetTexture && Guest.motor.Controls.Remote,"guest rig and controller");
        }

        void FacePair()
        {
            Host.motor.Teleport(new Vector3(0,.04f,-2.9f),0);
            Host.cam.SetYawPitch(0,6);
            Guest.motor.Teleport(new Vector3(0,.04f,-1.45f),180);
            Guest.cam.SetYawPitch(180,6);
        }

        IEnumerator Helmet(bool hostWears, bool longWait, int action)
        {
            s.ResetRound();
            var rig = s.GetComponent<CoopRig>();
            rig.LongRescue = longWait;
            FacePair();
            yield return new WaitForSeconds(.35f);
            var wearer = hostWears ? Host : Guest;
            var helper = hostWears ? Guest : Host;
            var wheel = s.rackSlots[0].Tire;
            int original = wheel.tireRenderer.gameObject.layer;
            var forward = wearer.transform.forward;
            wheel.transform.position = wearer.motor.head.position + forward*.55f;
            wheel.SetFree(-forward*4,Vector3.zero,true,helper.GetComponent<CharacterController>());
            rig.TryLand(wheel,wearer);
            yield return new WaitForSeconds(.35f);
            string tag = (hostWears ? "host" : "guest") + (longWait ? " 5s" : " 2s") + " mode=" + action;
            Check(wheel.State==TireState.OnHelmet && !wheel.centerLock.gameObject.activeSelf, "land "+tag);
            wheel.Interact(helper);
            Check(helper.HandsFree && !wheel.GetInteractPrompt(helper).enabled,"no regular pickup "+tag);
            if (action==1)
            {
                Check(helper.Target is Teammate && helper.PrimaryPrompt.enabled,"E rescue target "+tag);
                if (helper == Host) sim.interact=true; else Feed(8);
                yield return null;
                sim.interact=false;
                Feed();
                yield return new WaitForSeconds(.12f);
            }
            else if (action==2) link.EndPeer();
            else
            {
                yield return new WaitForSeconds(longWait ? 4.35f : 1.4f);
                Check(wheel.State==TireState.OnHelmet,"holds until deadline "+tag);
                yield return new WaitForSeconds(.45f);
            }
            Check(wheel && wheel.State==TireState.Free && !wheel.body.isKinematic &&
                wheel.tireRenderer.gameObject.layer==original && wheel.centerLock.gameObject.activeSelf &&
                Host.HandsFree && !wheel.transform.parent, "same released wheel "+tag);
            Check(FindObjectsByType<Tire>().Length == s.rackSlots.Length+4,"stock unchanged "+tag);
            if (!Guest) yield return Connect();
        }

        IEnumerator Help()
        {
            sim.interact = true;
            yield return null;
            sim.interact = false;
            yield return new WaitForSeconds(.24f);
        }

        // The guest only sends keys. The host's jack decides and moves.
        IEnumerator GuestJack()
        {
            var jack = s.jacks[0];
            var point = s.car.frontPoint;
            var forward = point.DockForward;
            var rotation = Quaternion.LookRotation(-forward,Vector3.up);
            var saddle = point.transform.position - forward*1.1f;
            var start = saddle - rotation*jack.transform.InverseTransformPoint(jack.saddle.position);
            start.y = .012f;
            jack.ResetTo(start,rotation);
            var feet = saddle - forward*1.85f;
            feet.y = .04f;
            float yaw = Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg;
            Guest.motor.Teleport(feet,yaw);
            Guest.cam.SetYawPitch(yaw,20);
            yield return new WaitForSeconds(.2f);
            jack.Interact(Guest);
            float end = Time.time + 3;
            while (!jack.SnapTarget && !jack.DockedAt && Time.time < end) { Feed(0,.5f); yield return null; }
            Feed();
            jack.Interact(Host);
            Check(jack.SnapTarget==point && !jack.DockedAt && jack.Holder==Guest && Host.HandsFree,"guest reaches green, host cannot take over");
            Feed(8);
            yield return null;
            Feed();
            yield return new WaitForSeconds(.45f);
            Check(jack.DockedAt==point && jack.Holder==Guest && jack.Down,"guest E seats the host's jack");
            Feed(8);
            yield return null;
            Feed();
            yield return new WaitForSeconds(.2f);
            Check(Guest.HandsFree && jack.DockedAt==point,"second guest E only lets go");
        }

        IEnumerator PartnerActions()
        {
            s.ResetRound();
            FacePair();
            yield return new WaitForSeconds(.32f);
            var other = Guest.GetComponent<Teammate>();
            var before = Guest.transform.position;
            yield return Help();
            Check((before-Guest.transform.position).magnitude > .1f,"nudge through controller");
            FacePair();
            Guest.motor.SlipOnOil();
            yield return new WaitForSeconds(.55f);
            Check(Guest.motor.Fallen,"co-op stumble");
            var aim = Guest.motor.head.position - Host.motor.head.position;
            Host.cam.SetYawPitch(0,-Mathf.Atan2(aim.y,aim.z)*Mathf.Rad2Deg+6);
            yield return new WaitForSeconds(.24f);
            Check(Host.Target as Teammate == other && Host.PrimaryPrompt.enabled,"assist aim " + Host.PrimaryPrompt.label);
            yield return Help();
            Check(!Guest.motor.Fallen,"E assists before timeout");
            Guest.motor.SlipOnOil();
            yield return new WaitForSeconds(2.25f);
            Check(!Guest.motor.Fallen,"stumble timeout");

            FacePair();
            var tools = FindObjectsByType<PressureTool>();
            var foam = tools.First(t => t.IsFoam);
            foam.Interact(Host);
            sim.use = true;
            yield return new WaitForSeconds(.75f);
            Check(foam.Spraying && other.Foamy,"foam hit");
            yield return new WaitForSeconds(3.78f);
            sim.use = false;
            Check(foam.Tangled,"sustained spray tangles hose");
            FacePair(); // move back into reach after the nozzle's recoil
            yield return new WaitForSeconds(.27f);
            Check(Guest.Target is Teammate && Guest.PrimaryPrompt.enabled,"hose aim " + Guest.PrimaryPrompt.label);
            Feed(8);
            yield return null;
            Feed();
            yield return new WaitForSeconds(.23f);
            Check(!foam.Tangled,"other player frees hose");
            Host.ClearHands();
            yield return new WaitForSeconds(1.32f);
            Check(!other.Foamy,"visor clears");
            FacePair();
            yield return new WaitForSeconds(.29f);
            tools.First(t => !t.IsFoam).Interact(Host);
            before = Guest.transform.position;
            sim.use = true;
            yield return new WaitForSeconds(.86f);
            sim.use = false;
            Check((Guest.transform.position-before).magnitude > .15f,"air pushes partner");
            Host.ClearHands();
            FacePair();
            Guest.TakeWing(s.car.FrontWing.Spare);
            yield return new WaitForSeconds(.55f);
            yield return Help();
            Check(other.Assistant && Host.GetComponent<Teammate>().Supporting==Guest && Guest.HeldWing,"E wing support, one owner");
            Host.motor.Teleport(new Vector3(0,.04f,-4.4f),0);
            yield return new WaitForSeconds(.23f);
            Check(!other.Assistant && Guest.HeldWing,"wing support breaks by distance");
            s.ResetRound();
            FacePair();
            Guest.TakeGun(s.gun);
            yield return new WaitForSeconds(.5f);
            // Inject just the overheat stimulus, then exercise the normal E rescue.
            typeof(WheelGun).GetProperty("Heat").SetValue(s.gun,1f);
            typeof(WheelGun).GetProperty("Overheated").SetValue(s.gun,true);
            yield return new WaitForSeconds(.13f);
            yield return Help();
            Check(!s.gun.Overheated && Guest.Gun == s.gun,"E clears jam without transferring ownership");
            s.ResetRound();
        }

        IEnumerator CatchGun()
        {
            s.ResetRound();
            Host.motor.Teleport(new Vector3(0,.04f,-3.85f),0);
            Host.cam.SetYawPitch(0,-5);
            Guest.motor.Teleport(new Vector3(0,.04f,-1.15f),180);
            Guest.cam.SetYawPitch(180,5);
            var gun=s.gun;
            Host.TakeGun(gun);
            yield return new WaitForSeconds(.4f);
            sim.throwKey=true;
            yield return new WaitForSeconds(.35f);
            sim.throwKey=false;
            yield return null;
            Check(gun.Flying && !gun.IsHeld && Host.HandsFree,"Q launches the same wrench");
            gun.Interact(Host);
            Check(Host.HandsFree,"launcher cannot take back Q immediately");
            float deadline=Time.time+.55f;
            while(gun.Flying && Guest.ActionItem!=gun && Time.time<deadline) yield return null;
            Check(gun.Flying && Guest.ActionItem==gun && Guest.PrimaryPrompt.label=="TABANCAYI YAKALA",
                "guest E prompt on incoming wrench");
            if(gun.Flying && Guest.ActionItem==gun)
            {
                var wall=new GameObject("Catch occluder").AddComponent<BoxCollider>();
                wall.size=new Vector3(.55f,.55f,.04f);
                wall.transform.position=(Guest.cam.cam.transform.position+gun.body.worldCenterOfMass)*.5f;
                Physics.SyncTransforms();
                gun.Interact(Guest);
                Check(Guest.HandsFree && gun.Flying,"recheck obstruction at claim");
                wall.enabled=false;
                Destroy(wall.gameObject);
                Feed(8);
                yield return null;
                Feed();
                yield return null;
                gun.Interact(Host);
                Check(gun.JustCaught && Guest.Gun==gun && Host.HandsFree && gun.body.isKinematic &&
                    gun.transform.parent==Guest.gunHold && gun.colliders.All(c=>!c.enabled),
                    "one owner and no colliders after E catch");
            }
            link.EndPeer();
            Check(!gun.IsHeld && !gun.transform.parent,"disconnect releases caught tool");
            yield return Connect();
            s.ResetRound();
        }

        IEnumerator Start()
        {
            deadline = Time.realtimeSinceStartup + 75;
            s = PitStopSession.I;
            GameInput.Sim = sim = new GameInput.SimInput();
            yield return null;
            link = s.gameObject.AddComponent<SteamPit>();
            link.enabled = false;
            var menu = s.gameObject.AddComponent<PitMenu>();
            yield return null;
            yield return null;
            var plan = new ServicePlan { Fuel=40, Front=true };
            plan.Wear[0] = 100;
            menu.StartRun(plan,1);
            AudioListener.volume = 0;
            yield return new WaitForSeconds(.25f);
            Check(!menu.Visible && !s.Paused,"menu starts service");
            Check(SteamPit.Protocol == "pit-duo-05" && SteamPit.Compatible(SteamPit.Protocol,SteamPit.BuildId)
                && !SteamPit.Compatible("pit-duo-04",SteamPit.BuildId)
                && !SteamPit.Compatible(SteamPit.Protocol,"old") && !SteamPit.Compatible(SteamPit.Protocol,"")
                && !SteamPit.Compatible("pit-duo-03",SteamPit.BuildId) && !SteamPit.Compatible("pit-duo-02",SteamPit.BuildId),
                "version and protocol gate");
            const string seat = "e13be78267b14b1686d1ef9411083074";
            Check(SteamPit.ReadSeat(seat+"0",out var joined,out var ready) && joined==seat && !ready &&
                SteamPit.ReadSeat(seat+"1",out var same,out ready) && same==seat && ready &&
                !SteamPit.ReadSeat(seat+"2",out _,out _) && !SteamPit.ReadSeat(null,out _,out _) &&
                !SteamPit.ReadSeat(new string('!',32)+"1",out _,out _),"lobby seat and readiness metadata");
            var image = new Texture2D(CoopView.Width,CoopView.Height,TextureFormat.RGB24,false);
            var jpeg = image.EncodeToJPG(52);
            Destroy(image);
            link.ChangePeer(user);
            Check(link.Decode(1,jpeg),"first frame survives roster initialization");
            link.ChangePeer(user);
            Check(!link.Decode(1,jpeg) && !link.Decode(5,new byte[6]) && link.Decode(2,jpeg),"stale and malformed frames ignored");
            link.EndPeer();
            Check(!link.Decode(3,jpeg),"no frames after departure");
            link.ChangePeer(user);
            Check(link.Decode(1,jpeg),"sequence restarts on rejoin");
            link.EndPeer();

            int mask = s.playerCamera.cam.cullingMask;
            yield return Connect();
            var torso = Guest.transform.Find("Pit suit/Overalls");
            var before = torso.position;
            var home = Host.transform.position;
            for(int i=0;i<14;i++){Feed(0,1);yield return null;}
            Feed();
            Check(Vector3.Distance(torso.position,before) > .10f && Vector3.Distance(home,Host.transform.position)<.08f,
                "remote movement and animated body, stationary host");
            Check(Guest.cam.cam.cullingMask == MechanicLayers.GuestMask(mask) &&
                s.playerCamera.cam.cullingMask == MechanicLayers.HostMask(mask), "camera layers");
            float end = Time.time + 18;
            while(s.Phase!=SessionPhase.Service && Time.time<end) yield return null;
            var wheel = s.rackSlots[0].Tire;
            wheel.Interact(Guest);
            wheel.Interact(Host);
            Check(Guest.TireCount==1 && Host.HandsFree && Guest.stack.Top==wheel,"wheel exclusive");
            link.EndPeer();
            Check(!Guest && wheel.State==TireState.Free && s.playerCamera.cam.cullingMask==mask,"leave returns wheel and mask");
            yield return Connect();
            var jack = s.jacks[0];
            jack.Interact(Guest);
            jack.Interact(Host);
            Check(jack.Holder==Guest && Host.HandsFree,"jack exclusive");
            link.EndPeer();
            Check(!jack.IsGrabbed,"leave releases jack");
            yield return Connect();
            var can = s.car.Fuel;
            can.Interact(Guest);
            can.Interact(Host);
            Check(Guest.HeldFuel==can && Host.HandsFree,"fuel exclusive");
            link.EndPeer();
            yield return new WaitForSeconds(.5f);
            Check(!can.Connected && can.GetInteractPrompt(Host).enabled,"leave returns fuel");
            yield return Connect();
            var gun = s.gun;
            gun.Interact(Guest);
            gun.Interact(Host);
            Check(Guest.Gun == gun && Host.HandsFree,"wrench exclusive");
            var hub = s.car.hubs[0];
            var feet = hub.transform.position - hub.transform.right*.7f;
            feet.y = .035f;
            var d = hub.NutPosition - (feet + Vector3.up*Guest.motor.standEye);
            float yaw = Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
            Guest.motor.Teleport(feet,yaw);
            Guest.cam.SetYawPitch(yaw,-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg);
            yield return new WaitForSeconds(.65f);
            for (int i=0;i<75;i++) { Feed(16); yield return null; }
            Feed();
            Check(!hub.NutTight && hub.Tire && !hub.CanRemove,"guest changes shared nut, jack required");
            link.EndPeer();
            Check(!gun.IsHeld && Host.HandsFree,"leave returns wrench");
            yield return Connect();
            Check(!hub.NutTight && Guest.HandsFree && Guest.cam.GetComponentsInChildren<PitHUD>().Length==1,"rejoin preserves job, one HUD");
            yield return GuestJack();
            yield return PartnerActions();
            yield return CatchGun();
            yield return Helmet(true,false,0);
            yield return Helmet(false,true,0);
            yield return Helmet(true,true,1);
            yield return Helmet(false,true,1);
            yield return Helmet(false,true,2);
            yield return Helmet(true,false,2);
            Debug.Log($"[DUO] gameplay checks={checks} errors={failures}");
            int previousChecks = checks, previousErrors = failures;
            VoiceChecks.Run(Check, link, s, user);
            Debug.Log($"[DUO] voice checks={checks-previousChecks} errors={failures-previousErrors}");
            link.EndPeer();
            GameInput.Sim = null;
            Debug.Log($"[DUO] finished checks={checks} errors={failures}");
            EditorApplication.Exit(failures==0 ? 0 : 3);
        }
    }
}
#endif
