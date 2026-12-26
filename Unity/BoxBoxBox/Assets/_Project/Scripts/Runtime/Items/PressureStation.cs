using UnityEngine;

namespace BoxBoxBox
{
    public sealed class PressureStation : MonoBehaviour
    {
        readonly PressureTool[] tools = new PressureTool[2];
        readonly Rigidbody[] cones = new Rigidbody[3];
        Material red, steel, dark, orange, white, blue, spray;

        internal static void ResetProps()
        {
            var session = PitStopSession.I;
            if (!session.TryGetComponent<PressureStation>(out var station))
                station = session.gameObject.AddComponent<PressureStation>();
            foreach (var tool in station.tools) tool.ReturnToStand();
            for (int i = 0; i < station.cones.Length; i++) station.Restore(i);
        }

        void Restore(int i)
        {
            var body = cones[i];
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.position = new Vector3(-7.55f - i * .57f, .04f, .95f);
            body.rotation = Quaternion.identity;
        }

        void Update()
        {
            for (int i = 0; i < cones.Length; i++)
            {
                var p = cones[i].position;
                if (p.y < -1 || Mathf.Abs(p.x) > 12 || p.z > 5 || p.z < -7) Restore(i);
            }
        }

        void Awake()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Material Paint(Color color) => new Material(shader) { color = color };
            red = Paint(new Color(.9f,.08f,.04f));
            dark = Paint(new Color(.09f,.13f,.19f));
            steel = Paint(new Color(.5f,.59f,.65f));
            orange = Paint(new Color(1,.35f,.01f));
            white = Paint(Color.white);
            blue = Paint(new Color(.04f,.39f,.93f));
            spray = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            var table = new GameObject("Pressure stand").transform;
            table.SetParent(transform);
            table.position = new Vector3(-5.9f,0,.78f);
            Part(table,dark,new(0,.38f,0),new(.98f,.76f,.5f));
            Part(table,orange,new(0,.75f,0),new(1,.04f,.52f));
            var block = table.gameObject.AddComponent<BoxCollider>();
            block.center = new(0,.38f,0);
            block.size = new(1,.76f,.52f);
            for (int i=0;i<2;i++)
            {
                bool foam = i==0;
                var item = new GameObject(foam?"Foam":"Air").transform;
                item.SetParent(table,false);
                item.localPosition = foam ? new(-.24f,1.18f,0) : new(.24f,.94f,0);
                if (foam)
                {
                    Part(item,red,new(.116f,-.23f,0),new(.19f,.18f,.19f),true);
                    Part(item,white,new(.116f,-.21f,0),new(.193f,.045f,.193f),true);
                    Part(item,dark,new(.116f,-.048f,0),new(.104f,.04f,.104f),true);
                    Part(item,orange,new(.116f,.016f,-.04f),new(.05f,.035f,.16f));
                    Part(item,dark,new(0,0,.02f),new(.235f,.035f,.04f));
                }
                else
                {
                    Part(item,blue,new(0,0,.01f),new(.104f,.10f,.21f),true,90);
                    Part(item,dark,new(0,0,-.09f),new(.11f,.016f,.11f),true,90);
                    Part(item,steel,new(0,0,-.11f),new(.068f,.009f,.068f),true,90);
                    Part(item,orange,new(0,0,.088f),new(.109f,.011f,.109f),true,90);
                    Part(item,dark,new(0,-.095f,-.048f),new(.064f,.145f,.065f));
                    Part(item,orange,new(0,-.053f,.005f),new(.036f,.06f,.03f));
                }
                float x = foam ? -.084f : 0;
                Part(item,foam?dark:steel,new(x,0,.128f),new(.054f,.11f,.054f),true,90);
                Part(item,foam?red:orange,new(x,0,.218f),new(.075f,.028f,.075f),true,90);
                tools[i] = item.gameObject.AddComponent<PressureTool>();
                tools[i].Mount(foam, Stream(foam,false),Stream(foam,true));
            }
            for (int i=0;i<cones.Length;i++)
            {
                var cone = new GameObject("Training cone").transform;
                cone.SetParent(transform);
                Part(cone,dark,Vector3.zero,new(.31f,.06f,.31f));
                for (int j=0;j<7;j++)
                {
                    float w = .237f-j*.029f;
                    Part(cone,j==3||j==4?white:orange,new(0,.05f+j*.05f,0),new(w,.026f,w),true);
                }
                var shape = cone.gameObject.AddComponent<BoxCollider>();
                shape.size = new(.27f,.41f,.27f);
                shape.center = new(0,.175f,0);
                cones[i] = cone.gameObject.AddComponent<Rigidbody>();
                cones[i].mass = 1.6f;
            }
        }

        static void Part(Transform parent,Material mat,Vector3 p,Vector3 size,bool round=false,float angle=0)
        {
            var obj = GameObject.CreatePrimitive(round?PrimitiveType.Cylinder:PrimitiveType.Cube);
            obj.GetComponent<Collider>().enabled = false;
            Destroy(obj.GetComponent<Collider>());
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition=p;
            obj.transform.localScale=size;
            obj.transform.localRotation=Quaternion.Euler(angle,0,0);
            obj.GetComponent<Renderer>().sharedMaterial=mat;
        }

        ParticleSystem Stream(bool foam,bool splash)
        {
            var obj=new GameObject("Spray");
            obj.transform.SetParent(transform);
            var ps=obj.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.playOnAwake=false;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startSpeed=splash?1.4f:12f;
            main.startLifetime=.26f;
            main.startSize=foam?.066f:.025f;
            main.startColor=foam?Color.white:Color.cyan;
            var emission=ps.emission;
            emission.enabled=false;
            var shape=ps.shape;
            shape.shapeType=ParticleSystemShapeType.Cone;
            shape.radius=.012f;
            shape.angle=splash?60:2;
            obj.GetComponent<ParticleSystemRenderer>().sharedMaterial=spray;
            ps.Play();
            return ps;
        }

        void OnDestroy()
        {
            foreach (var mat in new[]{red,steel,dark,orange,white,blue,spray}) if(mat) Destroy(mat);
        }
    }
}