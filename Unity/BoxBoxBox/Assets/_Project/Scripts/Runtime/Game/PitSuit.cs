using UnityEngine;

namespace BoxBoxBox
{
    // One-way presentation boundary. A rigged model can use the same world-space
    // targets and animate its own skeleton without writing back to the controller.
    internal interface IMechanicView
    {
        bool Visible { set; }
        void Pose(in MechanicPose pose);
    }

    internal readonly struct MechanicPose
    {
        internal readonly Transform Root, Head;
        internal readonly Pose Left, Right;
        internal readonly Vector3 Velocity;
        internal readonly float EyeHeight, StepPhase;
        internal readonly bool Free;
        internal readonly bool Replica;

        internal MechanicPose(Transform body,Transform head,Transform left,Transform right,bool free,Vector3 velocity,float phase)
        {
            Root=body; Head=head;
            Left=new Pose(left.position,left.rotation); Right=new Pose(right.position,right.rotation);
            Velocity=velocity; StepPhase=phase; EyeHeight=head.position.y-body.position.y;
            Free=free; Replica=true;
        }

        internal MechanicPose(PlayerHands hands, FPSHands arms)
        {
            Replica=false;
            var m = hands.motor;
            Root = m.transform;
            Head = m.head;
            Left = new Pose(arms.gripL.position, arms.gripL.rotation);
            Right = new Pose(arms.gripR.position, arms.gripR.rotation);
            Free = hands.HandsFree && !hands.Placement;
            var teammate = hands.GetComponent<Teammate>();
            if (Free && teammate && teammate.Supporting && teammate.Supporting.HeldWing)
            {
                var wing = teammate.Supporting.HeldWing.transform;
                Vector3 point = wing.position + wing.right * Mathf.Sign(Vector3.Dot(wing.right, Root.position-wing.position)) * .62f;
                var shoulder = Head.position - Vector3.up * .27f;
                point = shoulder + Vector3.ClampMagnitude(point - shoulder,.63f);
                Left = new Pose(point-Root.right*.11f,wing.rotation);
                Right = new Pose(point+Root.right*.11f,wing.rotation);
                Free = false;
            }
            Velocity = m.Velocity;
            StepPhase = m.StepPhase;
            EyeHeight = m.EyeHeight;
        }
    }

    internal static class MechanicLayers
    {
        internal const int HostView = 28, GuestView = 29, GuestUI = 30;
        internal static int HostMask(int mask) => (mask | 1 << HostView) & ~((1 << GuestView) | (1 << GuestUI));
        internal static int GuestMask(int mask) => (mask | 1 << GuestView | 1 << GuestUI) & ~(1 << HostView);
        internal static FPSHands Bind(PlayerHands hands, int layer)
        {
            var arms = hands.GetComponentInChildren<FPSHands>();
            foreach (var r in arms.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = layer;
            return arms;
        }
    }

    // Cosmetic only: the CharacterController remains the one solid body.
    // Use the real grip locations when working and a walking gait when idle.
    internal sealed class PitSuit : IMechanicView
    {
        readonly GameObject root;
        public bool Visible { set => root.SetActive(value); }
        readonly Transform _helmet, _torso;
        readonly Transform[] _legs = new Transform[2], _boots = new Transform[2],
            _upper = new Transform[2], _lower = new Transform[2], _gloves = new Transform[2];

        internal PitSuit(Transform parent, Material team, int layer, Material suit, Material visor, Material stripe)
        {
            root = new GameObject("Pit suit");
            root.transform.SetParent(parent, false);
            Transform Group(string name)
            {
                var group = new GameObject(name).transform;
                group.SetParent(root.transform, false);
                return group;
            }
            Transform Part(Transform parent, Material paint, Vector3 p, Vector3 size, PrimitiveType shape = PrimitiveType.Sphere)
            {
                var go = GameObject.CreatePrimitive(shape);
                var solid = go.GetComponent<Collider>();
                solid.enabled = false;
                Object.Destroy(solid);
                go.layer = layer;
                go.GetComponent<Renderer>().sharedMaterial = paint;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = p;
                go.transform.localScale = size;
                return go.transform;
            }
            _helmet = Group("Helmet");
            Part(_helmet, team, Vector3.zero, new(.42f,.43f,.44f));
            Part(_helmet, stripe, new(0,.05f,0), new(.085f,.355f,.45f));
            Part(_helmet, visor, new(0,.006f,.083f), new(.438f,.224f,.345f));
            Part(_helmet, team, new(0,-.118f,.095f), new(.34f,.145f,.305f));
            _torso = Group("Overalls");
            Part(_torso, suit, Vector3.zero, new(.5f,.86f,.35f), PrimitiveType.Sphere);
            Part(_torso, team, new(0,.178f,0), new(.57f,.26f,.335f));
            Part(_torso, stripe, new(0,.095f,0), new(.495f,.065f,.36f));
            Part(_torso, visor, new(0,-.18f,0), new(.466f,.095f,.333f), PrimitiveType.Cube);
            for (int i=0; i<2; ++i)
            {
                float side = i == 0 ? -1f : 1f;
                Part(_helmet, visor, new(side*.206f,-.026f,0), new(.044f,.115f,.115f));
                Part(_helmet, team, new(side*.224f,-.026f,0), new(.027f,.083f,.083f));
                _legs[i] = Part(root.transform, suit, default, Vector3.one, PrimitiveType.Capsule);
                _boots[i] = Part(root.transform, visor, default, new(.202f,.16f,.33f), PrimitiveType.Cube);
                _upper[i] = Part(root.transform, team, default, Vector3.one, PrimitiveType.Capsule);
                _lower[i] = Part(root.transform, suit, default, Vector3.one, PrimitiveType.Capsule);
                _gloves[i] = Part(root.transform, stripe, default, new(.135f,.15f,.17f));
            }
        }

        static void Link(Transform part, Vector3 a, Vector3 b, float width)
        {
            part.position = (a+b)*.5f;
            part.rotation = Quaternion.FromToRotation(Vector3.up, b-a);
            part.localScale = new Vector3(width, ((b-a).magnitude + width*.7f)*.5f, width);
        }

        public void Pose(in MechanicPose pose)
        {
            var body = pose.Root;
            var eye = pose.Head;
            _helmet.SetPositionAndRotation(eye.position, Quaternion.Slerp(body.rotation, eye.rotation, .6f));
            var hip = body.position + Vector3.up * (pose.EyeHeight * .51f);
            var shoulder = eye.position - Vector3.up * .29f;
            _torso.position = Vector3.Lerp(hip, shoulder, .44f);
            _torso.rotation = Quaternion.FromToRotation(Vector3.up, shoulder-hip) * body.rotation;
            float step = Mathf.Clamp01(Vector3.ProjectOnPlane(pose.Velocity, Vector3.up).magnitude / 3f);
            for (int i=0; i<2; ++i)
            {
                float side = i == 0 ? -1f : 1f;
                float pace = side * Mathf.Sin(pose.StepPhase) * step;
                Vector3 foot = body.TransformPoint(new Vector3(side*.118f,
                    .085f + .087f * Mathf.Max(0,side*Mathf.Cos(pose.StepPhase))*step, .05f + pace*.26f));
                _boots[i].position = foot;
                Link(_legs[i], hip + body.right*(side*.117f), foot, .19f);
                Vector3 joint = shoulder + body.right*(side*.245f);
                Vector3 palm = pose.Free
                    ? joint - Vector3.up*.565f + body.forward*(.08f - pace*.18f)
                    : (i == 0 ? pose.Left : pose.Right).position;
                Vector3 elbow = (joint+palm)*.5f + body.right*(side*.08f) - Vector3.up*.095f;
                Link(_upper[i], joint, elbow, .16f);
                Link(_lower[i], elbow, palm, .14f);
                _gloves[i].position = palm;
            }
        }
    }
}
