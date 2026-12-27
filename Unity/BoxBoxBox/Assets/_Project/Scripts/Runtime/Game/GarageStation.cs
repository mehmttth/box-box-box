using UnityEngine;
using UnityEngine.UI;

namespace BoxBoxBox
{
    // A world-space display doubles as a small trigger. It has no solid body.
    internal sealed class GarageStation : MonoBehaviour, IInteractable
    {
        internal enum Role { Sign, Monitor, Recycle, LowerRow, UpperRow, Breaker }
        internal Role Kind;
        internal GarageBoard Board;
        internal Text Label;
        public Highlight Highlight => null;
        public Transform PromptAnchor => transform;
        public Prompt GetInteractPrompt(PlayerHands hands)
        {
            if (!isActiveAndEnabled || !Board || Board.Plan == null) return Prompt.None;
            switch (Kind)
            {
                case Role.Breaker:
                    return hands.HandsFree && Board.Tripped ? new Prompt("E","SİGORTAYI AÇ") : Prompt.None;
                case Role.Monitor:
                    return hands.HandsFree && Board.Plan.NeedsInspection ? new Prompt("E", "TEŞHİS ET") : Prompt.None;
                case Role.LowerRow:
                case Role.UpperRow:
                    return hands.HandsFree && Board.Cold(Kind) ? new Prompt("E", "SIRAYI ISIT") : Prompt.None;
                case Role.Recycle:
                    if (hands.HeldWing && hands.HeldWing.Damaged && !hands.HeldWing.Moving)
                        return new Prompt("E","HASARLI KANADI AYIR");
                    if (hands.stack.Top && hands.stack.Top.IsWorn) return new Prompt("E","ESKİ LASTİĞİ AYIR");
                    return Prompt.None;
                default:
                    return Prompt.None;
            }
        }

        public void Interact(PlayerHands hands)
        {
            if (!GetInteractPrompt(hands).enabled) return;
            Board.Operate(Kind,hands);
        }
    }
}
