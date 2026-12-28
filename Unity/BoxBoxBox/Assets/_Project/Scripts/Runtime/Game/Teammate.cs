using UnityEngine;

namespace BoxBoxBox
{
    // Use the other mechanic's existing controller as the reticle target.
    // No extra colliders and no dependence on avatar meshes or bones.
    internal sealed class Teammate : MonoBehaviour, IInteractable
    {
        PlayerHands wearer;
        HelmetTire helmet;
        float nextPush, foamUntil, nextSpray;
        internal bool Foamy => Time.time < foamUntil;
        internal PlayerHands Supporting { get; private set; }
        internal Teammate Assistant { get; private set; }
        internal void Clear()
        {
            foamUntil = nextPush = nextSpray = 0;
            Unlink();
            if (Assistant) Assistant.Unlink();
            wearer.motor.Recover();
        }

        void Unlink()
        {
            if (Supporting) Supporting.GetComponent<Teammate>().Assistant = null;
            Supporting = null;
        }

        void Update()
        {
            if (!Supporting) return;
            if (!Supporting.HeldWing || !wearer.HandsFree || wearer.motor.Fallen ||
                Vector3.Distance(wearer.transform.position,Supporting.transform.position) > 2.3f) Unlink();
        }

        internal void Spray(Vector3 direction, bool foam)
        {
            if (Time.time < nextSpray) return;
            nextSpray = Time.time + .65f;
            if (foam) foamUntil = Time.time + 1.2f;
            else wearer.motor.Nudge(direction,4.8f);
        }
        internal static void Bind(PlayerHands owner, HelmetTire tire)
        {
            var target = owner.gameObject.AddComponent<Teammate>();
            target.wearer = owner;
            target.helmet = tire;
        }
        public Highlight Highlight => null;
        public Transform PromptAnchor => wearer.motor.head;

        // Both controllers use Ignore Raycast. Test the partner alone, then
        // check the normal world mask for an intervening wall or car.
        internal static Teammate Aim(PlayerHands helper, Vector3 origin, Vector3 direction, float range)
        {
            var game = PitStopSession.I;
            if (!game || !game.Guest || game.Paused) return null;
            var other = helper == game.hands ? game.Guest : game.hands;
            if (!other.GetComponent<CharacterController>().Raycast(new Ray(origin,direction),out var hit,range))
                return null;
            if (Physics.Linecast(origin,hit.point,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return null;
            return other.GetComponent<Teammate>();
        }

        bool Partner(PlayerHands helper)
        {
            var game = PitStopSession.I;
            return game && game.Guest && !game.Paused && helper && helper != wearer
                && ((helper == game.hands && wearer == game.Guest) || (helper == game.Guest && wearer == game.hands))
                && (helper.cam.cam.transform.position - wearer.motor.head.position).sqrMagnitude < 2.5f*2.5f;
        }

        internal MechanicAction ActionFor(PlayerHands helper)
        {
            if (!Partner(helper) || !helper.HandsFree) return MechanicAction.None;
            if (helmet.Occupied) return MechanicAction.Helmet;
            if (wearer.motor.Fallen) return MechanicAction.Recover;
            if (wearer.Gun && wearer.Gun.Overheated) return MechanicAction.CoolGun;
            if (wearer.HeldPressure && wearer.HeldPressure.Tangled) return MechanicAction.Untangle;
            if (wearer.HeldWing && !wearer.HeldWing.Moving)
                return Assistant ? MechanicAction.StopSupport : MechanicAction.Support;
            if (wearer.GrabbedJack && !wearer.GrabbedJack.DockedAt && Time.time >= nextPush)
                return MechanicAction.PushJack;
            if (wearer.HandsFree && Time.time >= nextPush) return MechanicAction.Push;
            return MechanicAction.None;
        }

        public Prompt GetInteractPrompt(PlayerHands helper)
        {
            var action = ActionFor(helper);
            return action == MechanicAction.None ? Prompt.None : new Prompt("E", PitLayout.Label(action));
        }

        public void Interact(PlayerHands helper)
        {
            var action = ActionFor(helper);
            if (action == MechanicAction.None) return;
            if (action == MechanicAction.Helmet)
            {
                helmet.Release();
                PitStopSession.I.Feedback("KASK KURTARILDI");
            }
            else if (action == MechanicAction.Recover) wearer.motor.Recover();
            else if (action == MechanicAction.CoolGun) wearer.Gun.ResetHeat();
            else if (action == MechanicAction.Untangle) wearer.HeldPressure.Untangle();
            else if (action == MechanicAction.StopSupport) Assistant.Unlink();
            else if (action == MechanicAction.Support)
            {
                Assistant = helper.GetComponent<Teammate>();
                Assistant.Supporting = wearer;
            }
            else if (action == MechanicAction.Push || action == MechanicAction.PushJack)
            {
                nextPush = Time.time + 1.35f;
                wearer.motor.Nudge(wearer.transform.position-helper.transform.position,wearer.GrabbedJack ? 4f : 3f);
            }
        }
    }
}
