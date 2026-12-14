using UnityEngine;

namespace CombatGods
{
    public class DamageAudio : MonoBehaviour
    {
        public Health health;
        public AudioSource audioSource;
        [SerializeField] private AudioClip hurtClip;
        [Header("Additional Damage Sounds")]
        public AudioClip heavyHurtClip;
        public AudioClip deathClip;


        void OnEnable()
        {
            if (health != null)
                health.Damaged += PlayHurtSound;
        }

        void OnDisable()
        {
            if (health != null)
                health.Damaged -= PlayHurtSound;
        }

        void PlayHurtSound(float damage, Vector3 hitFrom)
{
    if (audioSource == null || health == null)
        return;

    if (health.IsDead && deathClip != null)
{
    GameObject soundObject = new GameObject("DeathSound");
    soundObject.transform.position = transform.position;

    AudioSource deathSource = soundObject.AddComponent<AudioSource>();

    deathSource.clip = deathClip;
    deathSource.outputAudioMixerGroup =
        audioSource.outputAudioMixerGroup;

    deathSource.volume = audioSource.volume;
    deathSource.spatialBlend = audioSource.spatialBlend;
    deathSource.rolloffMode = audioSource.rolloffMode;
    deathSource.minDistance = audioSource.minDistance;
    deathSource.maxDistance = audioSource.maxDistance;
    deathSource.dopplerLevel = 0f;

    deathSource.Play();

    Destroy(soundObject, deathClip.length);

    return;
}

    var clip = hurtClip ? hurtClip : audioSource.clip;
    if (clip)
        audioSource.PlayOneShot(clip);

if (heavyHurtClip != null)
{
    audioSource.PlayOneShot(heavyHurtClip, 0.6f);
}
}
    }
}