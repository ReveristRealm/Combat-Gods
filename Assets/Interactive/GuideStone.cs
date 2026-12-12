using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// A stone with a short tip on it: controls, or where to go next. E shows the tip in the message
    /// panel. A soft glow marks stones that have not been read yet and fades once read.
    /// </summary>
    public sealed class GuideStone : Interactable
    {
        [TextArea(2, 5)]
        [SerializeField] private string tip = "Move with W A S D. Look with the mouse.";
        [SerializeField, Min(1f)] private float showSeconds = 9f;

        [Tooltip("Switched off after the first read: e.g. a firefly VFX or a small light.")]
        [SerializeField] private GameObject unreadGlow;

        private bool read;

        public string Tip => tip;

        public override string Prompt => "read the stone";

        public override void Interact(ExplorerPlayer player)
        {
            InteractPrompt.ShowMessage(tip, showSeconds, FocusPoint);
            if (!read)
            {
                read = true;
                if (unreadGlow)
                    unreadGlow.SetActive(false);
            }
        }
    }
}
