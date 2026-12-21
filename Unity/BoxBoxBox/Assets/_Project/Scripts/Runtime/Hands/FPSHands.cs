using System.Collections.Generic;
using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Procedural first-person hands built on the segmented FPS-AGY model.
    ///
    /// Each hand gets a grip target (tire sides, gun grips, jack handle) and a
    /// palm direction. The forearm is aimed from a virtual shoulder under the
    /// camera towards that target (simple one-bone IK), so the arms always
    /// come up from below the view and their cut ends stay off screen; the
    /// reach is clamped so arms never stretch to things a person can't reach.
    /// Finger shapes blend between poses baked from the team's hand animation.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class FPSHands : MonoBehaviour
    {
        public PlayerHands hands;
        public PlayerMotor motor;
        public Transform cam;
        public HandPoseSet poseSet;

        [Header("Model")]
        public Transform forearmL, forearmR;
        public Transform gripL, gripR;

        [Header("Feel")]
        public float follow = 18f;
        public float swayFromLook = 0.0016f;
        public float hiddenDrop = 0.55f;

        [Header("Body (camera space)")]
        public Vector3 shoulderL = new Vector3(-0.2f, -0.36f, -0.12f);
        public Vector3 shoulderR = new Vector3(0.2f, -0.36f, -0.12f);
        public float maxReach = 0.82f;          // shoulder -> grip

        class Hand
        {
            public Transform forearm, grip, sleeve;
            public List<(Transform t, int index)> joints = new();
            public Quaternion[] current;
            public Vector3 pos, palm, releaseStart; // camera space, including on rapid turns
            public Vector3 restGripPosInCam;
            public Vector3 palmInGrip;      // palm normal in grip space (from the rest pose: palm down)
            public bool left;
        }

        Hand _l, _r;
        Vector2 _sway;
        bool _ready;
        Transform _gunGripR;
        WheelGun _gunCached;
        HoldMode _lastMode;
        float _modeT = 1f;
        Vector3 _releaseMotion;

        void Start()
        {
            if (!poseSet || !forearmL || !forearmR) { enabled = false; return; }
            var root = forearmL.parent;
            _l = MakeHand(forearmL, gripL, true, root);
            _r = MakeHand(forearmR, gripR, false, root);
            _ready = true;
        }

        Hand MakeHand(Transform forearm, Transform grip, bool left, Transform root)
        {
            var h = new Hand { forearm = forearm, grip = grip, left = left };
            for (int i = 0; i < poseSet.jointPaths.Length; i++)
            {
                string path = poseSet.jointPaths[i];
                bool isLeft = path.Contains("_L");
                if (isLeft != left) continue;
                var t = root.Find(path);
                if (t && t != forearm) h.joints.Add((t, i));
            }
            h.current = new Quaternion[h.joints.Count];
            for (int k = 0; k < h.joints.Count; k++) h.current[k] = h.joints[k].t.localRotation;
            h.restGripPosInCam = cam.InverseTransformPoint(grip.position);
            // The palm-to-grip offset on the authored wrist lies along its local +Z.
            h.palmInGrip = Vector3.forward;
            h.pos = h.restGripPosInCam;
            h.palm = Vector3.down;
            AddSleeve(h);
            return h;
        }

        // The FPS-AGY cut is a 12-sided ellipse perpendicular to local Y.
        // A grip vector includes the wrist bend and would tilt the sleeve off the cut.
        void AddSleeve(Hand h)
        {
            var geo = h.forearm.Find(h.forearm.name + "_Geo");
            if (!geo || !geo.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh ||
                !geo.TryGetComponent<MeshRenderer>(out var src)) return;
            var go = new GameObject("Sleeve");
            h.sleeve = go.transform;
            go.transform.SetParent(geo, false);
            go.transform.localPosition = Vector3.up * mf.sharedMesh.bounds.min.y;
            go.AddComponent<MeshFilter>().sharedMesh = SleeveMesh();
            var mr = go.AddComponent<MeshRenderer>();
            var materials = src.sharedMaterials;
            mr.sharedMaterial = materials.Length > 4 ? materials[4] : src.sharedMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.layer = geo.gameObject.layer;
        }

        static Mesh _sleeve;
        static Mesh SleeveMesh()
        {
            if (_sleeve) return _sleeve;
            const int n = 12;
            var v = new List<Vector3>(); var t = new List<int>();
            Vector3 Rim(int i)
            {
                float a = (i + 0.5f) * (2f * Mathf.PI / n);
                return new Vector3(0.066f * Mathf.Cos(a), 0f, 0.059f * Mathf.Sin(a));
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = Rim(i), p1 = Rim(i + 1);
                int k = v.Count;
                v.Add(p0); v.Add(p1);
                v.Add(p1 * 1.15f + Vector3.down * 0.55f); v.Add(p0 * 1.15f + Vector3.down * 0.55f);
                t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
            _sleeve = new Mesh { name = "Sleeve" };
            _sleeve.SetVertices(v); _sleeve.SetTriangles(t, 0);
            _sleeve.RecalculateNormals(); _sleeve.RecalculateBounds();
            return _sleeve;
        }

        void LateUpdate()
        {
            if (!_ready || Time.deltaTime <= 0f) return;
            float dt = Time.deltaTime;
            Vector2 look = GameInput.I ? GameInput.I.Look : Vector2.zero;
            _sway = Vector2.Lerp(_sway, new Vector2(-look.x, -look.y) * (swayFromLook / dt), 1f - Mathf.Exp(-10f * dt));
            _sway = Vector2.ClampMagnitude(_sway, 0.05f);

            if (hands.Mode != _lastMode)
            {
                _lastMode = hands.Mode;
                _modeT = 0f;
                _l.releaseStart = _l.pos;
                _r.releaseStart = _r.pos;
                var centre = (_l.pos + _r.pos) * .5f;
                _releaseMotion = Vector3.ClampMagnitude(cam.InverseTransformPoint(hands.ReachPoint) - centre, .22f);
            }
            float duration = hands.Mode switch
            {
                HoldMode.Wing => PitWing.TravelTime,
                HoldMode.Fuel => .18f,
                HoldMode.Empty => .235f,
                _ => .22f
            };
            _modeT = Mathf.Min(1f, _modeT + dt / duration);

            Targets(out var pl, out var nl, out var pr, out var nr, out int poseL, out int poseR, out bool visible, out bool attached);
            // Start with open fingers. Let the lead hand close just before
            // the support hand as the object settles into the grips.
            if (attached && _modeT < .53f)
            {
                poseL = poseSet.IndexOf("reach");
                if (_modeT < .4f) poseR = poseL;
            }
            if (!attached)
            {
                // free hands carry sway and walk bob; attached hands ride the object
                Vector3 swayW = cam.right * _sway.x + cam.up * _sway.y;
                float bob = Mathf.Sin(motor.StepPhase * 2f) * 0.012f * Mathf.Clamp01(motor.Velocity.magnitude / 4f);
                pl += swayW + cam.up * bob; pr += swayW + cam.up * bob;
            }
            if (!visible) { pl -= cam.up * hiddenDrop; pr -= cam.up * hiddenDrop; }

            // attached hands follow tightly (they hold the thing), but a fresh grab
            // eases in so nothing snaps
            float f = attached ? Mathf.Lerp(follow * 0.6f, 45f, _modeT) : follow;
            Drive(_l, pl, nl, poseL, cam.TransformPoint(shoulderL), f, dt);
            Drive(_r, pr, nr, poseR, cam.TransformPoint(shoulderR), f, dt);
        }

        void Drive(Hand h, Vector3 targetPos, Vector3 palm, int pose, Vector3 shoulder, float followRate, float dt)
        {
            // Anchor both hands to the moving object after the grab. Until
            // then stay within natural arm length even on long pickups.
            bool attached = hands.Mode != HoldMode.Empty;
            float gripWeight = attached ? Mathf.SmoothStep(0f, 1f, _modeT) : 0f;
            shoulder += (cam.right * (h.left ? -.075f : .075f) - cam.up * .12f + cam.forward * .09f) * gripWeight;
            Vector3 reach = shoulder + Vector3.ClampMagnitude(targetPos - shoulder, maxReach);
            targetPos = Vector3.Lerp(reach, targetPos, gripWeight);
            float k = Mathf.Lerp(1f - Mathf.Exp(-followRate * dt), 1f, gripWeight);
            h.pos = Vector3.Lerp(h.pos, cam.InverseTransformPoint(targetPos), k);
            h.palm = Vector3.Slerp(h.palm, cam.InverseTransformDirection(palm), k).normalized;
            Vector3 gripPosition = CamPoint(h.pos);
            Vector3 armDir = gripPosition - shoulder;
            armDir = armDir.sqrMagnitude > 1e-4f ? armDir.normalized : cam.forward;
            // Keep the open ends below and behind the camera even at steep viewing angles.
            armDir += cam.forward * Mathf.Max(0f, 0.45f - Vector3.Dot(armDir, cam.forward));
            armDir += cam.up * Mathf.Max(0f, 0.08f - Vector3.Dot(armDir, cam.up));
            armDir.Normalize();

            // fingers / wrist
            var rots = poseSet.poses[pose].rotations;
            float pk = 1f - Mathf.Exp(-(attached ? 27f : 20f) * dt);
            for (int i = 0; i < h.joints.Count; i++)
            {
                h.current[i] = Quaternion.Slerp(h.current[i], rots[h.joints[i].index], pk);
                h.joints[i].t.localRotation = h.current[i];
            }

            // forearm rotation: its local "elbow -> grip" axis along armDir, and the
            // palm (grip space) turned towards the wanted palm direction
            Vector3 relPos = h.forearm.InverseTransformPoint(h.grip.position);
            Quaternion relRot = Quaternion.Inverse(h.forearm.rotation) * h.grip.rotation;
            Vector3 armLocal = Vector3.up;
            Vector3 palmLocal = relRot * h.palmInGrip;
            Vector3 palmW = Vector3.ProjectOnPlane(cam.TransformDirection(h.palm), armDir);
            if (palmW.sqrMagnitude < 1e-4f) palmW = Vector3.ProjectOnPlane(-cam.up, armDir);
            Vector3 palmL = Vector3.ProjectOnPlane(palmLocal, armLocal);
            if (palmL.sqrMagnitude < 1e-4f) palmL = Vector3.forward;
            Quaternion fr = Quaternion.LookRotation(armDir, palmW) * Quaternion.Inverse(Quaternion.LookRotation(armLocal, palmL));
            h.forearm.SetPositionAndRotation(gripPosition - fr * Vector3.Scale(relPos, h.forearm.lossyScale), fr);

            if (h.sleeve)
            {
                // Keep the cuff and wrist at their authored dimensions. While a
                // rolling handle lags behind a turn the sleeve must still extend
                // past the lens, otherwise its open end floats in the frame.
                float depth = Vector3.Dot(h.sleeve.position - cam.position, cam.forward);
                float slope = Mathf.Max(0.1f, Vector3.Dot(h.sleeve.up, cam.forward));
                float length = Mathf.Max(0.55f, (depth + 0.12f) / slope);
                h.sleeve.localScale = new Vector3(1f, length / 0.55f, 1f);
            }
        }

        Vector3 CamPoint(Vector3 local) => cam.TransformPoint(local);

        void Targets(out Vector3 pl, out Vector3 nl, out Vector3 pr, out Vector3 nr, out int poseL, out int poseR, out bool visible, out bool attached)
        {
            int idle = poseSet.IndexOf("idle"), grip = poseSet.IndexOf("grip"), tool = poseSet.IndexOf("tool"),
                trig = poseSet.IndexOf("trigger"), reach = poseSet.IndexOf("reach");
            // default: rest pose a bit lower and further out, palms down
            pl = CamPoint(_l.restGripPosInCam + new Vector3(-0.04f, -0.12f, 0.12f));
            pr = CamPoint(_r.restGripPosInCam + new Vector3(0.04f, -0.12f, 0.12f));
            nl = nr = -cam.up;
            poseL = poseR = idle;
            visible = false;
            attached = false;

            // Follow a placement with the same grip spacing, open the hands
            // and lower them in one continuous arc. No second phantom grab.
            if (hands.HandsFree && _modeT < 1f && Time.time - hands.ReachTime < .26f)
            {
                float push = Mathf.SmoothStep(0f, 1f, _modeT * 2.8f);
                float lower = Mathf.SmoothStep(0f, 1f, (_modeT - .3f) / .7f);
                var travel = _releaseMotion * push + Vector3.down * (hiddenDrop * lower);
                pl = CamPoint(_l.releaseStart + travel + Vector3.left * (.055f * push));
                pr = CamPoint(_r.releaseStart + travel + Vector3.right * (.055f * push));
                poseL = poseR = reach;
                visible = true;
            }

            switch (hands.Mode)
            {
                case HoldMode.Tires:
                {
                    var bottom = hands.stack.Tires[0].transform;
                    Vector3 c = bottom.position;
                    float r = 0.33f;
                    Vector3 right = Vector3.ProjectOnPlane(cam.right, bottom.right).normalized;   // tire is flat: its axle is bottom.right
                    if (right.sqrMagnitude < 0.01f) right = cam.right;
                    Vector3 under = -bottom.right * 0.05f;                                      // fingers slightly under the rim
                    pl = c - right * r + under;
                    pr = c + right * r + under;
                    nl = (right * 0.8f + bottom.right * 0.6f).normalized;    // palms in and up
                    nr = (-right * 0.8f + bottom.right * 0.6f).normalized;
                    poseL = poseR = grip;
                    visible = true; attached = true;
                    break;
                }
                case HoldMode.Wing:
                {
                    var wing = hands.HeldWing;
                    var wt = wing.transform;
                    // The leading lip sits lower than the trailing lip.
                    Vector3 gripOffset = wing.Reversed
                        ? (wing.End == Axle.Front ? new Vector3(-.334f, -.086f, .173f) : new Vector3(-.30f, .106f, .17f))
                        : (wing.End == Axle.Front ? new Vector3(.334f, .082f, -.187f) : new Vector3(.30f, .20f, -.19f));
                    pr = wt.TransformPoint(gripOffset);
                    gripOffset.x = -gripOffset.x;
                    pl = wt.TransformPoint(gripOffset);
                    nl = nr = -wt.up;
                    poseL = poseR = grip;
                    visible = true; attached = true;
                    break;
                }
                case HoldMode.Fuel:
                {
                    var can = hands.HeldFuel.transform;
                    pr = can.TransformPoint(.095f, .41f, 0f);
                    pl = can.TransformPoint(-.176f, .115f, -.071f);
                    nr = -can.up;
                    nl = (can.right + can.up * .4f).normalized;
                    poseL = poseR = grip;
                    visible = true; attached = true;
                    break;
                }
                case HoldMode.Gun:
                {
                    var g = hands.Gun;
                    if (g != _gunCached) { _gunCached = g; _gunGripR = g.transform.Find("Hand_R"); }
                    Transform gt = g.transform;
                    // right hand on the pistol grip, trigger finger on the trigger;
                    // left hand under the body, palm up, supporting the weight
                    pr = _gunGripR ? _gunGripR.position : gt.TransformPoint(new Vector3(0, -0.05f, 0.02f));
                    // The barrel points along -Z, so the support hand belongs on +X.
                    pl = gt.TransformPoint(new Vector3(0.024f, 0.083f, -0.145f));
                    nr = gt.right;            // gun barrel is local -Z, so its own "right" is -X: palm faces +X
                    nl = (gt.up - gt.right * 0.55f).normalized;
                    poseR = g.Running ? trig : tool;
                    poseL = grip;
                    visible = true; attached = true;
                    break;
                }
                case HoldMode.Jack:
                {
                    var j = hands.GrabbedJack;
                    Vector3 gp = j.GripPoint;
                    // The actual handle is a narrow shaft. Stack the hands along
                    // it and keep their order independent of the camera yaw.
                    Vector3 along = (gp - j.handle.position).normalized;
                    Vector3 side = -j.GripRight;
                    Vector3 down = Vector3.ProjectOnPlane(Vector3.down, along).normalized;
                    pl = gp - along * 0.108f - side * 0.008f;
                    pr = gp + side * 0.008f;
                    nl = (down + side * 1.3f).normalized;
                    nr = (down - side * 1.3f).normalized;
                    poseL = poseR = grip;
                    visible = true; attached = true;
                    break;
                }
            }
        }
    }
}
