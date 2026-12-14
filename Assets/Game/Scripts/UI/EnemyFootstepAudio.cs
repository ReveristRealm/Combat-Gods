using UnityEngine;

namespace CombatGods
{
    public class EnemyFootstepAudio : MonoBehaviour
    {
        public AudioSource audioSource;
        public Transform enemy;
        public Health health;
        [SerializeField] private AudioClip footstepClip;
        [SerializeField] private float startOffset;
        [SerializeField] private float stepInterval;

        Vector3 lastPosition;
        float nextStep;
        float lastMoved;

        void OnEnable()
        {
            if (audioSource && footstepClip)
                audioSource.clip = footstepClip;
            if (enemy)
                lastPosition = enemy.position;
            nextStep = 0f;
            lastMoved = float.NegativeInfinity;
        }

        void OnDisable()
        {
            if (audioSource) audioSource.Stop();
        }

        void LateUpdate()
        {
            if (!audioSource || !audioSource.clip || !enemy || !health)
                return;

            Vector3 movement = enemy.position - lastPosition;
            movement.y = 0;
            lastPosition = enemy.position;

            if (Time.timeScale <= 0f || PauseMenuManager.IsPaused || health.IsDead)
            {
                audioSource.Stop();
                nextStep = 0f;
                lastMoved = float.NegativeInfinity;
                return;
            }

            float minDistance = 0.1f * Time.deltaTime;
            if (movement.sqrMagnitude > minDistance * minDistance)
                lastMoved = Time.time;

            if (Time.time - lastMoved > 0.12f)
            {
                if (audioSource.isPlaying) audioSource.Stop();
                nextStep = 0f;
                return;
            }

            if (stepInterval > 0f)
            {
                if (Time.time >= nextStep)
                {
                    audioSource.PlayOneShot(audioSource.clip);
                    nextStep = Time.time + stepInterval;
                }
            }
            else if (!audioSource.isPlaying)
            {
                audioSource.time = Mathf.Min(startOffset, audioSource.clip.length);
                audioSource.Play();
            }
        }
    }
}
