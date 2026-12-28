using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Table = BoxBoxBox.PilotPoseTable;

namespace BoxBoxBox
{
    // Compile in the same assembly as PitSuit. No input, physics or net messages.
    internal sealed class PilotMechanicView : IMechanicView
    {
        const float Scale = 1.62f / 1.36014f;
        readonly Transform shell;
        readonly Transform[] joints = new Transform[Table.Names.Length];
        readonly Quaternion[] bind = new Quaternion[Table.Names.Length];
        readonly Quaternion[] delta = new Quaternion[Table.Names.Length];
        readonly int head;
        readonly Limb[] sides;
        float carry;
        bool initialized;
        internal float MaxGripMissMetres { get; private set; }
        internal static readonly Bounds Envelope = new(new Vector3(0,.84f,.1f), new Vector3(2.02f,2.14f,2.12f));
        public bool Visible { set { shell.gameObject.SetActive(value); if (!value) initialized=false; } }

        internal static IMechanicView Create(GameObject prefab, Transform player, Material team, int layer,
            Material suit, Material visor, Material stripe)
        {
            if (prefab)
            {
                var holder = new GameObject("Pilot teammate");
                holder.SetActive(false);
                holder.transform.SetParent(player,false);
                try
                {
                    var rig=Object.Instantiate(prefab, holder.transform, false);
                    var result=new PilotMechanicView(holder.transform,rig,layer,team.color);
                    holder.SetActive(true);
                    return result;
                }
                catch (Exception e)
                {
                    Object.Destroy(holder);
                    Debug.LogWarning("Pilot rig rejected, using PitSuit. " + e.Message);
                }
            }
            return new PitSuit(player,team,layer,suit,visor,stripe);
        }

        internal static Bounds LocalEnvelope(Transform space, Transform target)
        {
            var m = target.worldToLocalMatrix * space.localToWorldMatrix;
            var b = new Bounds(m.MultiplyPoint3x4(Envelope.center),Vector3.zero);
            for (int i=0;i<8;i++)
            {
                Vector3 dir = new((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                b.Encapsulate(m.MultiplyPoint3x4(Envelope.center+Vector3.Scale(Envelope.extents,dir)));
            }
            return b;
        }

        PilotMechanicView(Transform holder,GameObject rig,int layer,Color team)
        {
            shell=holder;
            if (rig.GetComponentInChildren<Collider>(true) || rig.GetComponentInChildren<Rigidbody>(true)
                || rig.GetComponentInChildren<MonoBehaviour>(true)) throw new Exception("Visuals only");
            foreach (var a in rig.GetComponentsInChildren<Animator>(true)) { a.applyRootMotion=false; a.enabled=false; }
            foreach (var a in rig.GetComponentsInChildren<Animation>(true)) a.enabled=false;
            var map=new Dictionary<string,Transform>();
            foreach (var t in holder.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer=layer;
                if (Array.IndexOf(Table.Names,t.name)>=0) map.Add(t.name,t);
            }
            // Generic FBX prefabs may be serialized at the first authored sample.
            // Recognise only a full bind or full idle pose, never a mix of frames.
            int pelvis=Array.IndexOf(Table.Names,"pelvis");
            var hips=holder.InverseTransformPoint(map["pelvis"].position);
            bool idle=Vector3.Distance(hips,Table.Bind[pelvis])>.003f;
            var reference=new Vector3[joints.Length];
            for (int i=0;i<joints.Length;i++)
            {
                var t=joints[i]=map[Table.Names[i]];
                int p=Table.Parents[i];
                reference[i]=idle ? (p<0 ? Table.Offsets[i] : reference[p]+Table.Rotations[p]*Table.Offsets[i])
                    : Table.Bind[i];
                var actual=holder.InverseTransformPoint(t.position);
                if ((p>=0 && joints[p]!=t.parent) || Vector3.Distance(actual,reference[i])>.003f)
                    throw new Exception($"Unexpected imported pose at {t.name}: {actual:F4} vs {reference[i]:F4}");
                var current=Quaternion.Inverse(holder.rotation)*t.rotation;
                bind[i]=idle?Quaternion.Inverse(Table.Rotations[i])*current:current;
            }
            head=Array.IndexOf(Table.Names,"head");
            sides=new[]{new Limb(map,"_L",-1),new Limb(map,"_R",1)};
            var skins=rig.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skins.Length!=1 || skins[0].sharedMaterials.Length!=2) throw new Exception("Unexpected skins or slots");
            holder.localScale=Vector3.one*Scale;
            foreach (var skin in skins)
            {
                var mats=skin.sharedMaterials;
                int paintIndex=Array.FindIndex(mats,m=>m && m.name=="M_BBB_Mechanic_Paint");
                if (!skin.sharedMesh || paintIndex<0 || !mats[1-paintIndex] ||
                    mats[1-paintIndex].name!="M_BBB_Mechanic_Visor" ||
                    !mats[paintIndex].HasProperty("_TeamColor")) throw new Exception("Missing pilot materials");
                skin.rootBone=joints[0];
                skin.updateWhenOffscreen=false;
                skin.localBounds=LocalEnvelope(holder,skin.rootBone);
                var block=new MaterialPropertyBlock();
                skin.GetPropertyBlock(block,paintIndex);
                block.SetColor("_TeamColor",team);
                block.SetFloat("_TeamMix",1f);
                skin.SetPropertyBlock(block,paintIndex);
            }
            // CoopChecks locates the actual moving visual root at this path.
            holder.name="Pit suit";
            rig.name="Overalls";
            rig.SetActive(true);
        }

        public void Pose(in MechanicPose pose)
        {
            var root=pose.Root;
            var rot=root.rotation;
            float crouch=Mathf.InverseLerp(1.62f,1f,pose.EyeHeight);
            float target=pose.Free?0f:1f;
            carry=initialized?Mathf.MoveTowards(carry,target,(pose.Replica?Time.unscaledDeltaTime:Time.deltaTime)*8f):target;
            initialized=true;
            shell.SetPositionAndRotation(root.position,rot);
            int n=joints.Length;
            for (int i=0;i<n;i++)
            {
                var d=Table.Rotations;
                var v=Table.Offsets;
                delta[i]=Quaternion.Slerp(Quaternion.Slerp(d[i],d[i+n],carry),d[i+2*n],crouch);
                Vector3 offset=Vector3.Lerp(Vector3.Lerp(v[i],v[i+n],carry),v[i+2*n],crouch);
                int p=Table.Parents[i];
                var anchor=p<0?shell.position:joints[p].position;
                if (p>=0) offset=delta[p]*offset;
                joints[i].SetPositionAndRotation(anchor+rot*(offset*Scale),rot*delta[i]*bind[i]);
            }
            var gaze=pose.Head.rotation*Quaternion.Inverse(rot);
            joints[head].rotation=Quaternion.RotateTowards(Quaternion.identity,gaze,38)*joints[head].rotation;
            float stride=Mathf.Clamp01(Vector3.ProjectOnPlane(pose.Velocity,Vector3.up).magnitude/3f)*(1f-crouch);
            MaxGripMissMetres=0;
            for (int i=0;i<2;i++)
            {
                var side=sides[i];
                float gait=side.sign*Mathf.Sin(pose.StepPhase)*stride;
                if (stride>.001f)
                {
                    var foot=side.foot;
                    var to=foot.position + root.forward*(gait*.19f) +
                        root.up*(Mathf.Max(0,side.sign*Mathf.Cos(pose.StepPhase))*stride*.088f);
                    Solve(side.thigh,side.knee,foot,to,root.forward,foot.rotation);
                }
                if (pose.Free)
                {
                    side.upper.rotation=Quaternion.AngleAxis(gait*21f,root.right)*side.upper.rotation;
                    continue;
                }
                // FPSHands specifies palm along the grip's forward axis. Preserve the authored
                // wrist roll as far as possible, let the wrist turn at most 65 degrees.
                var grip=i==0?pose.Left:pose.Right;
                var line=(side.fingers.position-side.hand.position).normalized;
                var normal=Vector3.ProjectOnPlane(side.prop.position-side.hand.position,line);
                var twist=normal.sqrMagnitude>1e-7f
                    ?Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(normal,grip.rotation*Vector3.forward),65f)
                    :Quaternion.identity;
                var wrist=grip.position-twist*(side.prop.position-side.hand.position);
                Solve(side.upper,side.elbow,side.hand,wrist,root.right*(.62f*side.sign)-root.up,twist*side.hand.rotation);
                MaxGripMissMetres=Mathf.Max(MaxGripMissMetres,Vector3.Distance(side.prop.position,grip.position));
            }
        }

        static void Solve(Transform a,Transform b,Transform c,Vector3 target,Vector3 pole,Quaternion orientation)
        {
            var v=target-a.position;
            float x=Vector3.Distance(a.position,b.position),y=Vector3.Distance(b.position,c.position);
            if(v.sqrMagnitude<1e-9f || Mathf.Min(x,y)<.0001f) return;
            var dir=v.normalized;
            float d=Mathf.Clamp(v.magnitude,Mathf.Abs(x-y)+.0001f,x+y-.0001f);
            var bend=Vector3.ProjectOnPlane(pole,dir);
            if (bend.sqrMagnitude<.0001f) bend=Vector3.ProjectOnPlane(b.position-a.position,dir);
            if (bend.sqrMagnitude<1e-8f) bend=Vector3.Cross(dir,Mathf.Abs(dir.y)<.9f?Vector3.up:Vector3.right);
            float h=(x*x+d*d-y*y)/(2*d);
            var elbow=dir*h+bend.normalized*Mathf.Sqrt(Mathf.Max(0,x*x-h*h));
            a.rotation=Quaternion.FromToRotation(b.position-a.position,elbow)*a.rotation;
            b.rotation=Quaternion.FromToRotation(c.position-b.position,a.position+dir*d-b.position)*b.rotation;
            c.rotation=orientation;
        }
        sealed class Limb
        {
            internal readonly Transform upper,elbow,hand,prop,fingers,thigh,knee,foot;
            internal readonly int sign;
            internal Limb(Dictionary<string,Transform> d,string suffix,int s)
            {
                sign=s; upper=d["upperarm"+suffix]; elbow=d["forearm"+suffix];
                hand=d["hand"+suffix]; prop=d["prop"+suffix]; fingers=d["fingers1"+suffix];
                thigh=d["thigh"+suffix]; knee=d["calf"+suffix]; foot=d["foot"+suffix];
            }
        }
    }
}



