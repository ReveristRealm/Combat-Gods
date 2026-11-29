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

        private void Update()
        {
            transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
