using UnityEngine;

namespace BoxBoxBox
{
    // Use the other mechanic's existing controller as the reticle target.
    // No extra colliders and no dependence on avatar meshes or bones.
    internal sealed class Teammate : MonoBehaviour, IInteractable
    {
        PlayerHands wearer;
        HelmetTire helmet;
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

        public Prompt GetInteractPrompt(PlayerHands helper)
        {
            if (!Partner(helper) || !helper.HandsFree) return Prompt.None;
            if (helmet.Occupied) return new Prompt("E","KASKTAKİ LASTİĞİ ÇIKAR");
            return Prompt.None;
        }

        public void Interact(PlayerHands helper)
        {
            if (!GetInteractPrompt(helper).enabled) return;
            if (helmet.Occupied)
            {
                helmet.Release();
                PitStopSession.I.Feedback("KASK KURTARILDI");
            }
        }
    }
}
