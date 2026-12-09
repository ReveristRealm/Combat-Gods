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

        private readonly List<GameObject> spawned = new();
        private Coroutine running;
        private Vector3 bossHome;
        private Quaternion bossHomeRotation;
        private bool bossReady;

        public int CurrentWave { get; private set; } = -1;
        public int WaveCount => waves.Length;
        public bool IsRunning => running != null;

        /// <summary>Wave index (0-based) and label, raised when a wave starts. For a UI to show "Wave 2/3".</summary>
        public event Action<int, string> WaveStarted;
        /// <summary>Raised when the boss is released after the last wave.</summary>
        public event Action BossReleased;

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
            // Additively loaded scenes are moved and their enemies switched on a frame after Start
            // (ShrinePassage, RuinsSceneSetup). Wait for that, then hold the boss back.
            yield return null;
            yield return null;
            if (boss)
            {
                bossHome = boss.transform.position;
                bossHomeRotation = boss.transform.rotation;
                bossReady = true;
                if (waves.Length > 0)
                    boss.gameObject.SetActive(false);
            }
        }

        private void Begin()
        {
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

                while (AnyAlive())
                    yield return null;

                yield return new WaitForSeconds(breatherSeconds);
            }

            CurrentWave = waves.Length;
            ReleaseBoss();
            running = null;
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
            spawned.Add(enemy.gameObject);
        }

        private bool AnyAlive()
        {
            // Count everything under this object, not only what was spawned here: slimes split into
            // minis that are parented next to them (MitosisAbility / MiniSlimeAbility).
            foreach (Health h in GetComponentsInChildren<Health>())
                if (!h.IsDead) return true;
            return false;
        }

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

            foreach (Spawn s in AllSpawns())
                if (s.point) s.point.SetTelegraph(false);

            foreach (GameObject go in spawned)
                if (go) Destroy(go);
            foreach (EnemyBrain child in GetComponentsInChildren<EnemyBrain>(true))
                Destroy(child.gameObject); // split minis
            spawned.Clear();
            CurrentWave = -1;

            if (boss && bossReady && waves.Length > 0 && boss.TryGetComponent(out Health bossHealth) && !bossHealth.IsDead)
            {
                // Put the boss back at its post with full health and hide it until the waves are done again.
                bossHealth.ResetHealth();
                if (boss.TryGetComponent(out NavMeshAgent agent) && agent.isOnNavMesh)
                    agent.Warp(bossHome);
                else
                    boss.transform.position = bossHome;
                boss.transform.rotation = bossHomeRotation;
                boss.gameObject.SetActive(false);
            }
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
