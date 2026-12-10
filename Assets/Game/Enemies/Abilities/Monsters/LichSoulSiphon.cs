using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Lich: Soul Siphon. Channels glowing tethers to wounded allies and heals them over time, until the Lich is hit.
    /// </summary>
    public class LichSoulSiphon : EnemyAbilityBase
    {
        public float allyRange = 16f;
        public float channelSeconds = 6f;
        public float healPerSecond = 9f;
        public int maxAllies = 3;
        [Range(0.3f, 1f)] public float healBelow = 0.8f;

        Transform staff;
        readonly List<GameObject> beams = new List<GameObject>();
        bool interrupted;
        float nextScan; bool cached;

        protected override void Awake() { base.Awake(); staff = FindBone("staff"); needsSight = false; }

        List<EnemyBrain> WoundedAllies()
        {
            var list = new List<EnemyBrain>();
            foreach (var other in FindObjectsByType<EnemyBrain>())
            {
                if (other == brain || other.State == EnemyState.Dead) continue;
                var h = other.GetComponent<Health>();
                if (!h || h.IsDead || h.Normalized >= healBelow) continue;
                if (Vector3.Distance(other.transform.position, transform.position) > allyRange) continue;
                list.Add(other);
            }
            return list;
        }

        public override bool CanStart()
        {
            if (Time.time < NextReady || !brain.Target) return false;
            if (Time.time < nextScan) return cached;
            nextScan = Time.time + 0.5f;
            return cached = WoundedAllies().Count > 0;
        }

        public override IEnumerator Run()
        {
            interrupted = false;
            health.Damaged += OnHurt;
            animator.SetBool("Siphon", true);
            yield return new WaitForSeconds(0.45f);

            var targets = new List<EnemyBrain>();
            for (float t = 0; t < channelSeconds && !interrupted && !health.IsDead; t += Time.deltaTime)
            {
                if (Time.frameCount % 15 == 0 || targets.Count == 0)
                {
                    targets = WoundedAllies();
                    if (targets.Count == 0 && t > 0.8f) break;
                    SyncBeams(targets);
                }
                foreach (var ally in targets)
                    if (ally && ally.TryGetComponent<Health>(out var h)) h.Heal(healPerSecond * Time.deltaTime);
                Face(TargetPos, 4f);
                yield return null;
            }
            Cleanup();
            if (interrupted) { animator.SetTrigger("Hit"); yield return new WaitForSeconds(0.55f); }
        }

        void SyncBeams(List<EnemyBrain> targets)
        {
            ClearBeams();
            for (int i = 0; i < targets.Count && i < maxAllies; i++)
            {
                var go = Fx.Spawn("SoulTether", transform.position, Quaternion.identity, 0f);
                if (!go) continue;
                var beam = go.GetComponent<TetherBeam>(); if (!beam) beam = go.AddComponent<TetherBeam>();
                beam.from = staff ? staff : transform; beam.fromOffset = staff ? Vector3.up * 0.2f : Vector3.up;
                beam.to = targets[i].transform; beam.toOffset = Vector3.up * 1.1f;
                beams.Add(go);
            }
        }

        void ClearBeams() { foreach (var b in beams) if (b) Destroy(b); beams.Clear(); }
        void OnHurt(float amount, Vector3 from) { interrupted = true; }

        void Cleanup()
        {
            health.Damaged -= OnHurt;
            ClearBeams();
            if (animator) animator.SetBool("Siphon", false);
        }

        public override void Cancel() { health.Damaged -= OnHurt; ClearBeams(); if (animator) animator.SetBool("Siphon", false); }
    }
}
