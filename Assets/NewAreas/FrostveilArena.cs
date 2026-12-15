using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// The last fight: an arena on open ground in front of Frostveil's Winter Gate. Walk in and three
    /// waves come (a slime, a lich and a beholder; a turtle and a Soul Eater; a Soul Eater and a Nightmare), then
    /// the Usurper Dragon, the white dragon, made the hardest boss in the game (600 health, more armour and
    /// damage than the Terror Bringer in the ruins). Its death is the end of the game (the Victory card). If the player dies or walks far away,
    /// the arena resets. Built and run by NewAreaExtras, which holds the enemy prefabs.
    /// </summary>
    public sealed class FrostveilArena : MonoBehaviour
    {
        private const float StartRadius = 12f;
        private const float LeaveRadius = 45f;
        private const float SpawnRadius = 7f;

        public enum Phase { Waiting, Waves, Boss, Won }

        /// <summary>Where the run is; the objective line reads this.</summary>
        public static Phase Current { get; private set; }

        private const float RingRadius = 17f;
        private const int RingPieces = 28;

        private GameObject[][] waves = new GameObject[0][];
        private Material iceMaterial;
        private GameObject ring;
        private GameObject boss;
        private readonly List<Health> alive = new List<Health>();
        private int wave;
        private ExplorerPlayer player;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => Current = Phase.Waiting;

        public void Setup(GameObject[][] waveEnemies, GameObject bossPrefab, Material ice = null)
        {
            waves = waveEnemies;
            boss = bossPrefab;
            iceMaterial = ice;
            Current = Phase.Waiting;
            // The girl the story is about, held at the back of the arena until the Usurper falls.
            if (!GetComponent<WinterGateCaptive>())
                gameObject.AddComponent<WinterGateCaptive>().Setup(ice);
        }

        private void Update()
        {
            if (Current == Phase.Won)
                return;
            if (!player || !player.isActiveAndEnabled)
                player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player)
                return;

            Health playerHealth = player.GetComponent<Health>();
            float distance = Vector3.Distance(player.transform.position, transform.position);

            if (Current == Phase.Waiting)
            {
                if (distance <= StartRadius && !(playerHealth && playerHealth.IsDead))
                {
                    wave = 0;
                    Current = Phase.Waves;
                    InteractPrompt.ShowMessage("<b>The Winter Gate</b>\nThe ice seals you in: three waves, then the Usurper Dragon.", 5f);
                    RaiseRing();
                    SpawnWave();
                }
                return;
            }

            if ((playerHealth && playerHealth.IsDead) || distance > LeaveRadius)
            {
                ResetArena();
                return;
            }

            alive.RemoveAll(h => !h || h.IsDead);
            if (alive.Count > 0)
                return;

            if (Current == Phase.Waves)
            {
                wave++;
                if (wave < waves.Length)
                    SpawnWave();
                else
                    SpawnBoss();
            }
            else if (Current == Phase.Boss)
            {
                Current = Phase.Won;
                LowerRing();
                Checkpoint.SetAtPlayer();
                VictoryScreen.ShowFinalVictory();
            }
        }

        private void SpawnWave()
        {
            GameObject[] enemies = waves[wave];
            for (int i = 0; i < enemies.Length; i++)
                Spawn(enemies[i], i, enemies.Length, $"Winter Gate Wave {wave + 1} {i + 1}", 1f);
            if (wave > 0)
                InteractPrompt.ShowMessage($"Wave {wave + 1} of {waves.Length}", 2.5f);
        }

        private void SpawnBoss()
        {
            Current = Phase.Boss;
            Health wyrm = Spawn(boss, 0, 1, "Usurper Dragon", 1f);
            if (wyrm)
            {
                // The hardest fight in the game: tougher than the ruins boss (360 health, armour 1.3).
                wyrm.maxHealth = 600f;
                wyrm.armor = Mathf.Max(wyrm.armor, 1.35f);
                wyrm.ResetHealth();
                var brain = wyrm.GetComponent<EnemyBrain>();
                if (brain) brain.attackDamage *= 1.6f;
            }
            InteractPrompt.ShowMessage("<b>The Usurper Dragon</b> descends.", 4f);
        }

        private Health Spawn(GameObject prefab, int index, int count, string name, float scale)
        {
            if (!prefab)
                return null;
            float angle = (index / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + 0.4f;
            Vector3 around = transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (count == 1 ? SpawnRadius * 0.6f : SpawnRadius);
            if (!NavMesh.SamplePosition(around, out NavMeshHit hit, 6f, NavMesh.AllAreas))
                return null;
            Vector3 look = transform.position - hit.position;
            look.y = 0f;
            GameObject enemy = Instantiate(prefab, hit.position, look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity);
            enemy.name = name;
            enemy.transform.localScale *= scale;
            SceneManager.MoveGameObjectToScene(enemy, gameObject.scene);
            Health health = enemy.GetComponent<Health>();
            if (health)
                alive.Add(health);
            return health;
        }

        private void ResetArena()
        {
            foreach (Health h in alive)
                if (h) Destroy(h.gameObject);
            alive.Clear();
            Current = Phase.Waiting;
            LowerRing();
        }

        /// <summary>A ring of ice walls around the arena while the fight lasts, like the other arenas' gates.</summary>
        private void RaiseRing()
        {
            LowerRing();
            ring = new GameObject("Winter Gate Ice Ring");
            ring.transform.SetParent(transform, false);
            float piece = 2f * Mathf.PI * RingRadius / RingPieces + 0.4f;
            for (int i = 0; i < RingPieces; i++)
            {
                float angle = i * Mathf.PI * 2f / RingPieces;
                Vector3 at = transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * RingRadius;
                float ground = at.y;
                if (Physics.Raycast(at + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore))
                    ground = hit.point.y;
                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "Ice Wall " + (i + 1);
                wall.transform.SetParent(ring.transform, true);
                wall.transform.position = new Vector3(at.x, ground + 1.2f, at.z);
                wall.transform.rotation = Quaternion.LookRotation(transform.position - at, Vector3.up);
                wall.transform.localScale = new Vector3(piece, 5f, 0.8f);
                if (iceMaterial)
                    wall.GetComponent<Renderer>().sharedMaterial = iceMaterial;
            }
        }

        private void LowerRing()
        {
            if (ring) Destroy(ring);
            ring = null;
        }
    }
}
