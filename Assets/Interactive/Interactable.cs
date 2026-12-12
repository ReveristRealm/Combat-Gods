using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Something in the world the player can use with E: a lever, a guide stone, a supply box.
    /// InteractPrompt shows "Press E to ..." for the nearest one in reach and calls Interact.
    /// Subclasses only say what the prompt reads and what happens.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();

        [Tooltip("How close the player has to stand, in metres, measured flat on the ground.")]
        [SerializeField, Min(0.5f)] protected float range = 2.4f;

        public float Range => range;

        /// <summary>The words after "Press E to", e.g. "pull the lever".</summary>
        public abstract string Prompt { get; }

        /// <summary>False hides the prompt, e.g. a supply box that is already open.</summary>
        public virtual bool CanInteract => isActiveAndEnabled;

        /// <summary>Where reach is measured from.</summary>
        public virtual Vector3 FocusPoint => transform.position;

        public abstract void Interact(ExplorerPlayer player);

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);

        protected virtual void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(FocusPoint, range);
        }
    }
}
