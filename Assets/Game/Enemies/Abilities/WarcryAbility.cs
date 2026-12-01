using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Corrupted Knight: Vanguard's Command. It strikes its armor and bellows, giving nearby weaker enemies
    /// Super Armor for a few seconds: hits still hurt them but no longer interrupt their attacks.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public class WarcryAbility : MonoBehaviour
    {
        public float radius = 8f;
        public float armorDuration = 6f;
        public float cooldown = 14f;
        [Tooltip("Seconds into a fight before the first cry.")]
        public float firstDelay = 0.5f;
        [Tooltip("When in the animation the weapon strikes the armor.")]
        public float strikeTime = 0.5f;
        public float castTime = 1.4f;

        public bool IsCasting { get; private set; }
        /// <summary>Allies empowered by the latest cry.</summary>
        public readonly List<EnemyBrain> Empowered = new List<EnemyBrain>();

        EnemyBrain brain;
        Health health;
        float timer;
        static readonly int WarcryHash = Animator.StringToHash("Warcry");

        void Awake() { brain = GetComponent<EnemyBrain>(); health = GetComponent<Health>(); }
        void OnEnable() { health.Died += Cancel; timer = firstDelay; }
        void OnDisable() { health.Died -= Cancel; Cancel(); }

        void Update()
        {
            if (IsCasting || health.IsDead || brain.State != EnemyState.Chase) return;
            timer -= Time.deltaTime;
            if (timer <= 0) StartCoroutine(Cry());
        }

        IEnumerator Cry()
        {
            IsCasting = true;
            brain.BeginAbility();
            if (brain.animator) brain.animator.SetTrigger(WarcryHash);
            yield return new WaitForSeconds(strikeTime);

            AbilityVfx.Sparks(transform.position + transform.forward * 0.3f + Vector3.up * 0.9f, new Color(1f, 0.8f, 0.35f), 34);
            AbilityVfx.WarcryBlast(transform.position, radius);

            Empowered.Clear();
            foreach (var ally in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
            {
                if (ally == brain || ally.State == EnemyState.Dead) continue;
                var other = ally.GetComponent<Health>();
                if (other.maxHealth >= health.maxHealth) continue; // only weaker enemies
                if (AbilityTargets.FlatDistance(transform.position, ally.transform.position) > radius) continue;
                ally.AddSuperArmor(armorDuration);
                SuperArmorGlow.Show(ally, armorDuration);
                Empowered.Add(ally);
            }

            yield return new WaitForSeconds(Mathf.Max(0, castTime - strikeTime));
            timer = cooldown;
            IsCasting = false;
            brain.EndAbility();
        }

        void Cancel() { StopAllCoroutines(); IsCasting = false; }
    }

    /// <summary>The mark on an empowered enemy: rising shards and a glowing ring, removed when the armor ends.</summary>
    public class SuperArmorGlow : MonoBehaviour
    {
        EnemyBrain brain;
        Health health;
        AuraVisual visual;

        public static void Show(EnemyBrain ally, float seconds)
        {
            if (!ally.TryGetComponent<SuperArmorGlow>(out var glow)) glow = ally.gameObject.AddComponent<SuperArmorGlow>();
            else return; // already glowing; it follows the brain's timer
            glow.brain = ally; glow.health = ally.GetComponent<Health>();
            glow.visual = AuraVisual.Create(ally.transform, 1.15f, 0.55f);
            FloatingText.Show("Super Armor!", ally.transform.position + Vector3.up * 1.8f, new Color(1f, 0.55f, 1f));
        }

        void Update() { if (!brain.HasSuperArmor || health.IsDead) Destroy(this); }
        void OnDestroy() { if (visual) Destroy(visual.gameObject); }
    }
}
