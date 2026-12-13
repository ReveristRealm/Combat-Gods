using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Spins the watermill wheel around its own axle (local Z). Visual only: the collision
    /// that blocks the player is a separate object that does not move.
    /// </summary>
    public sealed class WaterwheelSpin : MonoBehaviour
    {
        [SerializeField] private float degreesPerSecond = 24f;

        /// <summary>0 stops the wheel, 1 is full speed. MillLever eases this.</summary>
        public float SpeedScale { get; set; } = 1f;

        private void Update()
        {
            transform.Rotate(0f, 0f, degreesPerSecond * SpeedScale * Time.deltaTime, Space.Self);
        }
    }
}
