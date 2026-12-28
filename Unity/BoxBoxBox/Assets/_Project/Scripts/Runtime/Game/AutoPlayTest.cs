using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Automated play-through for the Windows build, started with "-bbbautotest"
    /// (optional "-bbbout &lt;dir&gt;"). It only presses keys and moves the mouse
    /// through GameInput.Sim, i.e. the same interaction path a player uses; it
    /// never sets tire, nut or jack state directly. Each check is logged as
    /// GECTI / KALDI, screenshots are written next to the log, then it quits.
    /// It never saves the player's personal record.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class AutoPlayTest : MonoBehaviour
    {
        string _out;
        readonly StringBuilder _log = new();
        GameInput.SimInput _in;
        bool _on;
        int _pass, _fail, _shot;

        PitStopSession S => PitStopSession.I;
        PlayerHands H => S.hands;
        PlayerMotor M => S.player;
        PitCar Car => S.car;
        Transform Cam => S.playerCamera.cam.transform;

        void Awake()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-bbbautotest") _on = true;
                if (args[i] == "-bbbout" && i + 1 < args.Length) _out = args[i + 1];
            }
            if (_on) PitStopSession.NoSave = true;
        }

        void Start()
        {
            if (!_on) { enabled = false; return; }
            _out ??= Path.Combine(Application.dataPath, "..", "autotest");
            Directory.CreateDirectory(_out);
            _in = new GameInput.SimInput();
            GameInput.Sim = _in;
            StartCoroutine(Run());
        }

        // ------------------------------------------------------------ log / checks
        void Log(string s)
        {
            string line = $"[{Time.time,6:0.0}] {s}";
            _log.AppendLine(line);
            Debug.Log("[AUTOTEST] " + line);
            File.WriteAllText(Path.Combine(_out, "autotest.log"), _log.ToString());
        }

        bool Check(bool ok, string what)
        {
            if (ok) _pass++; else _fail++;
            Log((ok ? "GECTI  " : "KALDI  ") + what);
            if (!ok) ScreenCapture.CaptureScreenshot(Path.Combine(_out, $"HATA_{_fail:00}.png"));
            return ok;
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_out, $"{++_shot:00}_{name}.png"));
            yield return null;
        }

        // ------------------------------------------------------------ input helpers
        void SetLook(float yaw, float pitch) => S.playerCamera.SetYawPitch(yaw, pitch);
        float Yaw => M.transform.eulerAngles.y;

        IEnumerator AimSmooth(Vector3 p, float t = 0.22f)
        {
            Vector3 d = p - Cam.position;
            float ty = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float tp = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            float y0 = Yaw, p0 = S.playerCamera.Pitch;
            for (float k = 0; k < 1; k += Time.deltaTime / t)
            {
                float e = k * k * (3 - 2 * k);
                SetLook(Mathf.LerpAngle(y0, ty, e), Mathf.Lerp(p0, tp, e));
                yield return null;
            }
            d = p - Cam.position;
            SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
            yield return null;
        }

        IEnumerator TurnTo(float yaw, float pitch, float t)
        {
            float y0 = Yaw, p0 = S.playerCamera.Pitch;
            for (float k = 0; k < 1; k += Time.deltaTime / t)
            {
                float e = k * k * (3 - 2 * k);
                SetLook(Mathf.LerpAngle(y0, yaw, e), Mathf.Lerp(p0, pitch, e));
                yield return null;
            }
            SetLook(yaw, pitch);
        }

        /// <summary>Walk with WASD towards a point. face: turn towards it while walking.</summary>
        IEnumerator Walk(Vector3 target, float tol = 0.25f, float timeout = 9f, bool face = true, float speed = 1f, float pitch = 8f)
        {
            float t = 0;
            while (t < timeout)
            {
                Vector3 to = target - M.transform.position; to.y = 0;
                if (to.magnitude < tol) break;
                if (face)
                {
                    float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    SetLook(Mathf.MoveTowardsAngle(Yaw, yaw, 200f * Time.deltaTime), Mathf.MoveTowards(S.playerCamera.Pitch, pitch, 60f * Time.deltaTime));
                }
                Vector3 local = M.transform.InverseTransformDirection(to.normalized);
                _in.move = new Vector2(local.x, local.z) * Mathf.Clamp01(to.magnitude * 2.5f) * speed;
                t += Time.deltaTime;
                yield return null;
            }
            _in.move = Vector2.zero;
            yield return new WaitForSeconds(0.12f);
        }

        IEnumerator Press(System.Action<bool> set, float hold = 0.06f)
        {
            set(true);
            yield return new WaitForSeconds(hold);
            set(false);
            yield return null; yield return null;
        }
        IEnumerator E() => Press(v => _in.interact = v);
        IEnumerator Click() => Press(v => _in.use = v, 0.06f);

        /// <summary>Walks around the car (and its jacks) instead of through it.</summary>
        IEnumerator Route(Vector3 target)
        {
            var car = Car.transform;
            Vector3 a = car.InverseTransformPoint(M.transform.position), b = car.InverseTransformPoint(target);
            bool cross = Mathf.Sign(a.x) != Mathf.Sign(b.x) && Mathf.Abs(a.x) > 0.3f && Mathf.Abs(b.x) > 0.3f && Mathf.Abs(b.z) < 5f;
            if (cross)
            {
                float endZ = (a.z + b.z) > 0 ? 4.9f : -4.9f;
                yield return Walk(car.TransformPoint(new Vector3(Mathf.Sign(a.x) * 2.2f, 0, Mathf.Clamp(a.z, -4.5f, 4.5f))), 0.4f);
                yield return Walk(car.TransformPoint(new Vector3(Mathf.Sign(a.x) * 2.2f, 0, endZ)), 0.4f);
                yield return Walk(car.TransformPoint(new Vector3(Mathf.Sign(b.x) * 2.2f, 0, endZ)), 0.4f);
            }
            yield return Walk(target, 0.2f, 10f);
            Vector3 miss = target - M.transform.position; miss.y = 0;
            if (miss.magnitude > 0.5f) Log($"  (hedefe varilamadi: {miss.magnitude:0.00} m uzak, konum {M.transform.position:F2})");
        }

        /// <summary>A free standing spot about <paramref name="dist"/> from p, closest to the player.</summary>
        Vector3 FreeSpotNear(Vector3 p, float dist)
        {
            Vector3 best = p; float bestD = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                float ang = i * 22.5f * Mathf.Deg2Rad;
                Vector3 c = p + new Vector3(Mathf.Sin(ang), 0, Mathf.Cos(ang)) * dist; c.y = 0;
                bool blocked = Physics.CheckCapsule(c + Vector3.up * 0.35f, c + Vector3.up * 1.6f, 0.32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (blocked) continue;
                float d = Vector3.Distance(c, M.transform.position);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        Vector3 Outward(WheelHub hub)
        {
            Vector3 o = hub.NutPosition - hub.transform.position; o.y = 0;
            return o.normalized;
        }

        IEnumerator GoToHub(WheelHub hub, float dist = 0.95f)
        {
            Vector3 stand = hub.transform.position + Outward(hub) * dist;
            stand.y = M.transform.position.y;
            yield return Route(stand);
        }

        // ------------------------------------------------------------ actions
        IEnumerator TakeGun()
        {
            var gun = S.gun;
            Vector3 g = gun.transform.position;
            Vector3 from = M.transform.position - g; from.y = 0;
            yield return Route(g + from.normalized * 0.85f);
            yield return AimSmooth(g);
            yield return E();
            yield return new WaitForSeconds(0.35f);
            Check(H.HoldsGun, "tabanca E ile alindi");
        }

        IEnumerator DropGun()
        {
            yield return TurnTo(Yaw, 40f, 0.2f);
            yield return E();
            Check(!H.HoldsGun, "tabanca E ile birakildi");
        }

        /// <summary>Holds LMB on the hub's nut until the job finishes (or timeout); returns via _jobOk.</summary>
        bool _jobOk;
        IEnumerator GunJob(WheelHub hub, float extraHold = 0f, string shot = null)
        {
            yield return GoToHub(hub, 0.62f);
            yield return AimSmooth(hub.NutPosition);
            yield return null;
            int dir = hub.GunAction;
            bool wantTight = dir > 0;
            _in.use = true;
            float t = 0;
            while (hub.NutTight != wantTight && t < 3.5f)
            {
                t += Time.deltaTime;
                if (shot != null && t > 0.5f && t - Time.deltaTime <= 0.5f) yield return Shot(shot);
                yield return null;
            }
            _jobOk = hub.NutTight == wantTight;
            // keep holding: the gun must NOT start the opposite job
            float hold = 0;
            bool flipped = false;
            while (hold < extraHold) { hold += Time.deltaTime; if (hub.NutTight != wantTight || hub.NutProgress > 0.02f) flipped = true; yield return null; }
            _in.use = false;
            yield return null;
            Log($"  {hub.cornerName} {(dir < 0 ? "sokme" : "sikma")} {t:0.00}s -> {hub.Status}");
            if (extraHold > 0) Check(!flipped, $"{hub.cornerName}: sol tik basili kalinca ters islem baslamadi");
        }

        IEnumerator RemoveTire(WheelHub hub)
        {
            yield return GoToHub(hub);
            yield return AimSmooth(hub.transform.position);
            yield return null;
            int before = H.TireCount;
            string prompt = H.MainPrompt.label;
            yield return E();
            yield return new WaitForSeconds(0.3f);
            Check(H.TireCount == before + 1 && hub.Tire == null, $"{hub.cornerName}: lastik cikarildi (istem '{prompt}')");
        }

        IEnumerator FitTire(WheelHub hub)
        {
            yield return GoToHub(hub);
            yield return AimSmooth(hub.transform.position);
            yield return null;
            var intended = H.TireCount == 1 && !hub.Tire ? H.stack.Top : null;
            string prompt = H.MainPrompt.label;
            yield return E();
            yield return new WaitForSeconds(0.4f);
            Check(intended && hub.Tire == intended && intended.MountedOn == hub && !hub.Fitting && H.TireCount == 0,
                $"{hub.cornerName}: lastik takildi (istem '{prompt}')");
        }

        IEnumerator ThrowAway(bool record = false)
        {
            // single tire: throw it away from the car (towards the pit wall from the
            // wall side, into the garage from the garage side) so the exit stays clear
            float yaw = M.transform.position.z > Car.transform.position.z ? 0f : 180f;
            yield return TurnTo(yaw, -8f, 0.3f);
            var intended = H.TireCount == 1 ? H.stack.Top : null;
            float started = Time.time;
            _in.throwKey = true; yield return new WaitForSeconds(0.35f);
            _in.throwKey = false; yield return null;
            yield return new WaitForSeconds(0.1f);
            Check(intended && intended.LastThrownTime >= started && H.TireCount == 0, "tek lastik Q ile firlatildi");
        }

        RackSlot NextRackSlot()
        {
            // The upper shelf can occlude a lower wheel when aiming up close.
            RackSlot next = null;
            foreach (var slot in S.rackSlots)
                if (slot && slot.Tire && (!next || slot.transform.position.y > next.transform.position.y)) next = slot;
            return next;
        }

        IEnumerator TakeFromRack(int count)
        {
            for (int n = 0; n < count; n++)
            {
                var rs = NextRackSlot();
                if (rs == null) { Check(false, "rafta lastik kaldi"); yield break; }
                Vector3 p = rs.Tire.transform.position;
                yield return Route(rs.transform.position + new Vector3(-1.0f, 0, 0));
                yield return AimSmooth(p);
                int before = H.TireCount;
                yield return E();
                yield return new WaitForSeconds(0.32f);
                Check(H.TireCount == before + 1 && !H.stack.Tires[H.TireCount - 1].IsWorn, $"raftan yeni lastik alindi ({H.TireCount})");
            }
        }

        // ------------------------------------------------------------ jacks
        IEnumerator GrabJack(FloorJack jack)
        {
            yield return Route(FreeSpotNear(jack.GripPoint, 0.75f));
            yield return AimSmooth(jack.GripPoint);
            yield return null;
            yield return E();
            yield return new WaitForSeconds(0.2f);
            Check(jack.IsGrabbed, $"{jack.name}: E ile tutuldu");
        }

        float _maxHandGap, _maxCamDev;

        IEnumerator HandGapWatch(FloorJack jack, System.Func<bool> until)
        {
            var fh = FindAnyObjectByType<FPSHands>();
            while (!until())
            {
                if (fh && jack.IsGrabbed)
                {
                    float g = Mathf.Max(Vector3.Distance(fh.gripL.position, jack.GripPoint), Vector3.Distance(fh.gripR.position, jack.GripPoint));
                    _maxHandGap = Mathf.Max(_maxHandGap, g);
                }
                yield return null;
            }
        }

        /// <summary>Drags a jack from the garage to its lifting point and seats it, using only WASD, look and E.</summary>
        IEnumerator DockJack(FloorJack jack, JackPoint point, string label, bool shots)
        {
            yield return GrabJack(jack);
            if (!jack.IsGrabbed) yield break;
            _maxHandGap = 0;
            bool done = false;
            StartCoroutine(HandGapWatch(jack, () => done));

            Vector3 D = point.DockForward; D.y = 0; D.Normalize();               // jack pushes under the car along D
            Vector3 P = point.transform.position; P.y = 0;
            Vector3 lane = Vector3.Cross(Vector3.up, D);                          // sideways
            // out of the garage, then to a staging point well beyond the car's end
            yield return Walk(new Vector3(M.transform.position.x, 0, 0.35f), 0.35f, 6f);
            Vector3 stage = P - D * 3.9f;
            yield return Walk(new Vector3(stage.x, 0, 0.35f), 0.35f, 10f);
            if (shots) yield return Shot($"kriko_{label}_surukleme");
            yield return Walk(stage, 0.3f, 6f);
            // turn round to face the car: the jack swings round in front
            float yaw = Mathf.Atan2(D.x, D.z) * Mathf.Rad2Deg;
            yield return TurnTo(yaw, 24f, 1.4f);
            yield return new WaitForSeconds(0.4f);
            // push it in, steering the saddle onto the point
            float t = 0;
            while (jack.SnapTarget != point && jack.DockedAt == null && t < 7f)
            {
                Vector3 s = jack.saddle.position; s.y = 0;
                float lat = Vector3.Dot(P - s, lane);
                Vector3 to = P - s;
                Vector3 local = M.transform.InverseTransformDirection((D * 0.6f + lane * Mathf.Clamp(lat * 3f, -0.8f, 0.8f)).normalized);
                _in.move = new Vector2(local.x, local.z) * 0.55f;
                SetLook(Mathf.MoveTowardsAngle(Yaw, yaw, 40f * Time.deltaTime), 24f);
                if (shots && t < 0.6f && t + Time.deltaTime >= 0.6f) yield return Shot($"kriko_{label}_hizalama");
                t += Time.deltaTime;
                yield return null;
            }
            _in.move = Vector2.zero;
            // A missed approach must fail here, not let go of the handle with a stray E.
            if (jack.SnapTarget == point)
            {
                Check(jack.DockedAt == null, $"{label} kriko E'den once kendiliginden oturmadi");
                yield return E();
                yield return new WaitForSeconds(0.35f);
            }
            done = true;
            Check(jack.DockedAt == point, $"{label} kriko yerine oturdu ({t:0.0}s)");
            Check(_maxHandGap < 0.2f, $"{label} kriko: eller sap uzerinde kaldi (max {_maxHandGap:0.00} m)");
        }

        IEnumerator PumpUp(FloorJack jack, JackPoint point, string label, bool shots)
        {
            if (!jack.IsGrabbed) { yield return AimSmooth(jack.GripPoint); yield return E(); }
            yield return new WaitForSeconds(0.3f);
            Quaternion headRef = S.playerCamera.head.rotation;
            _maxCamDev = 0;
            Vector3 camPos0 = Cam.position; float maxMove = 0;
            _in.use = true;
            float t = 0;
            while (jack.Lift01 < 1f && t < 4f)
            {
                t += Time.deltaTime;
                _maxCamDev = Mathf.Max(_maxCamDev, Quaternion.Angle(Cam.rotation, S.playerCamera.head.rotation));
                maxMove = Mathf.Max(maxMove, Vector3.Distance(Cam.position, camPos0));
                if (shots && t < 0.55f && t + Time.deltaTime >= 0.55f) yield return Shot($"kriko_{label}_pompa");
                yield return null;
            }
            // keep holding a moment at the top: must not start lowering
            float hold = 0; bool lowered = false;
            while (hold < 0.6f) { hold += Time.deltaTime; if (jack.Lowering) lowered = true; yield return null; }
            _in.use = false;
            yield return new WaitForSeconds(0.45f);
            float lift = point.axle == Axle.Front ? Car.FrontLift : Car.RearLift;
            Check(jack.Lift01 >= 1f, $"{label} kriko pompalandi ({t:0.00}s)");
            Check(Car.IsAxleLifted(point.axle) && lift > 0.075f, $"{label} aks kalkti (yukseklik {lift:0.000} m)");
            Check(!lowered, $"{label} kriko: tepede basili tutunca inmedi");
            Check(_maxCamDev < 0.8f && maxMove < 0.03f, $"{label} pompa: kamera sabit (aci {_maxCamDev:0.00}°, kayma {maxMove * 100:0.0} cm)");
        }

        IEnumerator LowerJack(FloorJack jack, JackPoint point, string label)
        {
            if (!jack.IsGrabbed)
            {
                yield return AimSmooth(jack.GripPoint);
                yield return E();
            }
            yield return Click();
            float t = 0;
            while ((jack.Lowering || jack.Lift01 > 0) && t < 3f) { t += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(0.6f);
            float lift = point.axle == Axle.Front ? Car.FrontLift : Car.RearLift;
            Check(jack.Lift01 <= 0f && !Car.IsAxleLifted(point.axle) && lift < 0.02f, $"{label} kriko indi (aks {lift:0.000} m)");
        }

        IEnumerator PullJackClear(FloorJack jack, JackPoint point, string label)
        {
            if (!jack.IsGrabbed) { yield return AimSmooth(jack.GripPoint); yield return E(); }
            Vector3 D = point.DockForward; D.y = 0; D.Normalize();
            // walk backwards (S) to pull it out from under the car
            float t = 0;
            while (t < 2.4f) { _in.move = new Vector2(0, -0.8f); t += Time.deltaTime; yield return null; }
            _in.move = Vector2.zero;
            Check(jack.DockedAt == null, $"{label} kriko cekilince yerinden cikti");
            // then out of the car's exit corridor towards the garage
            Vector3 p = M.transform.position;
            yield return Walk(new Vector3(Mathf.Sign(p.x) * 3.6f, 0, 0.5f), 0.35f, 6f, true);
            yield return E();
            Check(!jack.IsGrabbed, $"{label} kriko birakildi");
        }

        // ------------------------------------------------------------ script
        IEnumerator Run()
        {
            Log("autotest basladi (yalnizca oyuncu girdisi kullanilir)");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("garaj_baslangic");

            yield return WaitService();
            yield return FullRound(frontFirst: true, extended: true);
            yield return Results("tur1");

            // ---- reset and repeat in the other order
            Log("== R ile sifirla, ters sirayla tekrar");
            yield return Press(v => _in.reset = v);
            yield return new WaitForSeconds(0.6f);
            yield return WaitService();
            yield return FullRound(frontFirst: false, extended: false);
            yield return Results("tur2");

            // ---- two-tire capacity, balance, topple
            Log("== istif testi");
            yield return Press(v => _in.reset = v);
            yield return new WaitForSeconds(0.8f);
            yield return TakeFromRack(1);
            yield return TurnTo(Yaw, 0f, 0.2f);
            yield return Shot("tasima_1");
            yield return TakeFromRack(1);
            yield return TurnTo(Yaw, 0f, 0.2f);
            yield return Shot("tasima_2");
            Check(H.TireCount == 2 && !H.CanTakeTire, "iki lastikle eller dolu");
            var thirdSlot = NextRackSlot();
            Check(thirdSlot, "rafta ucuncu lastik var");
            if (thirdSlot)
            {
                var third = thirdSlot.Tire;
                yield return Route(thirdSlot.transform.position + Vector3.left);
                yield return AimSmooth(third.transform.position);
                bool refused = H.Target as Tire == third && !H.PrimaryPrompt.enabled;
                yield return E();
                Check(refused && thirdSlot.Tire == third && H.TireCount == 2, "ucuncu lastik rafta kaldi");
            }
            yield return TurnTo(Yaw, 0f, 0.2f);
            // walk carefully a few metres: should hold
            Vector3 start = M.transform.position;
            yield return Walk(start + new Vector3(0, 0, 2.2f), 0.3f, 5f, true, 0.6f);
            Check(H.TireCount == 2, "iki lastikle yavas yurume: istif ayakta");
            // A natural loss of balance sheds only the upper wheel. The
            // lower one stays supported and cannot topple by itself.
            Tire bottom = H.TireCount == 2 ? H.stack.Tires[0] : null;
            Tire upper = H.TireCount == 2 ? H.stack.Top : null;
            float tt = 0; _in.sprint = true;
            while (H.TireCount == 2 && tt < 6f)
            {
                _in.move = new Vector2(Mathf.Sin(tt * 5f), 1f);
                tt += Time.deltaTime; yield return null;
            }
            _in.sprint = false; _in.move = Vector2.zero;
            Check(bottom && upper && H.TireCount == 1 && H.stack.Top == bottom && upper.State == TireState.Free,
                $"zikzakta ust lastik dustu, alt lastik elde ({tt:0.0}s)");
            yield return new WaitForSeconds(0.6f);
            yield return Shot("istif_devrildi");

            // ---- throw and catch
            Log("== firlat / yakala");
            // Start the catch test with empty hands, even if the swerve failed.
            for (int i=0; i<2 && H.TireCount>0; i++) yield return Click();
            yield return new WaitForSeconds(.6f);
            Tire one = upper && upper.State == TireState.Free ? upper : bottom;
            bool available = H.TireCount == 0 && one && one.State == TireState.Free;
            bool picked = false, caught = false;
            if (available)
            {
                Vector3 op = one.transform.position; Vector3 fromT = M.transform.position - op; fromT.y = 0;
                yield return Walk(op + fromT.normalized * 0.9f, 0.25f, 6f);
                yield return AimSmooth(op);
                yield return E();
                picked = H.TireCount == 1 && H.stack.Top == one;
            }
            Check(picked, "yerdeki hedef lastik alindi");
            if (picked)
            {
                // throw it straight up, gently, then catch it on the way down
                yield return TurnTo(Yaw, -78f, 0.25f);
                float launch = Time.time;
                _in.throwKey = true; yield return new WaitForSeconds(0.05f); _in.throwKey = false;
                yield return null;
                var flying = one;
                float ct = 0;
                while (ct < 2.5f && !caught && flying.LastThrownTime >= launch && flying.ThrowUnlanded)
                {
                    ct += Time.deltaTime;
                    if (flying.IsAirborne && flying.body.linearVelocity.y < -1f)
                    {
                        Vector3 d = flying.transform.position - Cam.position;
                        SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
                        if (d.magnitude < 3.2f)
                        {
                            yield return E();
                            caught = H.TireCount == 1 && H.stack.Top == flying && flying.ThrowUnlanded;
                        }
                    }
                    yield return null;
                }
            }
            Check(caught, "firlatilan lastik havada yakalandi");

            Log($"autotest bitti: {_pass} gecti, {_fail} kaldi");
            yield return new WaitForSeconds(0.5f);
            GameInput.Sim = null;
            Application.Quit();
        }

        IEnumerator WaitService()
        {
            float wait = 0;
            while (S.Phase != SessionPhase.Service && wait < 25f) { wait += Time.deltaTime; yield return null; }
            Check(S.Phase == SessionPhase.Service, $"arac kutuda durdu ({wait:0.0}s)");
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator Results(string tag)
        {
            // everyone out of the exit path
            yield return Walk(new Vector3(0, 0, -2.6f), 0.4f, 9f);
            float wait = 0;
            while (S.Phase == SessionPhase.Service && wait < 8f) { wait += Time.deltaTime; yield return null; }
            Check(S.Phase != SessionPhase.Service, $"{tag}: arac yola cikti (pit {S.PitTime:0.00}s, engel={Car.ExitBlocked})");
            yield return AimSmooth(Car.transform.position + Vector3.up * 0.5f);
            yield return new WaitForSeconds(0.5f);
            yield return Shot($"{tag}_cikis");
            wait = 0;
            while (S.Phase != SessionPhase.Results && wait < 8f) { wait += Time.deltaTime; yield return null; }
            Check(S.TiresChanged == 4, $"{tag}: dort yeni lastik sayildi ({S.TiresChanged}/4)");
            yield return Shot($"{tag}_sonuc");
        }

        /// <summary>A complete stop. extended = also runs the edge-case checks.</summary>
        IEnumerator FullRound(bool frontFirst, bool extended)
        {
            var hubs = Car.hubs;                 // LF, RF, LR, RR
            WheelHub LF = hubs[0], RF = hubs[1], LR = hubs[2], RR = hubs[3];
            var jF = S.jacks[0]; var jR = S.jacks.Length > 1 ? S.jacks[1] : S.jacks[0];

            // ---- loosen all four first (allowed with the car down)
            yield return TakeGun();
            if (extended)
            {
                // half a job, release: progress unwinds, nut stays tight
                yield return GoToHub(LF, 0.62f);
                yield return AimSmooth(LF.NutPosition);
                _in.use = true;
                yield return new WaitForSeconds(0.12f);
                Check(H.GunJob == LF && !S.gun.Working && LF.NutProgress == 0f, "tabanca bijona oturmadan somun donmedi");
                float deadline = Time.time + 2f;
                while (LF.NutProgress < 0.25f && LF.NutTight && Time.time < deadline) yield return null;
                yield return Shot("tabanca_sokme");
                float mid = LF.NutProgress;
                _in.use = false; yield return new WaitForSeconds(0.6f);
                Check(mid > 0.15f && LF.NutTight && LF.NutProgress < 0.05f, $"yarida birakilan sokme geri sardi (ilerleme {mid:0.00} -> {LF.NutProgress:0.00})");
                yield return GunJob(LF, 1.0f);
            }
            else yield return GunJob(LF);
            Check(_jobOk && !LF.NutTight, "LF bijon soküldu");
            foreach (var h in new[] { RF, LR, RR }) { yield return GunJob(h); Check(_jobOk && !h.NutTight, $"{h.cornerName} bijon soküldu"); }
            if (extended) yield return Shot("hud_hepsi_gevsek");
            yield return DropGun();

            JackPoint first = frontFirst ? Car.frontPoint : Car.rearPoint, second = frontFirst ? Car.rearPoint : Car.frontPoint;
            FloorJack j1 = frontFirst ? jF : jR, j2 = frontFirst ? jR : jF;
            string l1 = frontFirst ? "on" : "arka", l2 = frontFirst ? "arka" : "on";

            // ---- first jack only
            yield return DockJack(j1, first, l1, extended);
            yield return PumpUp(j1, first, l1, extended);
            yield return E();   // let go of the handle
            if (extended)
            {
                yield return Shot("tek_aks_kalkik");
                // the other axle's wheels must refuse, with the reason
                WheelHub other = frontFirst ? LR : LF;
                yield return GoToHub(other);
                yield return AimSmooth(other.transform.position);
                yield return null;
                // Missing the approach is a failed check, not a reason to abort the entire run.
                string pr = H.MainPrompt.label ?? "";
                Check(!other.CanRemove && pr.Contains(frontFirst ? "ARKA KRİKO" : "ÖN KRİKO"), $"{other.cornerName}: kalkmamis aksta cikarma engellendi ('{pr}')");
                WheelHub mine = frontFirst ? LF : LR;
                Check(mine.CanRemove, $"{mine.cornerName}: kalkik aksta cikarilabilir");
            }

            // ---- second jack
            yield return DockJack(j2, second, l2, false);
            yield return PumpUp(j2, second, l2, false);
            yield return E();
            yield return new WaitForSeconds(0.3f);
            Check(LF.CanRemove && RF.CanRemove && LR.CanRemove && RR.CanRemove, "iki kriko kalkik: dort tekerlek de cikarilabilir (HUD ile ayni kural)");

            if (extended)
            {
                // lower the second jack and lift it again
                yield return LowerJack(j2, second, l2);
                Check(!(frontFirst ? LR : LF).CanRemove, "kriko inince o aksta cikarma kapandi");
                yield return PumpUp(j2, second, l2, false);
                Check((frontFirst ? LR : LF).CanRemove, "tekrar kaldirinca cikarma acildi");
                yield return E();
            }

            // ---- tires
            WheelHub[] order = frontFirst ? new[] { LF, RF, LR, RR } : new[] { LR, RR, LF, RF };
            if (extended)
            {
                // take one off, put it down, pick it up again, refit the old one, then off again
                yield return RemoveTire(order[0]);
                var old = H.stack.Top;
                if (!old)
                {
                    Check(false, "Eski lastik alinamadi, bu tur durduruldu");
                    yield break;
                }
                yield return Shot("lastik_elde_1");
                yield return Click();                       // LMB: drop
                yield return new WaitForSeconds(1.0f);
                Check(H.TireCount == 0 && old.State == TireState.Free && old.IsWorn, "eski lastik yere birakildi, eski olarak kaldi");
                yield return AimSmooth(old.transform.position);
                yield return E();
                Check(H.TireCount == 1 && old.IsWorn, "yerdeki eski lastik tekrar alindi");
                yield return FitTire(order[0]);
                Check(order[0].Tire == old && order[0].Status == HubStatus.OldLoose, $"eski lastik geri takildi ({order[0].Status})");
                yield return RemoveTire(order[0]);
                yield return ThrowAway();
                yield return new WaitForSeconds(1.2f);
                Check(old.transform.position.z < 5.4f, $"firlatilan lastik pit alaninda kaldi (z={old.transform.position.z:0.0})");
            }
            else
            {
                yield return RemoveTire(order[0]);
                yield return ThrowAway();
            }
            for (int i = 1; i < 4; i++) { yield return RemoveTire(order[i]); yield return ThrowAway(); }
            if (extended) yield return Shot("hud_hepsi_bos");

            // Fitting a tire requires both hands.
            foreach (var hub in order)
            {
                yield return TakeFromRack(1);
                yield return FitTire(hub);
            }

            // ---- tighten
            yield return TakeGun();
            foreach (var h in order) { yield return GunJob(h, extended && h == order[0] ? 1.0f : 0f, extended && h == order[0] ? "tabanca_sikma" : null); Check(_jobOk && h.Status == HubStatus.NewTight, $"{h.cornerName}: yeni lastik sikildi"); }
            if (extended) yield return Shot("hud_hepsi_yeni");
            yield return DropGun();

            // ---- jacks down and away
            yield return LowerJack(j1, first, l1);
            yield return PullJackClear(j1, first, l1);
            yield return LowerJack(j2, second, l2);
            yield return PullJackClear(j2, second, l2);
            Check(Car.AllWheelsReady && Car.JacksDown, "dort teker hazir, krikolar inik");
        }
    }
}
