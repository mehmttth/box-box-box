using UnityEngine;

namespace BoxBoxBox
{
    public sealed class PressureStation : MonoBehaviour
    {
        readonly PressureTool[] tools = new PressureTool[2];
        readonly Rigidbody[] cones = new Rigidbody[3];
        Material spray;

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
            spray = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            var table = new GameObject("Pressure stand").transform;
            table.SetParent(transform);
            table.position = new Vector3(-5.9f,0,.78f);
            var stand = PitArt.Place("Stations", "PressureStand", table);
            var block = table.gameObject.AddComponent<BoxCollider>();
            block.center = new(0,.38f,0);
            block.size = new(1,.76f,.52f);
            for (int i=0;i<2;i++)
            {
                bool foam = i==0;
                var item = new GameObject(foam?"Foam":"Air").transform;
                item.SetParent(table,false);
                // FBX roots face +Z. Unity mirrors X during import, so the nozzle and
                // the two grip markers must match PressureTool's local hand space.
                var mount = stand.Find(foam ? "FoamMount" : "AirMount");
                var pos = mount.localPosition;
                pos.x = (foam ? -1f : 1f) * Mathf.Abs(pos.x);
                item.localPosition = pos;
                var art = PitArt.Place("Pressure", item.name, item);
                if (art.Find(item.name + "_Grip_R").localPosition.x < 0f)
                    art.localScale = new Vector3(-1, 1, 1);
                tools[i] = item.gameObject.AddComponent<PressureTool>();
                tools[i].Mount(foam, Stream(foam,false),Stream(foam,true));
            }
            for (int i=0;i<cones.Length;i++)
            {
                var cone = new GameObject("Training cone").transform;
                cone.SetParent(transform);
                PitArt.Place("Pressure", "TrainingCone", cone);
                var shape = cone.gameObject.AddComponent<BoxCollider>();
                shape.size = new(.27f,.41f,.27f);
                shape.center = new(0,.175f,0);
                cones[i] = cone.gameObject.AddComponent<Rigidbody>();
                cones[i].mass = 1.6f;
            }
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
            if (spray) Destroy(spray);
        }
    }
}
