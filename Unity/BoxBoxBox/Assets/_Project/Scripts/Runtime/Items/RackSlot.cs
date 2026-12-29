using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>A place in the tire rack. Holds one tire; empty slots accept a carried one.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class RackSlot : MonoBehaviour, IInteractable
    {
        public Tire Tire { get; private set; }
        internal bool SalvageOnly { get; set; }
        public Highlight Highlight => null;
        public Transform PromptAnchor => transform;

        void Awake()
        {
            var bc = GetComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(0.34f, 0.72f, 0.72f);
        }

        public void Put(Tire t, bool instant)
        {
            StopAllCoroutines(); // R or the next car can replace a sliding tire.
            Tire = t;
            t.SetRacked(this);
            if (instant)
            {
                t.transform.localPosition = Vector3.zero;
                t.transform.localRotation = Quaternion.identity;
            }
            else StartCoroutine(Slide(t));
            GetComponent<Collider>().enabled = false;
        }

        System.Collections.IEnumerator Slide(Tire t)
        {
            Vector3 p0 = t.transform.localPosition; Quaternion r0 = t.transform.localRotation;
            for (float k = 0; k < 1f; k += Time.deltaTime / 0.18f)
            {
                if (t.Rack != this) yield break;
                float e = 1f - (1f - k) * (1f - k);
                t.transform.localPosition = Vector3.Lerp(p0, Vector3.zero, e);
                t.transform.localRotation = Quaternion.Slerp(r0, Quaternion.identity, e);
                yield return null;
            }
            if (t.Rack == this) { t.transform.localPosition = Vector3.zero; t.transform.localRotation = Quaternion.identity; }
            Sfx.Play(SfxId.RubberThud, transform.position, 0.4f, 1.2f);
        }

        public void Clear(Tire t)
        {
            if (Tire == t) { Tire = null; GetComponent<Collider>().enabled = !SalvageOnly; }
        }

        public Prompt GetInteractPrompt(PlayerHands hands)
        {
            if (SalvageOnly || Tire != null || hands.TireCount == 0) return Prompt.None;
            return new Prompt("E", "RAFA KOY");
        }

        public void Interact(PlayerHands hands)
        {
            if (SalvageOnly || Tire != null) return;
            var t = hands.TakeTopTireForPlacement();
            if (t) Put(t, false);
        }
    }
}
