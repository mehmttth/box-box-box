using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>One line of the context prompt: key cap + label.</summary>
    public struct Prompt
    {
        public string key;
        public string label;
        public bool enabled;   // false: shown greyed (tells the player why not)
        public Prompt(string key, string label, bool enabled = true) { this.key = key; this.label = label; this.enabled = enabled; }
        public static readonly Prompt None = default;
        public bool IsValid => !string.IsNullOrEmpty(label);
    }

    /// <summary>Anything the player can target with the crosshair and press E on.</summary>
    public interface IInteractable
    {
        /// <summary>The E prompt for the current hand state (label empty = not targetable).</summary>
        Prompt GetInteractPrompt(PlayerHands hands);
        void Interact(PlayerHands hands);
        Highlight Highlight { get; }
        Transform PromptAnchor { get; }
    }
}
