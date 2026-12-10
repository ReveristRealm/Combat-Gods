using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Put this on the GameObject that has the Animator. Animation events call AE (or the named wrappers) with a key
    /// such as "launch" or "impact"; the bridge forwards the key to the enemy's running ability so hitboxes,
    /// projectile launches and VFX happen on the exact animation frame.
    /// </summary>
    public class EnemyAnimationEventBridge : MonoBehaviour
    {
        IAnimEventListener[] listeners;

        void Send(string key)
        {
            if (listeners == null) listeners = GetComponentsInParent<IAnimEventListener>(true);
            foreach (var l in listeners) if (!(l is Object o) || o) l.OnAnimEvent(key);
        }

        /// <summary>Generic frame marker. Set the string parameter to the key.</summary>
        public void AE(string key) => Send(key);
        /// <summary>Open the damage window / apply the hit.</summary>
        public void Hit(string key) => Send(key);
        /// <summary>Create a projectile, minion or object.</summary>
        public void Spawn(string key) => Send(key);
        /// <summary>Launch something already held (boulder, bolt).</summary>
        public void Launch(string key) => Send(key);
        /// <summary>Play an effect on this frame.</summary>
        public void Vfx(string key) => Send(key);
    }
}
