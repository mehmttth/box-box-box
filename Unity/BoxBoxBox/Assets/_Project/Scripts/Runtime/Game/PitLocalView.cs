using System;
using System.Collections.Generic;
using UnityEngine;
using static BoxBoxBox.PitLayout;
using Object=UnityEngine.Object;

namespace BoxBoxBox
{
    // Display-only copy. The paused guest garage retains all its own transforms,
    // colliders, inventory and camera controller. No physics object is cloned.
    internal sealed class PitLocalView : IDisposable
    {
        readonly GameObject root=new("Remote pit presentation");
        readonly Dictionary<int,Transform> sources=new();
        readonly Transform[] nodes=new Transform[Nuts+TireCount];
        readonly int[] flags=new int[Nuts+TireCount];
        readonly List<Renderer> suppressed=new();
        readonly List<Material> paints=new();
        readonly MeshRenderer[] rubber=new MeshRenderer[TireCount];
        readonly Camera original,eye;
        readonly Tire tire;
        readonly IMechanicView teammate;
        readonly Canvas[] boards;
        bool wasEnabled;
        float phase;
        uint displayed;
        internal bool Active { get; private set; }

        internal PitLocalView(PitStopSession s)
        {
            root.SetActive(false);
            original=s.playerCamera.cam;
            tire=s.tirePrefab;
            boards=s.Board ? s.Board.GetComponentsInChildren<Canvas>(true) : Array.Empty<Canvas>();
            try
            {
                var car=s.car;
                var arms=s.hands.GetComponentInChildren<FPSHands>(true);
                sources[Body]=car.chassis.Find("Body/Core");
                sources[Can]=car.Fuel.transform;
                sources[Port]=car.Fuel.Inlet;
                sources[Gun]=s.gun.transform;
                for(int i=0;i<6;i++) sources[Wings+i]=PitStateFeed.Wing(car,i).Model.transform;
                for(int i=0;i<JackCount;i++)
                {
                    var jack=s.jacks[i];
                    sources[Jacks+i]=jack.transform;
                    sources[JackParts+3*i]=jack.handle;
                    sources[JackParts+3*i+1]=jack.liftArm;
                    sources[JackParts+3*i+2]=jack.saddle;
                }
                for(int i=0;i<TireCount;i++)
                {
                    sources[Tires+i]=s.SpawnedTires[i].transform;
                    sources[Nuts+i]=s.SpawnedTires[i].centerLock;
                }
                sources[Arms+2]=arms.forearmL; sources[Arms+3]=arms.forearmR;
                sources[Arms+4]=arms.gripL; sources[Arms+5]=arms.gripR;

                var roots=new HashSet<Transform>();
                foreach(var pair in sources) roots.Add(MeshRoot(pair.Key,pair.Value));
                foreach(var pair in sources) Copy(pair.Key,pair.Value,roots);
                Copy(Spare,s.gun.transform,roots);
                foreach(int id in new int[]{Players,HostEye,Eye,Arms,Arms+1}) Node(id);
                eye=nodes[Eye].gameObject.AddComponent<Camera>();
                eye.CopyFrom(original);
                eye.targetTexture=null;
                eye.enabled=true;
                eye.cullingMask=MechanicLayers.GuestMask(original.cullingMask)&~(1<<MechanicLayers.GuestUI);
                var shader=Shader.Find("Universal Render Pipeline/Lit");
                Material Paint(Color color)
                {
                    var mat=new Material(shader){color=color};
                    paints.Add(mat);
                    return mat;
                }
                teammate=PilotMechanicView.Create(Resources.Load<GameObject>("BBB_Teammate"),
                    nodes[Players],Paint(new Color(1,.32f,.045f)),MechanicLayers.GuestView,
                    Paint(new Color(.055f,.10f,.2f)),Paint(new Color(.022f,.032f,.06f)),Paint(Color.white));
                // Gather gameplay renderers once. Static scenery remains on its original layers.
                var hidden=new HashSet<Renderer>();
                void Hide(Transform t)
                {
                    if(t) foreach(var r in t.GetComponentsInChildren<Renderer>(true)) hidden.Add(r);
                }
                Hide(s.player.transform); Hide(s.transform); Hide(car.transform);
                if(s.Board) Hide(s.Board.transform);
                if(s.Air.Spare) Hide(s.Air.Spare.transform);
                foreach(var t in roots) Hide(t);
                foreach(var r in hidden) if(!r.forceRenderingOff) suppressed.Add(r);
                Array.Fill(flags,-1);
            }
            catch { Dispose(); throw; }
        }

        Transform Node(int id)
        {
            var t=new GameObject("Replica "+id).transform;
            t.SetParent(root.transform,false);
            nodes[id]=t;
            return t;
        }

        // Separate moving child parts (nut, jack arm, grip) each get their own
        // network pose. Mesh offsets are measured in metres from that pose.
        static Transform MeshRoot(int id,Transform source)
        {
            // The grip is a marker beside the finger joints under Wrist_L/R.
            // Exclude that entire branch from the sleeve, but keep the offsets
            // relative to the transmitted grip, not the wrist pivot.
            if(id==Arms+4 || id==Arms+5)
            {
                var wrist=source.parent;
                if(wrist && wrist.name==(id==Arms+4?"Wrist_L":"Wrist_R")) return wrist;
            }
            return source;
        }

        void Copy(int id,Transform source,HashSet<Transform> roots)
        {
            var anchor=Node(id);
            var branch=MeshRoot(id,source);
            var inv=Quaternion.Inverse(source.rotation);
            foreach(var src in branch.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(src.name.Contains("Outline") || src.name.Contains("ContactShadow")) continue;
                var t=src.transform;
                while(t!=branch && !roots.Contains(t)) t=t.parent;
                if(t!=branch || !src.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
                var go=new GameObject(src.name,typeof(MeshFilter),typeof(MeshRenderer));
                go.layer=MechanicLayers.GuestView;
                go.transform.SetParent(anchor,false);
                go.transform.localPosition=inv*(src.transform.position-source.position);
                go.transform.localRotation=inv*src.transform.rotation;
                go.transform.localScale=src.transform.lossyScale;
                go.GetComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
                var r=go.GetComponent<MeshRenderer>();
                r.sharedMaterials=src.sharedMaterials;
                r.shadowCastingMode=src.shadowCastingMode;
                if(id>=Tires && id<Tires+TireCount && src==source.GetComponent<Tire>().tireRenderer)
                    rubber[id-Tires]=r;
            }
            if((id==Body || id==Gun || id==Can || id>=Wings && id<Wings+6 ||
                id>=Tires && id<Tires+TireCount) && anchor.childCount==0)
                throw new InvalidOperationException("No visual source for "+id);
        }

        void Appearance(int id,int value)
        {
            if(id==Body || id>=Wings && id<Wings+6)
                foreach(var r in nodes[id].GetComponentsInChildren<MeshRenderer>(true))
                    PitCar.SetLivery(r,(value&4)!=0);
            if(id==Port || id>=Wings && id<Wings+6 || id>=Nuts)
                nodes[id].gameObject.SetActive((value&Hidden)==0);
            if(id<Tires || id>=Tires+TireCount) return;
            var mesh=rubber[id-Tires];
            if(!mesh) return;
            bool worn=(value&8)!=0;
            var mats=mesh.sharedMaterials;
            for(int i=0;i<mats.Length;i++)
            {
                if(tire.freshMaterials!=null && tire.wornMaterials!=null)
                    for(int j=0;j<Math.Min(tire.freshMaterials.Length,tire.wornMaterials.Length);j++)
                        if(mats[i]==tire.freshMaterials[j] || mats[i]==tire.wornMaterials[j])
                            mats[i]=worn?tire.wornMaterials[j]:tire.freshMaterials[j];
                if(tire.freshMaterial && tire.wornMaterial && (mats[i]==tire.freshMaterial || mats[i]==tire.wornMaterial))
                    mats[i]=worn?tire.wornMaterial:tire.freshMaterial;
            }
            mesh.sharedMaterials=mats;
        }

        readonly List<Canvas> disabled=new();

        internal void Present(PitReplica view)
        {
            float dt=Time.unscaledDeltaTime;
            float blend=Active ? 1-Mathf.Exp(-36*dt) : 1;
            Vector3 previous=nodes[Players].position;
            for(int i=0;i<view.Count;i++)
            {
                var p=view[i];
                int id=p.Id;
                if(id>=nodes.Length || !nodes[id]) continue;
                Transform t=nodes[id];
                var pos=new Vector3(p.X,p.Y,p.Z);
                var rot=new Quaternion(p.Qx,p.Qy,p.Qz,p.Qw).normalized;
                float k=(pos-t.position).sqrMagnitude>4 ? 1 : blend;
                t.SetPositionAndRotation(Vector3.Lerp(t.position,pos,k),Quaternion.Slerp(t.rotation,rot,k));
                int f=p.Flags&127;
                if(flags[id]!=f) { flags[id]=f; Appearance(id,f); }
            }
            if(!Active || displayed!=view.Tick)
            {
                nodes[Spare].gameObject.SetActive(view.TryGet(Spare,out _));
                eye.fieldOfView=flags[Eye];
                displayed=view.Tick;
            }
            if(!Active)
            {
                wasEnabled=original.enabled;
                Active=true;
                foreach(var r in suppressed) if(r) r.forceRenderingOff=true;
                foreach(var c in boards) if(c && c.enabled) { disabled.Add(c); c.enabled=false; }
                original.enabled=false;
                root.SetActive(true);
                previous=nodes[Players].position;
            }
            var velocity=Vector3.ClampMagnitude((nodes[Players].position-previous)/Mathf.Max(.001f,dt),8);
            phase+=velocity.magnitude*dt*3;
            teammate.Pose(new MechanicPose(nodes[Players],nodes[HostEye],nodes[Arms],nodes[Arms+1],
                Grip(flags[Players])==HoldMode.Empty,velocity,phase));
        }

        internal void Suspend()
        {
            if(!Active) return;
            Active=false;
            if(root) root.SetActive(false);
            if(original) original.enabled=wasEnabled;
            foreach(var r in suppressed) if(r) r.forceRenderingOff=false;
            foreach(var c in disabled) if(c) c.enabled=true;
            disabled.Clear();
        }

        public void Dispose()
        {
            Suspend();
            if(root) Object.Destroy(root);
            foreach(var m in paints) if(m) Object.Destroy(m);
        }
    }
}
