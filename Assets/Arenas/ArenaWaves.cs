using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Turns a sealed arena into a wave fight. When the player steps in and the arena's grille closes
    /// (ShrineArenaSeal.Entered), each wave's enemies appear at their spawn points after a short glow.
    /// When every enemy of a wave is dead the next wave starts. After the last wave the arena's boss
    /// is switched on; killing it completes the seal as before, which opens the gates.
    /// If the player dies (ShrineArenaSeal.Reopened) the wave enemies are removed and the boss is put back,
    /// so the arena starts again from wave 1 next time.
    ///
    /// Level layout only: it places Person 2's enemy prefabs, it does not change how they fight.
    /// </summary>
    public sealed class ArenaWaves : MonoBehaviour
    {
        [Serializable]
        public struct Spawn
        {
            public EnemyBrain prefab;
            public ArenaSpawnPoint point;
        }

        [Serializable]
        public struct Wave
        {
            public string label;
            public Spawn[] spawns;
        }

        [SerializeField] private ShrineArenaSeal seal;
        [Tooltip("The arena's boss (the seal's bossHealth). Kept switched off until the last wave is cleared.")]
        [SerializeField] private EnemyBrain boss;
        [SerializeField] private Wave[] waves = new Wave[0];

        [Tooltip("Seconds between the grille closing and the first glow.")]
        [SerializeField] private float firstWaveDelay = 1.5f;
        [Tooltip("Seconds a spawn point glows before its enemy appears.")]
        [SerializeField] private float telegraphSeconds = 1.2f;
        [Tooltip("Seconds of calm between one wave dying and the next glowing.")]
        [SerializeField] private float breatherSeconds = 2.5f;

        [Header("Gate")]
        [Tooltip("While the grille is shut, keep wave enemies and the boss inside and other enemies outside.")]
        [SerializeField] private bool keepSides = true;
        [Tooltip("How far outside the grille an outside enemy is put if it was caught inside.")]
        [SerializeField] private float outsideDistance = 3f;

        [Header("Healing between waves")]
        [Tooltip("Share of the player's max health given back when a wave is cleared (0.4 = 40%). 0 turns it off.")]
        [Range(0f, 1f)] [SerializeField] private float healShareAfterWave = 0.4f;
        [Tooltip("Optional effect spawned on the player when they are healed (e.g. a healing sparkle). Destroyed after healEffectSeconds.")]
        [SerializeField] private GameObject healEffect;
        [SerializeField] private float healEffectSeconds = 2f;
        [Tooltip("Colour of the short glow around the player when healed.")]
        [SerializeField] private Color healGlowColor = new Color(0.45f, 1f, 0.55f);

        private readonly List<GameObject> spawned = new();
        private Coroutine running;
        private Coroutine keeping;
        private Vector3 bossHome;
        private Quaternion bossHomeRotation;
        private bool bossReady;

        public int CurrentWave { get; private set; } = -1;
        public int WaveCount => waves.Length;
        public bool IsRunning => running != null;
        internal bool OccupiersDeployed { get; private set; }

        /// <summary>Wave index (0-based) and label, raised when a wave starts. For a UI to show "Wave 2/3".</summary>
        public event Action<int, string> WaveStarted;
        /// <summary>Raised when the boss is released after the last wave.</summary>
        public event Action BossReleased;
        /// <summary>Raised when the player is healed after a wave: wave index (0-based) and health given back. For a "+15" popup or sound.</summary>
        public event Action<int, float> WaveHealed;

        private void OnEnable()
        {
            if (!seal) return;
            seal.Entered += Begin;
            seal.Reopened += ResetArena;
        }

        private void OnDisable()
        {
            if (!seal) return;
            seal.Entered -= Begin;
            seal.Reopened -= ResetArena;
        }

        private IEnumerator Start()
        {
            if (gameObject.scene.name == "MossgateShrine" && name == "Shrine Court Waves" && seal && boss)
                gameObject.AddComponent<MossgateStory>().Initialize(this, seal, boss);
            // The ruins boss is the last fight: its death ends the game.
            if (gameObject.scene.name == "AutumnRuins" && boss && boss.TryGetComponent(out Health finalBoss))
                finalBoss.Died += VictoryScreen.ShowDragonFallen;

            // Additively loaded scenes are moved and their enemies switched on a frame after Start
            // (ShrinePassage, RuinsSceneSetup). Wait for that, then hold the boss back.
            yield return null;
            yield return null;
            AddGateBlockers();
            if (boss)
            {
                bossHome = boss.transform.position;
                bossHomeRotation = boss.transform.rotation;
                bossReady = true;
                if (waves.Length > 0)
                {
                    boss.gameObject.SetActive(false);
                    boss.gameObject.AddComponent<KeepOnNavMesh>();
                }
            }
        }

        private void Begin()
        {
            if (keepSides && keeping == null)
                keeping = StartCoroutine(KeepSides());
            if (running != null || waves.Length == 0) return;
            running = StartCoroutine(RunWaves());
        }

        private IEnumerator RunWaves()
        {
            yield return new WaitForSeconds(firstWaveDelay);

            for (int w = 0; w < waves.Length; w++)
            {
                CurrentWave = w;
                WaveStarted?.Invoke(w, waves[w].label);
                Debug.Log($"[ArenaWaves] {name}: wave {w + 1}/{waves.Length} {waves[w].label}");

                Spawn[] spawns = waves[w].spawns ?? Array.Empty<Spawn>();
                foreach (Spawn s in spawns)
                    if (s.point) s.point.SetTelegraph(true);
                yield return new WaitForSeconds(telegraphSeconds);

                foreach (Spawn s in spawns)
                {
                    if (s.point) s.point.SetTelegraph(false);
                    SpawnOne(s);
                }

                OccupiersDeployed = true;
                while (AnyAlive())
                    yield return null;

                OccupiersDeployed = false;
                HealPlayer(w);
                yield return new WaitForSeconds(breatherSeconds);
            }

            CurrentWave = waves.Length;
            ReleaseBoss();
            running = null;
        }

        private void HealPlayer(int wave)
        {
            if (healShareAfterWave <= 0f) return;
            var player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player || !player.TryGetComponent(out Health health) || health.IsDead) return;

            float before = health.Current;
            health.Heal(health.maxHealth * healShareAfterWave);
            float gained = health.Current - before;
            WaveHealed?.Invoke(wave, gained);
            Debug.Log($"[ArenaWaves] {name}: wave {wave + 1} cleared, healed player +{gained:0}");

            if (healEffect)
            {
                GameObject fx = Instantiate(healEffect, player.transform.position, Quaternion.identity, player.transform);
                Destroy(fx, healEffectSeconds);
            }
            StartCoroutine(HealGlow(player.transform));
        }

        // A short green light around the player so the heal reads even without a UI popup.
        private IEnumerator HealGlow(Transform player)
        {
            var go = new GameObject("Arena Heal Glow");
            go.transform.SetParent(player, false);
            go.transform.localPosition = Vector3.up * 1.2f;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = healGlowColor;
            light.range = 4f;
            light.shadows = LightShadows.None;

            const float duration = 1.2f;
            for (float t = 0f; t < duration && go; t += Time.deltaTime)
            {
                light.intensity = Mathf.Sin(t / duration * Mathf.PI) * 4f;
                yield return null;
            }
            if (go) Destroy(go);
        }

        private void SpawnOne(Spawn s)
        {
            if (!s.prefab || !s.point) return;

            Vector3 at = s.point.Position;
            if (NavMesh.SamplePosition(at, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                at = hit.position;
            else
                Debug.LogWarning($"[ArenaWaves] {s.point.name} is not on the NavMesh; the enemy may stand still.", s.point);

            // Face the player so the enemy notices them (EnemyBrain sees in a cone in front).
            Quaternion facing = s.point.transform.rotation;
            var player = FindAnyObjectByType<ExplorerPlayer>();
            if (player)
            {
                Vector3 to = player.transform.position - at;
                to.y = 0;
                if (to.sqrMagnitude > 0.01f) facing = Quaternion.LookRotation(to);
            }

            EnemyBrain enemy = Instantiate(s.prefab, at, facing, transform);
            enemy.gameObject.AddComponent<KeepOnNavMesh>();
            spawned.Add(enemy.gameObject);
        }

        // Only authored arena enemies and their split offspring count, never ambient world enemies.
        internal int LivingOccupiers
        {
            get
            {
                var count = 0;
                foreach (Health h in GetComponentsInChildren<Health>())
                    if (!h.IsDead) count++;
                return count;
            }
        }

        private bool AnyAlive() => LivingOccupiers > 0;

        private void ReleaseBoss()
        {
            if (!boss) return;
            boss.gameObject.SetActive(true);
            BossReleased?.Invoke();
            Debug.Log($"[ArenaWaves] {name}: boss released");
        }

        private void ResetArena()
        {
            if (running != null)
            {
                StopCoroutine(running);
                running = null;
            }
            if (keeping != null)
            {
                StopCoroutine(keeping);
                keeping = null;
            }

            foreach (Spawn s in AllSpawns())
                if (s.point) s.point.SetTelegraph(false);

            foreach (GameObject go in spawned)
                if (go) Destroy(go);
            foreach (EnemyBrain child in GetComponentsInChildren<EnemyBrain>(true))
                Destroy(child.gameObject); // split minis
            spawned.Clear();
            OccupiersDeployed = false;
            CurrentWave = -1;

            if (boss && bossReady && waves.Length > 0 && boss.TryGetComponent(out Health bossHealth) && !bossHealth.IsDead)
            {
                // Put the boss back at its post with full health and hide it until the waves are done again.
                bossHealth.ResetHealth();
                RecoverBeforeHiding(boss);
                if (boss.TryGetComponent(out NavMeshAgent agent) && agent.isOnNavMesh)
                    agent.Warp(bossHome);
                else
                    boss.transform.position = bossHome;
                boss.transform.rotation = bossHomeRotation;
                boss.gameObject.SetActive(false);
            }
        }

        // Switching a boss off stops its move half way. Without this it would come back frozen, or
        // still hovering with its walking switched off, the next time the last wave is cleared.
        private static void RecoverBeforeHiding(EnemyBrain enemy)
        {
            enemy.EndAbility();
            if (enemy.TryGetComponent(out FlightController flight))
                flight.Grounded();
            if (enemy.TryGetComponent(out NavMeshAgent agent))
                agent.enabled = true;
        }

        // ---- Keeping enemies on the right side of the gate --------------------------------------------

        private void AddGateBlockers()
        {
            if (!seal) return;
            GateNavBlocker.AddTo(seal.EntranceGrille);
            foreach (GameObject gate in seal.ExitGates)
                GateNavBlocker.AddTo(gate, useMeshesIfNoColliders: false); // only solid gates, not decorative runes
        }

        private bool TryInsideAnchor(out Vector3 anchor)
        {
            anchor = default;
            foreach (Spawn s in AllSpawns())
                if (s.point && NavMesh.SamplePosition(s.point.Position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                { anchor = hit.position; return true; }
            if (bossReady && NavMesh.SamplePosition(bossHome, out NavMeshHit bossHit, 2f, NavMesh.AllAreas))
            { anchor = bossHit.position; return true; }
            return false;
        }

        // Inside = can still walk to the arena's spawn points once the closed grille has cut the doorway.
        private static bool CanWalk(Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(from, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            return NavMesh.CalculatePath(hit.position, to, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        private static bool Walking(EnemyBrain enemy, out NavMeshAgent agent)
        {
            agent = null;
            return enemy && enemy.isActiveAndEnabled
                && enemy.TryGetComponent(out Health h) && !h.IsDead
                && enemy.TryGetComponent(out agent) && agent.enabled; // agent is off mid-leap (slime merge)
        }

        private bool IsOurs(EnemyBrain enemy) => enemy == boss || enemy.transform.IsChildOf(transform);

        private bool TryOutsidePoint(Vector3 inside, out Vector3 outside)
        {
            outside = default;
            GameObject grille = seal ? seal.EntranceGrille : null;
            if (!grille) return false;
            Vector3 door = grille.transform.position;
            if (grille.TryGetComponent(out NavMeshObstacle obstacle))
                door = grille.transform.TransformPoint(obstacle.center);
            Vector3 outward = door - seal.transform.position;
            outward.y = 0;
            if (outward.sqrMagnitude < 0.01f) outward = door - inside;
            outward.y = 0;
            Vector3 guess = door + outward.normalized * outsideDistance;
            guess.y = inside.y; // the obstacle's centre can be far above the floor (tall grilles)
            if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, 3f, NavMesh.AllAreas)) return false;
            outside = hit.position;
            return true;
        }

        /// <summary>
        /// Runs while the gate is shut. Enemies that were outside when it closed and somehow are inside get put
        /// back outside the door; wave enemies (and their split minis) or the boss that end up outside get put
        /// back on a spawn point.
        /// </summary>
        private IEnumerator KeepSides()
        {
            // Let the grille's obstacle carve the doorway out of the NavMesh first.
            yield return new WaitForSeconds(0.75f);
            if (!TryInsideAnchor(out Vector3 inside)) yield break;
            bool hasOutside = TryOutsidePoint(inside, out Vector3 outside);

            var wait = new WaitForSeconds(0.5f);
            while (seal && seal.IsAwaitingCompletion)
            {
                foreach (EnemyBrain enemy in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
                {
                    if (!Walking(enemy, out NavMeshAgent agent)) continue;
                    bool ours = IsOurs(enemy);
                    bool nearby = (enemy.transform.position - inside).sqrMagnitude < 60f * 60f;
                    if (!nearby) continue;

                    bool isInside = CanWalk(enemy.transform.position, inside);
                    if (ours && !isInside)
                    {
                        Vector3 back = NearestSpawn(enemy.transform.position, inside);
                        agent.Warp(back);
                        Debug.Log($"[ArenaWaves] {name}: {enemy.name} got out, put back inside");
                    }
                    else if (!ours && isInside && hasOutside)
                    {
                        // Spread them out a little, but never warp to a point off the NavMesh.
                        Vector2 jitter = UnityEngine.Random.insideUnitCircle * 1.2f;
                        Vector3 to = NavMesh.SamplePosition(outside + new Vector3(jitter.x, 0, jitter.y), out NavMeshHit spread, 1f, NavMesh.AllAreas)
                            ? spread.position : outside;
                        agent.Warp(to);
                        Debug.Log($"[ArenaWaves] {name}: outside enemy {enemy.name} was inside the closed arena, put back outside");
                    }
                }
                yield return wait;
            }
            keeping = null;
        }

        private Vector3 NearestSpawn(Vector3 from, Vector3 fallback)
        {
            Vector3 best = fallback;
            float bestSq = float.MaxValue;
            foreach (Spawn s in AllSpawns())
            {
                if (!s.point) continue;
                float d = (s.point.Position - from).sqrMagnitude;
                if (d < bestSq && NavMesh.SamplePosition(s.point.Position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                { bestSq = d; best = hit.position; }
            }
            return best;
        }

        private IEnumerable<Spawn> AllSpawns()
        {
            foreach (Wave w in waves)
                if (w.spawns != null)
                    foreach (Spawn s in w.spawns)
                        yield return s;
        }
    }
}
