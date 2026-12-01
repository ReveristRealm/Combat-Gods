using UnityEngine;

namespace CombatGods
{
    public class EnemyFootstepAudio : MonoBehaviour
    {
        public AudioSource audioSource;
        public Transform enemy;
        public Health health;

        private Vector3 lastPosition;

        void Start()
        {
            lastPosition = enemy.position;
        }

        void Update()
        {
            Vector3 movement = enemy.position - lastPosition;
            movement.y = 0;

            lastPosition = enemy.position;

            bool moving = movement.sqrMagnitude > 0.000001f;

            if (PauseMenuManager.IsPaused || health.IsDead || !moving)
            {
                if (audioSource.isPlaying)
                    audioSource.Stop();

                return;
            }

            if (!audioSource.isPlaying)
                audioSource.Play();
        }
    }
}