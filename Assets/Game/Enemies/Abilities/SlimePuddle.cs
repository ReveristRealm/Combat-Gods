using UnityEngine;

namespace CombatGods
{
    /// <summary>The sticky pool a Slime leaves behind: standing in it slows the player and stops sprinting.</summary>
    public class SlimePuddle : MonoBehaviour
    {
        const float GrowTime = 0.35f, FadeTime = 1.2f;

        public float radius, duration, slow;

        GroundShape pool, rim;
        ParticleSystem bubbles;
        ExplorerPlayer player;
        float age;

        public static SlimePuddle Spawn(Vector3 position, float radius, float duration, float slow)
        {
            var go = new GameObject("Slime Puddle");
            go.transform.position = position;
            var puddle = go.AddComponent<SlimePuddle>();
            puddle.radius = radius; puddle.duration = duration; puddle.slow = slow;
            puddle.pool = GroundShape.Create("Puddle Pool", false, new Color(0.35f, 0f, 0.04f, 0.88f),
                new Color(0.55f, 0.01f, 0.05f, 0.85f), new Color(0.75f, 0.04f, 0.06f, 0.8f), new Color(0.8f, 0.05f, 0.05f, 0f));
            puddle.rim = GroundShape.Create("Puddle Rim", false, new Color(1f, 0.25f, 0.2f, 0f),
                new Color(1f, 0.3f, 0.22f, 0.55f), new Color(1f, 0.2f, 0.15f, 0.5f), new Color(1f, 0.15f, 0.1f, 0f));
            puddle.bubbles = AbilityVfx.Bubbles(go.transform, radius * 0.8f);
            puddle.Draw();
            return puddle;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= duration) { Destroy(gameObject); return; }
            if (age < GrowTime || duration - age < FadeTime) Draw();
            if (duration - age < FadeTime && bubbles.isEmitting) bubbles.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            if (!player) player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player) return;
            var feet = player.transform.position;
            if (AbilityTargets.FlatDistance(feet, transform.position) <= radius && Mathf.Abs(feet.y - transform.position.y) < 0.8f)
                PlayerSlow.Apply(player, slow, 0.15f);
        }

        void Draw()
        {
            float size = radius * Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(age / GrowTime));
            float alpha = Mathf.Clamp01((duration - age) / FadeTime);
            pool.Set(transform.position, 0f, size, alpha, 0.12f, 0.05f);
            rim.Set(transform.position, size * 0.72f, size * 0.98f, alpha, 0.12f, 0.065f);
        }

        void OnDestroy()
        {
            if (pool) Destroy(pool.gameObject);
            if (rim) Destroy(rim.gameObject);
        }
    }

    /// <summary>
    /// Temporarily slows or staggers the player and restores them afterwards. It only changes the
    /// ExplorerPlayer's public speeds while playing, so the player code itself is untouched.
    /// </summary>
    public class PlayerSlow : MonoBehaviour
    {
        ExplorerPlayer player;
        float walk, sprint, jump, slowUntil, staggerUntil, attackUntil, slow = 1f, attackSlow = 1f;
        bool active;

        public bool IsSlowed => active && Time.time <= slowUntil;
        public bool IsStaggered => active && Time.time <= staggerUntil;

        /// <summary>
        /// How fast the player should attack right now (1 = normal). The player has no attack of its own yet;
        /// combat code should multiply its attack speed by this.
        /// </summary>
        public static float AttackSpeed(ExplorerPlayer player) =>
            player.TryGetComponent<PlayerSlow>(out var s) && s.active && Time.time <= s.attackUntil ? s.attackSlow : 1f;

        public static void SlowAttacks(ExplorerPlayer player, float multiplier, float seconds)
        {
            var s = For(player);
            Say(player, "Attacks slowed!", new Color(0.7f, 1f, 0.35f));
            s.attackSlow = multiplier; s.attackUntil = Time.time + seconds;
        }

        public static void Apply(ExplorerPlayer player, float multiplier, float seconds)
        {
            var s = For(player);
            if (!s.IsSlowed) Say(player, "Slowed!", new Color(1f, 0.35f, 0.3f));
            s.slow = multiplier; s.slowUntil = Time.time + seconds;
            s.Set();
        }

        /// <summary>No moving or jumping for a moment.</summary>
        public static void Stagger(ExplorerPlayer player, float seconds)
        {
            var s = For(player);
            Say(player, "Staggered!", new Color(1f, 0.75f, 0.25f));
            s.staggerUntil = Mathf.Max(s.staggerUntil, Time.time + seconds);
            s.Set();
        }

        static void Say(ExplorerPlayer player, string text, Color color) =>
            FloatingText.Show(text, player.transform.position + Vector3.up * 2.1f, color);

        static PlayerSlow For(ExplorerPlayer player)
        {
            if (!player.TryGetComponent<PlayerSlow>(out var s)) s = player.gameObject.AddComponent<PlayerSlow>();
            s.player = player;
            if (!s.active)
            {
                s.walk = player.walkSpeed; s.sprint = player.sprintSpeed; s.jump = player.jumpHeight; s.active = true;
            }
            return s;
        }

        void Set()
        {
            if (Time.time <= staggerUntil) { player.walkSpeed = player.sprintSpeed = player.jumpHeight = 0; return; }
            player.jumpHeight = jump;
            player.walkSpeed = walk * slow;
            player.sprintSpeed = player.walkSpeed; // no sprinting out of the goo
        }

        void Update()
        {
            if (!active) return;
            if (Time.time > slowUntil && Time.time > staggerUntil && Time.time > attackUntil) { Restore(); return; }
            if (Time.time > slowUntil) slow = 1f;
            Set();
        }

        void OnDisable() { Restore(); }

        void Restore()
        {
            if (!active || !player) return;
            active = false; slow = 1f;
            player.walkSpeed = walk; player.sprintSpeed = sprint; player.jumpHeight = jump;
        }
    }
}
