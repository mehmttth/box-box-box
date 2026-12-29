using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>The fixed mounting point stays on the chassis when the wing is removed.</summary>
    public sealed class WingSocket : MonoBehaviour, IInteractable
    {
        public Axle End { get; private set; }
        public PitWing Wing { get; private set; }
        public PitWing Spare { get; private set; }
        public bool Ready => Wing && !Wing.Moving && !Wing.Damaged;
        public Highlight Highlight => Wing && !Wing.Moving ? Wing.Highlight : null;
        public Transform PromptAnchor => transform;

        PitCar _car;
        PitWing _original, _reserve, _damaged;
        internal PitWing Part(int slot) => slot==0 ? _original : slot==1 ? _reserve : _damaged;
        MeshCollider _solid;
        BoxCollider _empty;
        Transform _rack;
        Vector3 _shelf;

        // The old Body renderer is the template for the complete cars on the
        // circuit. Replace only the visible service geometry and collision.
        public static void Install(PitCar car)
        {
            var body = car.chassis.Find("Body");
            if (!body) return;
            var kit = Resources.Load<GameObject>("WingKit");
            var rack = GameObject.Find("Garage/Kanat-Rafi");
            if (!kit || !rack)
            {
                Debug.LogError("[BBB] Kanat modeli veya rafı bulunamadı.");
                return;
            }

            var paint = body.GetComponent<MeshRenderer>().sharedMaterials;
            MeshRenderer MakePart(string name, Transform parent)
            {
                var src = kit.transform.Find(name);
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh;
                var renderer = t.gameObject.AddComponent<MeshRenderer>();
                var slots = src.GetComponent<MeshRenderer>().sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    foreach (var m in paint)
                        if (m && m.name == slots[i].name) { slots[i] = m; break; }
                }
                renderer.sharedMaterials = slots;
                return renderer;
            }

            MeshCollider Replace(Transform old, string name)
            {
                var part = MakePart(name, old);
                old.GetComponent<MeshRenderer>().enabled = false;
                var solid = old.GetComponent<MeshCollider>();
                solid.sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
                return solid;
            }

            var core = Replace(body, "Core");
            Replace(rack.transform, "WingRack");

            WingSocket Create(Axle end, string name)
            {
                var mount = new GameObject(name + "Socket").AddComponent<WingSocket>();
                mount.End = end;
                mount._car = car;
                mount._rack = rack.transform;
                mount.transform.SetParent(body, false);
                var model = MakePart(name, mount.transform);
                var mesh = model.GetComponent<MeshFilter>().sharedMesh;
                var bounds = mesh.bounds;
                mount.transform.localPosition = bounds.center;
                // Keep the same collider on the car across swaps. The jack's
                // collision exceptions refer to this collider, never a loose spare.
                var shape = new GameObject(name + "Shape").transform;
                shape.SetParent(mount.transform, false);
                shape.localPosition = -bounds.center;
                mount._solid = shape.gameObject.AddComponent<MeshCollider>();
                mount._solid.sharedMesh = mesh;
                mount._empty = mount.gameObject.AddComponent<BoxCollider>();
                mount._empty.size = bounds.size + new Vector3(.10f, .28f, .20f);
                mount._empty.isTrigger = true;
                mount._empty.enabled = false;
                // Use the existing forks of Kanat-Rafi: front at waist level,
                // rear at the top so its pylons have enough vertical room.
                mount._shelf = end == Axle.Front ? new Vector3(0, 1.097f, .085f) : new Vector3(0, 1.494f, .105f);
                mount._original = PitWing.Create(model, end);
                mount._reserve = PitWing.Create(MakePart(name, null), end);
                mount._damaged = PitWing.Create(MakePart(name, null), end, damaged: true);
                PitCar.SetLivery(mount._damaged.Model, true);
                mount.ResetParts();
                return mount;
            }

            car.FrontWing = Create(Axle.Front, "FrontWing");
            car.RearWing = Create(Axle.Rear, "RearWing");
            car.bodyColliders = new Collider[] { core, car.FrontWing._solid, car.RearWing._solid };
        }

        public void ResetParts()
        {
            if (_damaged)
            {
                _damaged.Place(transform, Vector3.zero, Quaternion.identity, false);
                _damaged.gameObject.SetActive(false);
            }
            Wing = _original;
            Spare = _reserve;
            Wing.gameObject.SetActive(true);
            Spare.gameObject.SetActive(true);
            PitCar.SetLivery(Wing.Model, false);
            PitCar.SetLivery(Spare.Model, false);
            _solid.sharedMesh = Wing.Shape;
            Wing.Place(transform, Vector3.zero, Quaternion.identity, false);
            Spare.Place(_rack, _shelf, Quaternion.identity, true);
            _empty.enabled = false;
            _solid.enabled = true;
        }

        internal void PrepareNextOrder()
        {
            // Reclaim the old bent assembly. If the rack part left on the
            // car, its hidden counterpart supplies the next spare in place.
            _damaged.Place(transform,Vector3.zero,Quaternion.identity,false);
            _damaged.gameObject.SetActive(false);
            Spare=Wing==_reserve?_original:_reserve;
            if (!Spare.gameObject.activeSelf)
            {
                Spare.Place(_rack,_shelf,Quaternion.identity,true);
                Spare.gameObject.SetActive(true);
            }
            else if (Spare.Loose && PitStopSession.OutsideGarage(Spare.transform.position))
                Spare.ReturnToBay();
        }

        internal void PrepareDamagedWing()
        {
            // If the first car took the rack part, its removed original is
            // now the available spare. It can even be in the player's hands.
            Spare = Wing == _reserve ? _original : _reserve;
            Wing.gameObject.SetActive(false);
            Wing = _damaged;
            Wing.gameObject.SetActive(true);
            _solid.sharedMesh = Wing.Shape;
        }

        void Update()
        {
            if (!Wing)
            {
                // With empty hands, aiming through a vacant nose must still
                // reach a low jack. Activate the fitting target only for wings.
                var game = PitStopSession.I;
                bool fitting = game && (game.hands.HeldWing || (game.Guest && game.Guest.HeldWing));
                if (_empty.enabled != fitting) _empty.enabled = fitting;
            }
            else if (!_solid.enabled && !Wing.Moving)
            {
                _solid.sharedMesh = Wing.Shape;
                _solid.enabled = true;
                var session = PitStopSession.I;
                if (session)
                    foreach (var jack in session.jacks) jack.RefreshWingCollision(_solid);
            }
        }

        public Prompt GetInteractPrompt(PlayerHands hands)
        {
            if (_car.Phase != CarPhase.Stopped) return Prompt.None;
            if (Wing)
            {
                if (hands.HeldWing) return new Prompt("E", "KANAT TAKILI", false);
                if (_car.Plan != null && !Wing.Damaged) return Prompt.None;
                if (Wing.Moving || !hands.HandsFree) return Prompt.None;
                if (Wing.Damaged) return new Prompt("E", "HASARLI KANADI SÖK");
                return new Prompt("E", End == Axle.Front ? "ÖN KANADI SÖK" : "ARKA KANADI SÖK");
            }
            if (!hands.HeldWing || hands.HeldWing.Moving) return Prompt.None;
            if (hands.HeldWing.End != End)
                return new Prompt("E", End == Axle.Front ? "ÖN KANAT GEREKLİ" : "ARKA KANAT GEREKLİ", false);
            if (hands.HeldWing.Damaged) return new Prompt("E", "HASARLI KANAT TAKILAMAZ", false);
            // Leave room for the player's capsule when the solid mesh returns.
            var p = transform.InverseTransformPoint(hands.transform.position);
            var size = hands.HeldWing.Shape.bounds.extents;
            if (Mathf.Abs(p.x) < size.x + .33f && Mathf.Abs(p.z) < size.z + .35f)
                return new Prompt("E", "BİR ADIM GERİ ÇEKİL", false);
            return new Prompt("E", End == Axle.Front ? "ÖN KANADI TAK" : "ARKA KANADI TAK");
        }

        public void Interact(PlayerHands hands)
        {
            if (!GetInteractPrompt(hands).enabled) return;
            if (Wing)
            {
                _solid.enabled = false;
                hands.TakeWing(Wing);
                Wing = null;
            }
            else
            {
                _empty.enabled = false;
                Wing = hands.ReleaseWing();
                if (_car.WingStop) PitCar.SetLivery(Wing.Model, true);
                Wing.Seat(transform);
            }
        }
    }
}
