#if UNITY_EDITOR_WIN
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BoxBoxBox
{
    // Optional batch entry. Uses the real PitGarage, PlayerMotor and inactive guest clone.
    // No Steam, voice, network, saves or edits to the shipped scene.
    public sealed class BarrierChecks : MonoBehaviour
    {
        public static void Run()
        {
            if (!Application.isBatchMode) throw new System.InvalidOperationException("Batch only");
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/PitGarage.unity");
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!Application.isBatchMode ||
                !System.Environment.GetCommandLineArgs().Contains("BoxBoxBox.BarrierChecks.Run")) return;
            PitStopSession.NoSave = true;
            Time.captureFramerate = 45;
            var fence = GameObject.Find("/Surroundings/TireCatch");
            if (!fence || !fence.GetComponent<BoxCollider>())
            {
                Debug.LogError("[BARRIER] FAIL missing backstop");
                EditorApplication.Exit(3);
                return;
            }
            fence.AddComponent<BarrierChecks>();
        }

        PitStopSession session;
        CoopRig coop;
        BoxCollider backstop;
        GameInput.SimInput input;
        Rigidbody thrown;
        bool contacted;
        int errors;
        float deadline;

        void Check(bool ok, string label)
        {
            if (!ok) ++errors;
            Debug.Log("[BARRIER] " + (ok ? "PASS " : "FAIL ") + label);
        }

        void Update()
        {
            if (deadline > 0 && Time.realtimeSinceStartup > deadline)
            {
                Debug.LogError("[BARRIER] FAIL timeout");
                EditorApplication.Exit(5);
            }
        }

        void OnCollisionEnter(Collision hit)
        {
            if (thrown && hit.rigidbody == thrown) contacted = true;
        }

        IEnumerator Walk(PlayerHands player, float x, float startZ, float yaw, float direction,
            float minZ, float maxZ, string label, int frames = 38, bool resetPair = false)
        {
            bool guest = player == session.Guest;
            var body = player.GetComponent<CharacterController>();
            if (resetPair) Physics.IgnoreCollision(body,backstop,false);
            player.motor.Teleport(new Vector3(x,.04f,startZ),yaw);
            player.cam.SetYawPitch(yaw,0);
            Check(Physics.GetIgnoreCollision(body,backstop),label+" teleport pair");
            if (resetPair)
            {
                // Exercise a CC-only disable/enable even if this Unity version retains pairs.
                Physics.IgnoreCollision(body,backstop,false);
                body.enabled = false;
                body.enabled = true;
            }
            for (int i=0; i<frames; ++i)
            {
                Vector2 move=Vector2.up*direction;
                if (guest) coop.Feed(move,Vector2.zero,0,0);
                else input.move=move;
                yield return null;
            }
            if (guest) coop.Feed(Vector2.zero,Vector2.zero,0,0);
            else input.move=Vector2.zero;
            var p=player.transform.position;
            Check(Physics.GetIgnoreCollision(body,backstop) && p.z>=minZ && p.z<=maxZ &&
                Mathf.Abs(p.x-x)<.25f && Mathf.Abs(p.y)<.14f && player.motor.Grounded,
                $"{label} feet={p:F3}");
        }

        IEnumerator Start()
        {
            deadline=Time.realtimeSinceStartup+75;
            backstop=GetComponent<BoxCollider>();
            session=PitStopSession.I;
            GameInput.Sim=input=new GameInput.SimInput();
            yield return null;
            coop=session.GetComponent<CoopRig>();
            var host=session.hands;
            Check(backstop.enabled && !backstop.isTrigger && !GetComponent<Renderer>() &&
                Physics.GetIgnoreCollision(host.GetComponent<CharacterController>(),backstop),"host on enable");
            session.StartPractice(new ServicePlan { Fuel=40 },1);
            yield return new WaitForSeconds(.35f);
            foreach (int x in new[]{0,-14,14})
            {
                yield return Walk(host,x,4.15f,0,1,6.1f,7.9f,"host out "+x,38,x==0);
                yield return Walk(host,x,6.75f,0,-1,3.1f,4.8f,"host back "+x);
            }
            yield return Walk(host,3,4.1f,0,1,4.5f,5.05f,"solid concrete");
            yield return Walk(host,14,8.55f,0,1,9.4f,10.15f,"outer pit wall");
            host.motor.Teleport(new Vector3(82.5f,.04f,3),90);
            host.cam.SetYawPitch(90,0);
            input.move=Vector2.up;
            for(int i=0;i<36;i++) yield return null;
            input.move=Vector2.zero;
            Check(host.transform.position.x>83 && host.transform.position.x<84 &&
                host.motor.Grounded,"east safety stop");
            host.motor.Teleport(new Vector3(-6,.04f,3),0);
            var target=new RenderTexture(64,36,0);
            for (int pass=0;pass<2;pass++)
            {
                coop.Connect(target);
                var guest=session.Guest;
                guest.cam.cam.enabled=false;
                yield return null;
                Check(guest!=host && guest.motor.Controls.Remote &&
                    Physics.GetIgnoreCollision(guest.GetComponent<CharacterController>(),backstop),
                    "guest connected "+pass);
                foreach(int x in new[]{0,-14,14})
                {
                    yield return Walk(guest,x,4.15f,0,1,6.1f,7.9f,"guest out "+pass+" "+x);
                    yield return Walk(guest,x,6.75f,0,-1,3.1f,4.8f,"guest back "+pass+" "+x);
                }
                coop.Disconnect();
                Check(!session.Guest && Physics.GetIgnoreCollision(host.GetComponent<CharacterController>(),backstop),
                    "host still passes after disconnect "+pass);
            }
            Destroy(target);
            var tire=Instantiate(session.tirePrefab,new Vector3(0,1.3f,3.6f),Quaternion.identity);
            thrown=tire.body;
            tire.SetFree(Vector3.forward*8,Vector3.zero,true);
            Check(tire.colliders.Any(c=>c && c.enabled) &&
                tire.colliders.Where(c=>c && c.enabled).All(c=>!Physics.GetIgnoreCollision(c,backstop)),
                "tire collision enabled");
            float furthest=thrown.position.z;
            for (int i=0;i<27;i++) { yield return null; furthest=Mathf.Max(furthest,thrown.position.z); }
            Check(contacted && furthest>4.45f && furthest<5.4f,$"thrown tire hit backstop, maxZ={furthest:F3}");
            Destroy(tire.gameObject);
            yield return null;
            var jack=session.jacks[0];
            jack.ResetTo(new Vector3(0,.38f,3.2f),Quaternion.Euler(0,90,0));
            Physics.SyncTransforms();
            Check(jack.colliders.Any(c=>c && c.enabled) &&
                jack.colliders.Where(c=>c && c.enabled).All(c=>!Physics.GetIgnoreCollision(c,backstop)) &&
                jack.body.SweepTestAll(Vector3.forward,3f,QueryTriggerInteraction.Ignore).Any(h=>h.collider==backstop),
                "real jack sweep still detects backstop");
            Check(PitStopSession.OutsideGarage(new Vector3(0,0,5.56f)) &&
                PitStopSession.OutsideGarage(new Vector3(14,0,4)) &&
                !PitStopSession.OutsideGarage(new Vector3(0,0,5.4f)),"item recovery thresholds");
            Debug.Log($"[BARRIER] finished errors={errors}");
            EditorApplication.Exit(errors==0?0:3);
        }
    }
}
#endif
