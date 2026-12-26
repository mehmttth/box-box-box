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
            public Transform forearm, grip;
            public List<(Transform t, int index, int hinge, bool indexFinger, bool thumb)> joints = new();
            public Quaternion wristOffset = Quaternion.identity;
            public Quaternion[] current;
            public Vector3 pos, palm, start; // camera space, including on rapid turns
            public Vector3 restGripPosInCam;
            public Vector3 palmInGrip;      // palm normal in grip space (from the rest pose: palm down)
            public bool left;
            public Component part;          // what this hand holds
            public float t = 1f;            // 0 reaching .. 1 seated on that part
            public bool switching;          // from one tire to another
            public Vector3 release;
        }

        Hand _l, _r;
        Vector2 _sway;
        bool _ready;
        Transform _gunGripR;
        WheelGun _gunCached;
        bool _wasPlacing;
        float _jackOrder = 1f;
        bool _jackTipOnLeft;
        float _lowGrip;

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
                if (!t || t == forearm) continue;
                // The rig names its three phalanges Index1_L ... Index3_L.
                // Classify once so object-specific poses do no string work per frame.
                string name = t.name;
                int digit = name.Length >= 3 ? name[name.Length - 3] - '0' : 0;
                int hinge = digit >= 1 && digit <= 3 ? digit : 0;
                h.joints.Add((t, i, hinge, name.StartsWith("Index"), name.StartsWith("Thumb")));
            }
            h.current = new Quaternion[h.joints.Count];
            for (int k = 0; k < h.joints.Count; k++) h.current[k] = h.joints[k].t.localRotation;
            h.restGripPosInCam = cam.InverseTransformPoint(grip.position);
            // The palm-to-grip offset on the authored wrist lies along its local +Z.
            h.palmInGrip = Vector3.forward;
            h.pos = h.restGripPosInCam;
            h.palm = Vector3.down;
            FitGloveAndSleeve(h);
            return h;
        }

        // Keep the finger hierarchy uniformly scaled. Drive solves the arm origin
        // from the final grip, so the enlarged glove still holds the same point.
        void FitGloveAndSleeve(Hand h)
        {
            var geo = h.forearm.Find(h.forearm.name + "_Geo");
            if (!geo || !geo.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh ||
                !geo.TryGetComponent<MeshRenderer>(out var src)) return;

            h.grip.parent.localScale *= 1.28f;
            geo.localScale = Vector3.Scale(geo.localScale, new Vector3(1.17f, .64f, 1.17f));
            var go = new GameObject("Sleeve");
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
            // Match the twelve facets of the imported sleeve at the seam.
            // A raised band and a rounded, closed elbow break up the silhouette.
            const int n = 12;
            var profile = new (float depth, float radius)[]
            {
                (0f, 1f), (.018f, 1.045f), (.048f, 1.045f), (.065f, .94f),
                (.125f, .97f), (.19f, .89f), (.234f, .66f), (.26f, .38f), (.27f, 0f)
            };
            var v = new List<Vector3>();
            var t = new List<int>();
            Vector3 Rim(int i, int ring)
            {
                float a = (i + .5f) * (2f * Mathf.PI / n);
                var p = profile[ring];
                return new Vector3(.066f * p.radius * Mathf.Cos(a), -p.depth, .059f * p.radius * Mathf.Sin(a));
            }
            for (int ring = 0; ring < profile.Length - 1; ring++)
            for (int i = 0; i < n; i++)
            {
                int k = v.Count;
                v.Add(Rim(i, ring));
                v.Add(Rim(i + 1, ring));
                v.Add(Rim(i + 1, ring + 1));
                t.Add(k); t.Add(k + 1); t.Add(k + 2);
                if (ring == profile.Length - 2) continue;
                v.Add(Rim(i, ring + 1));
                t.Add(k); t.Add(k + 2); t.Add(k + 3);
            }
            _sleeve = new Mesh { name = "Sleeve" };
            _sleeve.SetVertices(v); _sleeve.SetTriangles(t, 0);
            _sleeve.RecalculateNormals(); _sleeve.RecalculateBounds();
            return _sleeve;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!_ready || dt <= 0f) return;
            Vector2 look = motor.Controls ? motor.Controls.Look : Vector2.zero;
            _sway = Vector2.Lerp(_sway, new Vector2(-look.x, -look.y) * (swayFromLook / dt), 1f - Mathf.Exp(-10f * dt));
            _sway = Vector2.ClampMagnitude(_sway, .05f);

            Component held = hands.Mode switch
            {
                HoldMode.Wing => hands.HeldWing,
                HoldMode.Pressure => hands.HeldPressure,
                HoldMode.Fuel => hands.HeldFuel,
                // Both hands support the bottom tire of a stack.
                HoldMode.Tires => hands.stack.Tires[0],
                HoldMode.Gun => hands.Gun,
                HoldMode.Jack => hands.GrabbedJack,
                _ => null
            };
            // Transferring ownership to a socket must not restart the grip pose.
            // While the top tire travels, only the right hand goes with it: the
            // left one never lets go of the tire that is still being carried.
            Component right = hands.Placement ? hands.Placement : held;
            bool oneHanded = hands.Placement is Tire && held is Tire;
            Component left = oneHanded ? held : right;
            Vector3 centre = (_l.pos + _r.pos) * .5f;
            Grab(_l, left, centre, dt);
            Grab(_r, right, centre, dt);
            _wasPlacing = hands.Placement;
            bool stacked = held is Tire && !hands.Placement && hands.TireCount >= 2;
            _lowGrip = Mathf.MoveTowards(_lowGrip, stacked ? 1f : 0f, dt / .16f);

            Targets(right, out var pl, out var nl, out var pr, out var nr, out int poseL, out int poseR);
            if (left != right) Targets(left, out pl, out nl, out _, out _, out poseL, out _);
            if (right)
            {
                // Lead with the right hand. The support fingers close a beat later.
                if (_l.t < .85f) poseL = poseSet.IndexOf("reach");
                if (_r.t < .68f) poseR = poseSet.IndexOf("reach");
            }
            else
            {
                float bob = Mathf.Sin(motor.StepPhase * 2f) * .012f * Mathf.Clamp01(motor.Velocity.magnitude / 4f);
                Vector3 sway = cam.right * _sway.x + cam.up * (_sway.y + bob - hiddenDrop);
                pl += sway;
                pr += sway;
                if (_r.t < .8f) poseL = poseR = poseSet.IndexOf("release");
            }
            Drive(_l, pl, nl, poseL, shoulderL, dt);
            Drive(_r, pr, nr, poseR, shoulderR, dt);
        }

        void Grab(Hand h, Component part, Vector3 centre, float dt)
        {
            if (part != h.part)
            {
                h.switching = part is Tire && h.part is Tire;
                h.part = part;
                h.t = 0f;
                h.start = h.pos;
                h.release = _wasPlacing ? Vector3.zero
                    : Vector3.ClampMagnitude(cam.InverseTransformPoint(hands.ReachPoint) - centre, .16f);
            }
            // Reach for the outgoing tire, then ease back to the single tire.
            float duration = !part ? .22f : h.switching && !hands.Placement ? .15f
                : part is PitWing ? .085f : part is Tire ? .09f : .13f;
            h.t = !part && hands.ReachTime < 0f ? 1f : Mathf.Min(1f, h.t + dt / duration);
        }

        // A distant grip can be beyond an arm's length even inside interaction range.
        // Intersect its camera ray with the reach sphere, preserving the exact screen
        // position of the grip without stretching the sleeve.
        Vector3 ReachableGrip(Vector3 p, Vector3 shoulder, float gloveDepth)
        {
            // Foreshorten the view model on long reaches, keeping the same aim ray.
            if (p.z > gloveDepth) p *= gloveDepth / p.z;
            if ((p - shoulder).sqrMagnitude <= maxReach * maxReach) return p;
            Vector3 ray = p.normalized;
            float along = Vector3.Dot(ray, shoulder);
            float chord = maxReach * maxReach - shoulder.sqrMagnitude + along * along;
            if (chord < 0f) return shoulder + Vector3.ClampMagnitude(p - shoulder, maxReach);
            return ray * (along + Mathf.Sqrt(chord));
        }

        void Drive(Hand h, Vector3 position, Vector3 palm, int pose, Vector3 shoulder, float dt)
        {
            Component part = h.part;
            float side = h.left ? -1f : 1f;
            Vector3 target = cam.InverseTransformPoint(position);
            shoulder += new Vector3(side * .04f, -.035f, .155f);
            if (part)
            {
                float grab = Mathf.SmoothStep(0f, 1f, h.t);
                // Leave space for the elbows to exit the frame on high grips.
                float depth = part is FloorJack ? .54f : .625f;
                if (part is FuelCan fuel)
                {
                    // Pass in front of the lower corner during the turn without
                    // changing the grip's screen position or stretching the arm.
                    depth = h.left ? depth - .18f * Mathf.Sin(fuel.PourWeight * Mathf.PI)
                        : Mathf.Lerp(.58f, .50f, fuel.PourWeight);
                }
                h.pos = Vector3.Lerp(h.start, ReachableGrip(target, shoulder, depth), grab);
            }
            else
            {
                float open = Mathf.SmoothStep(0f, 1f, h.t / .38f);
                float lower = Mathf.SmoothStep(0f, 1f, (h.t - .15f) / .85f);
                Vector3 release = h.start + (h.release + Vector3.right * (side * .045f)) * open;
                h.pos = Vector3.Lerp(release, target, lower);
            }

            // The elbow leads the sleeve away from the centre of the view. Keep the
            // right arm outside the can's label and the nozzle while it tilts in.
            Vector3 elbow = new Vector3(h.pos.x + side * .14f, -.45f, .075f);
            if (part is FuelCan can)
            {
                if (h.left) elbow.x -= .34f * can.PourWeight;
                else elbow = new Vector3(h.pos.x + .39f, -.27f + .29f * can.PourWeight, -.075f);
            }
            else if (part is FloorJack fj)
            {
                // On the T-bar the forearms come up almost parallel, like pushing
                // a cart. A plain shaft still flares the elbows away from it.
                elbow = fj.HasBar ? new Vector3(h.pos.x + side * .22f, -.55f, -.03f)
                    : new Vector3(h.pos.x + side * .345f, -.53f, -.06f);
            }
            else if (part is PitWing)
            {
                // Carrying from below: forearms rise from low and close to the body.
                elbow = new Vector3(h.pos.x + side * .045f, -.58f, .03f);
            }
            else if (h.left && part is WheelGun) elbow.x -= .24f;
            Vector3 arm = (h.pos - elbow).normalized;
            arm.z = Mathf.Max(.45f, arm.z);
            arm.y = Mathf.Max(.08f, arm.y);
            arm.Normalize();

            // At very steep angles the requested palm can point along the arm.
            // Retain the previous roll through the singularity, then turn gradually.
            Vector3 previous = Vector3.ProjectOnPlane(h.palm, arm);
            if (previous.sqrMagnitude < .0001f) previous = Vector3.ProjectOnPlane(Vector3.down, arm);
            Vector3 desired = Vector3.ProjectOnPlane(cam.InverseTransformDirection(palm), arm);
            float twist = desired.sqrMagnitude > .01f ? Vector3.SignedAngle(previous, desired, arm) : 0f;
            float maxTwist = follow * 46f * dt;
            h.palm = Quaternion.AngleAxis(Mathf.Clamp(twist, -maxTwist, maxTwist), arm) * previous.normalized;

            var rots = poseSet.poses[pose].rotations;
            float pk = 1f - Mathf.Exp(-(part ? 32f : 23f) * dt);
            bool holding = part && h.t >= (h.left ? .85f : .68f);
            Vector3 curl = FingerCurl(part, h.left);
            Vector3 triggerCurl = part is WheelGun gun && !h.left ? TriggerCurl(gun, position) : curl;
            for (int i = 0; i < h.joints.Count; i++)
            {
                var joint = h.joints[i];
                var rotation = rots[joint.index];
                if (holding && joint.hinge > 0 && !joint.thumb)
                {
                    Vector3 angles = joint.indexFinger ? triggerCurl : curl;
                    rotation = Quaternion.AngleAxis(angles[joint.hinge - 1], Vector3.right);
                }
                else if (holding && joint.thumb && curl.y > 60f)
                {
                    // Oppose the curled fingers with the thumb on narrow handles.
                    float close = joint.hinge == 0 ? 11f : 5f;
                    rotation = Quaternion.AngleAxis(-side * close, Vector3.forward) * rotation;
                }
                h.current[i] = Quaternion.Slerp(h.current[i], rotation, pk);
                joint.t.localRotation = h.current[i];
            }

            Quaternion relRot = Quaternion.Inverse(h.forearm.rotation) * h.grip.rotation;
            Vector3 palmLocal = Vector3.ProjectOnPlane(relRot * h.palmInGrip, Vector3.up);
            if (palmLocal.sqrMagnitude < .0001f) palmLocal = Vector3.forward;
            Quaternion fr = cam.rotation * Quaternion.LookRotation(arm, h.palm)
                * Quaternion.Inverse(Quaternion.LookRotation(Vector3.up, palmLocal));
            // Bend at the wrist independently of the sleeve. Re-solve its origin
            // after the bend, keeping the grip fixed to the moving part.
            Quaternion bend = part ? WristBend(part, h.left, fr * relRot, palm, cam.TransformDirection(arm))
                : Quaternion.identity;
            h.wristOffset = Quaternion.Slerp(h.wristOffset, bend, pk);
            h.grip.parent.localRotation *= h.wristOffset;
            Vector3 relPos = h.forearm.InverseTransformPoint(h.grip.position);
            h.forearm.SetPositionAndRotation(CamPoint(h.pos) - fr * Vector3.Scale(relPos, h.forearm.lossyScale), fr);
        }

        // Joint angles in degrees from the knuckle to the fingertip.
        static Vector3 FingerCurl(Component part, bool left) => part switch
        {
            // Keep the support fingers almost straight along the underside.
            FuelCan when left => new Vector3(9f, 17f, 11f),
            FuelCan => new Vector3(55f, 76f, 57f),
            PressureTool => new Vector3(42f, 62f, 48f),
            WheelGun when left => new Vector3(32f, 52f, 39f),
            WheelGun => new Vector3(51f, 72f, 55f),
            // Wrap the T-bar ends a little tighter than a round shaft.
            FloorJack fj when fj.HasBar => new Vector3(67f, 88f, 67f),
            FloorJack => new Vector3(55f, 76f, 57f),
            // Palms under the near edge, fingers along the underside, tips pressing up.
            PitWing => new Vector3(9f, 13f, 8f),
            Tire => new Vector3(32f, 47f, 32f),
            _ => Vector3.zero
        };

        static Vector3 TriggerCurl(WheelGun gun, Vector3 grip)
        {
            // The trigger travels 8 mm back towards Hand_R. Follow its actual
            // position through spin-up, impact and release.
            float travel = gun.trigger
                ? Mathf.InverseLerp(.035f, .027f, Vector3.Dot(grip - gun.trigger.position, gun.transform.forward))
                : gun.Running ? 1f : 0f;
            return Vector3.Lerp(new Vector3(42f, 62f, 44f), new Vector3(54f, 69f, 49f), travel);
        }

        static Quaternion WristBend(Component part, bool left, Quaternion grip, Vector3 palm, Vector3 arm)
        {
            // Local +Y points along the extended fingers, +Z points into the palm.
            Vector3 fingers = arm;
            if (part is WheelGun gun)
                fingers = left ? -gun.transform.right - gun.transform.forward * .43f : -gun.transform.forward;
            else if (part is FuelCan can)
                fingers = left ? can.transform.forward : arm;
            else if (part is FloorJack jack)
                fingers = Vector3.ProjectOnPlane(arm, jack.HasBar ? jack.GripRight : jack.GripPoint - jack.handle.position);

            fingers = Vector3.ProjectOnPlane(fingers, palm);
            if (fingers.sqrMagnitude < .01f) return Quaternion.identity;
            Quaternion offset = Quaternion.Inverse(grip) * Quaternion.LookRotation(palm, fingers);
            float limit = part is FloorJack ? 24f : !left && part is FuelCan ? 8f : 48f;
            return Quaternion.RotateTowards(Quaternion.identity, offset, limit);
        }

        Vector3 CamPoint(Vector3 local) => cam.TransformPoint(local);

        void Targets(Component part, out Vector3 pl, out Vector3 nl, out Vector3 pr, out Vector3 nr, out int poseL, out int poseR)
        {
            int idle = poseSet.IndexOf("idle"), grip = poseSet.IndexOf("grip"), tool = poseSet.IndexOf("tool"),
                trig = poseSet.IndexOf("trigger");
            // default: rest pose a bit lower and further out, palms down
            pl = CamPoint(_l.restGripPosInCam + new Vector3(-0.04f, -0.12f, 0.12f));
            pr = CamPoint(_r.restGripPosInCam + new Vector3(0.04f, -0.12f, 0.12f));
            nl = nr = -cam.up;
            poseL = poseR = idle;
            switch (part)
            {
                case Tire tire:
                {
                    var bottom = tire.transform;
                    Vector3 c = bottom.position;
                    Vector3 axle = bottom.right;
                    Vector3 right = Vector3.ProjectOnPlane(cam.right, axle).normalized;
                    if (right.sqrMagnitude < .01f) right = cam.right;
                    // Follow the shoulder of the tread from the top of a flat
                    // tire to the near edge as it turns upright on the hub.
                    float upright = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.18f, .76f, Vector3.Dot(axle, cam.forward)));
                    // Slide around the near sides of the bottom tread as a
                    // pair forms. Keep the gloves below the seam between tires.
                    float wrap = Mathf.SmoothStep(0f, 1f, _lowGrip) * (1f - upright);
                    Vector3 near = Vector3.Cross(axle, right) * wrap;
                    Vector3 edge = axle * Mathf.Lerp(.116f - .008f * wrap, -.096f, upright) + near * .115f;
                    Vector3 inward = axle * Mathf.Lerp(-.47f + .26f * wrap, .34f, upright) - near * .36f;
                    float radius = Mathf.Lerp(.327f, .336f, wrap);
                    pl = c - right * radius + edge;
                    pr = c + right * radius + edge;
                    nl = (right + inward).normalized;
                    nr = (-right + inward).normalized;
                    poseL = poseR = grip;
                    break;
                }
                case PitWing wing:
                {
                    var wt = wing.transform;
                    // A rack pickup and the destination socket can face opposite
                    // directions. Slide along the near lip as it turns, never swap arms.
                    Vector3 right = Vector3.ProjectOnPlane(cam.right, wt.up).normalized;
                    if (right.sqrMagnitude < .01f) right = wt.right;
                    float alignment = Vector3.Dot(right, wt.right);
                    bool front = wing.End == Axle.Front;
                    Vector3 localRight = wt.InverseTransformDirection(right);
                    // Through an edge-on turn, slide towards opposite edges
                    // of the chord so the gloves stay apart on the same foil.
                    Vector3 Grip(float side)
                    {
                        float x = side * Mathf.Clamp(alignment * 1.8f, -1f, 1f) * (front ? .34f : .31f);
                        float z = Mathf.Clamp(-alignment * .19f + side * localRight.z * .18f, -.187f, .17f);
                        float leading = Mathf.InverseLerp(-.187f, .17f, z);
                        float y = front ? Mathf.Lerp(.065f, -.088f, leading) : Mathf.Lerp(.187f, .094f, leading);
                        if (front) y = Mathf.Lerp(.1f, y, Mathf.InverseLerp(.105f, .18f, Mathf.Abs(x)));
                        return wt.TransformPoint(x, y, z);
                    }
                    // Support the near edge from below like a heavy tray: palms up and
                    // slightly inwards, the hands just under the lip.
                    Vector3 under = Vector3.ProjectOnPlane(cam.forward, wt.up).normalized;
                    // Palms flat under the lip with nearly straight fingers, so no
                    // fingertip curls up through the foil; the heels of the hands
                    // stay just in front of the edge. The two wrists differ by a few degrees.
                    Vector3 drop = -wt.up * .07f + under * .005f;
                    pl = Grip(-1f) + drop;
                    pr = Grip(1f) + drop;
                    nl = (wt.up * .9f + right * .34f + under * .2f).normalized;
                    nr = (wt.up * .9f - right * .26f + under * .3f).normalized;
                    poseL = poseR = grip;
                    break;
                }
                case PressureTool nozzle:
                    nozzle.GetGrips(out pl, out nl, out pr, out nr);
                    poseL = poseR = grip;
                    break;
                case FuelCan fuel:
                {
                    var can = fuel.transform;
                    pr = can.TransformPoint(.096f, .398f, 0f);
                    nr = (-can.up - can.right * .20f).normalized;
                    // Slide under the bottom rim as the nozzle rises. Both the
                    // support point and the palm turn with the can on return.
                    float lift = Mathf.SmoothStep(0f, 1f, fuel.PourWeight / .65f);
                    // As the base turns edge-on, seat the palm closer to the
                    // lower rim so it remains in contact from the rear as well.
                    float facing = Mathf.InverseLerp(0f, .2f, Vector3.Dot(can.up, cam.forward));
                    float rim = Mathf.SmoothStep(-.064f, -.014f, facing);
                    Vector3 support = Vector3.Lerp(new Vector3(-.228f, .080f, -.075f),
                        new Vector3(-.126f, rim, -.04f), lift);
                    // Draw the fingertips clear of the near side first, then
                    // sweep in under the base without cutting through the rim.
                    float clear = Mathf.Sin(Mathf.PI * Mathf.Clamp01(fuel.PourWeight / .48f));
                    support.x -= .045f * Mathf.Sin(lift * Mathf.PI) + .026f * clear;
                    support.z -= .196f * clear;
                    pl = can.TransformPoint(support);
                    nl = Vector3.Slerp((can.right + can.up).normalized, can.up, lift);
                    poseL = poseR = grip;
                    break;
                }
                case WheelGun g:
                {
                    if (g != _gunCached) { _gunCached = g; _gunGripR = g.transform.Find("Hand_R"); }
                    Transform gt = g.transform;
                    // right hand on the pistol grip, trigger finger on the trigger;
                    // left hand under the body, palm up, supporting the weight
                    pr = _gunGripR ? _gunGripR.position : gt.TransformPoint(new Vector3(0, -0.05f, 0.02f));
                    // The barrel points along -Z, so the support hand belongs on +X.
                    pl = gt.TransformPoint(.031f, .038f, -.128f);
                    nr = gt.right;            // gun barrel is local -Z, so its own "right" is -X: palm faces +X
                    nl = (gt.up - gt.right * .22f).normalized;
                    poseR = g.Running ? trig : tool;
                    poseL = grip;
                    break;
                }
                case FloorJack j when j.HasBar:
                {
                    // Cart-style grip on the two rubber ends of the T-bar,
                    // palms down and a little forward, wrists straight.
                    Vector3 bar = j.GripRight;
                    if (Vector3.Dot(bar, cam.right) < 0f) bar = -bar;
                    Vector3 c = j.BarCentre;
                    pl = c - bar * j.BarGripOffset;
                    pr = c + bar * j.BarGripOffset;
                    Vector3 down = Vector3.ProjectOnPlane(-cam.up + cam.forward * .35f, bar).normalized;
                    // Slightly different wrist rolls read as two real hands.
                    nl = (down + bar * .08f).normalized;
                    nr = (down - bar * .115f).normalized;
                    poseL = poseR = grip;
                    break;
                }
                case FloorJack j:
                {
                    Vector3 gp = j.GripPoint;
                    // Choose the leftmost grip in perspective. Keep the order
                    // near head-on to avoid swapping hands on every pump stroke.
                    Vector3 along = (gp - j.handle.position).normalized;
                    Vector3 centre = gp - along * .143f;
                    Vector3 axis = cam.InverseTransformDirection(along);
                    Vector3 view = cam.InverseTransformPoint(centre);
                    float spread = axis.x - axis.z * view.x / Mathf.Max(.2f, view.z);
                    if (Mathf.Abs(spread) > .12f || _r.t < 1f) _jackTipOnLeft = spread < 0f;
                    float order = _jackTipOnLeft ? -1f : 1f;
                    _jackOrder = _r.t < 1f ? order : Mathf.MoveTowards(_jackOrder, order, Time.deltaTime * 22f);
                    Vector3 side = Vector3.ProjectOnPlane(cam.right, along).normalized;
                    Vector3 span = along * (.143f * _jackOrder) + side * .018f;
                    pl = centre - span;
                    pr = centre + span;
                    // End-on, the two contacts project to almost the same point.
                    // Seat the fingers on opposite sides of the shaft. At the
                    // .54 m view-model depth the two curled grips need 83 mm.
                    Vector3 l = cam.InverseTransformPoint(pl), r = cam.InverseTransformPoint(pr);
                    if (l.z > .1f && r.z > .1f)
                    {
                        float gap = r.x / r.z - l.x / l.z;
                        float shift = Mathf.Clamp((.083f / .54f - gap) * .5f, 0f, .065f);
                        pl -= cam.right * (shift * l.z);
                        pr += cam.right * (shift * r.z);
                    }
                    Vector3 down = Vector3.ProjectOnPlane(-cam.up + Vector3.down * .55f, along).normalized;
                    nl = (down + side * .65f).normalized;
                    nr = (down - side * .65f).normalized;
                    poseL = poseR = grip;
                    break;
                }
            }
        }
    }
}
