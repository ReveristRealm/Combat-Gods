using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// The girl the story is about. She is held at the back of the Winter Gate arena inside a cage of ice
    /// spikes while the fight goes on, and is freed when the Usurper Dragon falls (FrostveilArena reaches
    /// Won): the ice breaks, she gets up and turns to face the player. Added by FrostveilArena, so it
    /// only exists where the arena does. The model is Resources/CaptiveGirl (a copy of the Tiny Hero
    /// Duo female character with her weapons hidden).
    /// </summary>
    public sealed class WinterGateCaptive : MonoBehaviour
    {
        // Off to one side of the Winter Bell, clear of the wave spawn ring.
        private static readonly Vector3 Offset = new Vector3(9f, 0f, 7f);
        private const float CageRadius = 1.4f;
        private const int Spikes = 9;

        private Material iceMaterial;
        private GameObject girl, cage;
        private Animator animator;
        private Light glow;
        private bool freed;
        private float freedAt;
        private bool standing;

        public void Setup(Material ice) => iceMaterial = ice;

        private void Start()
        {
            var prefab = Resources.Load<GameObject>("CaptiveGirl");
            if (!prefab)
                return;

            Vector3 at = NewAreaSetup.GroundAt(transform.position + Offset, transform.position.y);
            girl = Instantiate(prefab, at, Quaternion.LookRotation(new Vector3(-Offset.x, 0f, -Offset.z)), transform);
            girl.name = "Captive Girl";
            animator = girl.GetComponent<Animator>();
            Play("Die01_Stay_SwordAndShield"); // lies collapsed until freed

            var lightObject = new GameObject("Captive Glow");
            lightObject.transform.SetParent(girl.transform, false);
            lightObject.transform.localPosition = Vector3.up * 2f;
            glow = lightObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = 9f;
            glow.intensity = 2.5f;
            glow.color = new Color(0.55f, 0.8f, 1f);
            glow.shadows = LightShadows.None;

            BuildCage(at);
        }

        // Tall ice spikes in a ring, leaning in a little.
        private void BuildCage(Vector3 at)
        {
            cage = new GameObject("Captive Ice Cage");
            cage.transform.SetParent(girl.transform, true);
            for (int i = 0; i < Spikes; i++)
            {
                float angle = i * Mathf.PI * 2f / Spikes;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * CageRadius;
                GameObject spike = GameObject.CreatePrimitive(PrimitiveType.Cube);
                spike.name = "Ice Spike " + (i + 1);
                spike.transform.SetParent(cage.transform, true);
                spike.transform.position = at + offset + Vector3.up * 1.4f;
                spike.transform.localScale = new Vector3(0.35f, 2.8f, 0.35f);
                spike.transform.rotation = Quaternion.LookRotation(-offset, Vector3.up) * Quaternion.Euler(8f, 0f, 0f);
                if (iceMaterial)
                    spike.GetComponent<Renderer>().sharedMaterial = iceMaterial;
            }
        }

        private void Update()
        {
            if (!girl)
                return;

            if (!freed && FrostveilArena.Current == FrostveilArena.Phase.Won)
                Free();

            if (!freed)
                return;

            if (!standing && Time.time - freedAt > 2.2f)
            {
                standing = true;
                animator.CrossFade("Idle_Normal_SwordAndShield", 0.3f);
            }

            var player = FindAnyObjectByType<ExplorerPlayer>();
            if (player)
            {
                Vector3 to = player.transform.position - girl.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                    girl.transform.rotation = Quaternion.Slerp(girl.transform.rotation, Quaternion.LookRotation(to), 3f * Time.unscaledDeltaTime);
            }
        }

        private void Free()
        {
            freed = true;
            freedAt = Time.time;
            if (cage) Destroy(cage);
            Play("GetUp_SwordAndShield");
            if (glow)
            {
                glow.color = new Color(1f, 0.85f, 0.55f);
                glow.intensity = 3.5f;
            }
            InteractPrompt.ShowMessage("<b>The ice shatters.</b>\nThe girl is free.", 4f);
        }

        private void Play(string state)
        {
            if (!animator)
                return;
            int hash = Animator.StringToHash(state);
            if (animator.HasState(0, hash))
                animator.CrossFade(hash, 0.1f, 0);
        }
    }
}
