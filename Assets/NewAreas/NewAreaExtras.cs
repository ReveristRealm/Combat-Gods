using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// What Stillmere Lake and Frostveil Pass need to play like the other areas, made at run time:
    /// - Stillmere: a fishing spot at the end of the dock, three healing herbs and a supply box, a NavMesh
    ///   for the lake shore, two slimes and a turtle along the shore and the Mire King (a giant slime).
    /// - Frostveil (the last climb): a NavMesh for the pass, a slime and a lich on the way up, three herbs,
    ///   a supply box near the top and the final arena at the Winter Gate (see FrostveilArena).
    /// Herbs and boxes are copies of the East loop's own, so they heal and refill the same way.
    /// Loaded from Resources/NewAreaExtras (which holds the enemy prefabs). Delete both to remove it.
    /// </summary>
    public sealed class NewAreaExtras : MonoBehaviour
    {
        [SerializeField] private GameObject slime, lich, golem, turtle, beholder, soulEater, usurper, nightmare;
        [SerializeField] private Material iceMaterial;

        private static NewAreaExtras instance;
        private TerrainData seamFixedFor;
        private float nextCheck;

        // Frostveil's layout is stored ruins-local; this is its terrain corner in that space.
        private static readonly Vector3 FrostveilLayoutOrigin = new Vector3(-45f, -2f, 90f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance)
                return;
            var prefab = Resources.Load<NewAreaExtras>("NewAreaExtras");
            instance = prefab ? Instantiate(prefab) : new GameObject().AddComponent<NewAreaExtras>();
            instance.name = "New Area Extras";
            DontDestroyOnLoad(instance.gameObject);
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck)
                return;
            nextCheck = Time.unscaledTime + 0.5f;

            Transform herb = Find("BrookmillEast", "Healing Herb East 1");
            Transform box = Find("BrookmillEast", "Supply Box (East Bell Hollow)");
            if (!herb || !box)
                return;

            // The two loop dragons fight in the Frostveil arena instead (Soul Eater in the last wave,
            // Terror Bringer as the ruins boss), so they are switched off where the scenes placed them.
            HideLoopDragon("BrookmillWest", "West Soul Eater Dragon");
            HideLoopDragon("BrookmillEast", "East Terror Bringer Dragon");

            // No dragons in the first arena (its Nightmare becomes a rock golem); the Nightmare moves to
            // the ruins arena's last wave. The Usurper Dragon is saved for the Frostveil finale.
            SwapArenaDragons("MossgateShrine", "Shrine Court Waves", golem);
            SwapArenaDragons("AutumnRuins", "Ruins Arena Waves", nightmare);
            AddToWave("AutumnRuins", "Ruins Arena Waves", 2, lich);

            Terrain lake = NewAreaSetup.FindTerrain("Stillmere Terrain");
            if (lake && lake.gameObject.activeInHierarchy && !Find(lake.gameObject.scene.name, "Stillmere Extras"))
                BuildStillmere(lake, herb.gameObject, box.gameObject);

            Terrain ruins = NewAreaSetup.FindTerrain("Ruins Terrain");
            if (lake && ruins && lake.gameObject.activeInHierarchy && lake.terrainData != seamFixedFor)
            {
                seamFixedFor = lake.terrainData;
                TuckUnder(lake, ruins);
            }

            Terrain pass = NewAreaSetup.FindTerrain("Frostveil Terrain");
            if (pass && pass.gameObject.activeInHierarchy && !Find(pass.gameObject.scene.name, "Frostveil Extras"))
                BuildFrostveil(pass, herb.gameObject, box.gameObject);
        }

        private static void SwapArenaDragons(string sceneName, string arenaName, GameObject replacement)
        {
            Transform arena = Find(sceneName, arenaName);
            var waves = arena ? arena.GetComponent<ArenaWaves>() : null;
            var with = replacement ? replacement.GetComponent<EnemyBrain>() : null;
            if (!waves || !with)
                return;

            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var list = typeof(ArenaWaves).GetField("waves", flags)?.GetValue(waves) as ArenaWaves.Wave[];
            if (list == null)
                return;
            foreach (ArenaWaves.Wave wave in list)
            {
                if (wave.spawns == null)
                    continue;
                for (int i = 0; i < wave.spawns.Length; i++)
                {
                    EnemyBrain prefab = wave.spawns[i].prefab;
                    if (prefab && prefab != with && prefab.name.Contains("Dragon"))
                        wave.spawns[i].prefab = with;
                }
            }
        }

        /// <summary>Adds one enemy to a wave (once), at a spawn point the arena already uses.</summary>
        private static void AddToWave(string sceneName, string arenaName, int waveIndex, GameObject extra)
        {
            Transform arena = Find(sceneName, arenaName);
            var waves = arena ? arena.GetComponent<ArenaWaves>() : null;
            var brain = extra ? extra.GetComponent<EnemyBrain>() : null;
            var field = typeof(ArenaWaves).GetField("waves", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var list = waves ? field?.GetValue(waves) as ArenaWaves.Wave[] : null;
            if (!brain || list == null || waveIndex >= list.Length || list[waveIndex].spawns == null)
                return;

            ArenaWaves.Spawn[] spawns = list[waveIndex].spawns;
            ArenaSpawnPoint point = null;
            foreach (ArenaWaves.Spawn s in spawns)
                if (s.prefab == brain) return; // already added
            // A point this wave does not use yet, taken from the other waves.
            foreach (ArenaWaves.Wave w in list)
                if (w.spawns != null)
                    foreach (ArenaWaves.Spawn s in w.spawns)
                        if (s.point && System.Array.FindIndex(spawns, x => x.point == s.point) < 0) point = s.point;
            if (!point && spawns.Length > 0) point = spawns[0].point;

            var grown = new ArenaWaves.Spawn[spawns.Length + 1];
            spawns.CopyTo(grown, 0);
            grown[spawns.Length] = new ArenaWaves.Spawn { prefab = brain, point = point };
            list[waveIndex].spawns = grown;
        }

        private static void HideLoopDragon(string sceneName, string name)
        {
            Transform dragon = Find(sceneName, name);
            if (dragon && dragon.gameObject.activeSelf)
                dragon.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- Stillmere

        private void BuildStillmere(Terrain lake, GameObject herb, GameObject box)
        {
            Scene scene = lake.gameObject.scene;
            var root = NewRoot("Stillmere Extras", scene);
            Vector3 offset = lake.transform.position - StillmereLayout.TilePosition;

            // Fishing at the end of the dock, a copy of the West loop's spot with its cast target moved.
            Transform fishingSource = Find("BrookmillWest", "Fishing Spot (Upper Stream Footbridge)");
            if (fishingSource)
            {
                StillmereLayout.DockShoreEnd(out Vector2 intoLake);
                Vector2 end = StillmereLayout.DockLakeEnd();
                Vector2 stand = end - intoLake * 0.8f;
                Vector2 cast = end + intoLake * 4f;
                GameObject spot = Instantiate(fishingSource.gameObject, root.transform);
                spot.name = "Fishing Spot (Stillmere Dock)";
                spot.transform.position = new Vector3(stand.x, StillmereLayout.DockDeckHeight, stand.y) + offset;
                spot.transform.rotation = Quaternion.LookRotation(new Vector3(intoLake.x, 0f, intoLake.y), Vector3.up);
                Transform target = spot.transform.Find("Cast Target");
                if (target)
                    target.position = new Vector3(cast.x, StillmereLayout.WaterLevel, cast.y) + offset;
            }

            // Herbs just off the shore path, on the land side.
            Vector2[] shore = StillmereLayout.ShorePath;
            foreach (int i in new[] { 2, 4, 6 })
            {
                Vector2 away = (shore[i] - StillmereLayout.LakeCentre).normalized * 2f;
                Vector2 at = shore[i] + away;
                Vector3 p = NewAreaSetup.GroundAt(new Vector3(at.x, 20f, at.y) + offset, StillmereLayout.MeadowHeight + offset.y);
                Copy(herb, p + Vector3.up * 0.2f, root.transform, "Healing Herb (Stillmere " + i + ")");
            }

            // A supply box near the dock landing.
            Vector3 landing = NewAreaSetup.GroundAt(new Vector3(shore[1].x, 20f, shore[1].y) + offset, StillmereLayout.MeadowHeight + offset.y);
            if (NewAreaSetup.FindOpenSpot(landing, 2f, 8f, 1f, out Vector3 boxAt))
                Copy(box, boxAt, root.transform, "Supply Box (Stillmere)");

            // Enemies need walkable ground: a NavMesh over the lake tile only.
            BuildNavMesh(root, lake);
            Spawn(slime, ShoreAt(shore[3], offset), root.transform, "Stillmere Slime 1");
            Spawn(turtle, ShoreAt(shore[4], offset), root.transform, "Stillmere Turtle");
            Spawn(slime, ShoreAt(shore[5], offset), root.transform, "Stillmere Slime 2");

            // The Mire King: a giant, tougher slime at the far end of the shore path.
            GameObject king = Spawn(slime, ShoreAt(shore[6], offset), root.transform, "Mire King");
            if (king)
            {
                king.transform.localScale *= 2.2f;
                Health health = king.GetComponent<Health>();
                if (health)
                {
                    health.maxHealth *= 5f;
                    health.ResetHealth();
                }
                var brain = king.GetComponent<EnemyBrain>();
                if (brain) brain.attackDamage *= 1.4f;
            }
        }

        /// <summary>
        /// Stillmere's tile overlaps the ruins along a 6 m strip, where its north-east corner rose up to 12 m
        /// through the ruins ground. Keep the lake ground just under the ruins there, blended over 2 m, so only
        /// the ruins surface shows. The lake terrain is a run-time copy, so no asset changes.
        /// </summary>
        private static void TuckUnder(Terrain lake, Terrain ruins)
        {
            TerrainData data = lake.terrainData;
#if UNITY_EDITOR
            // Only touch the run-time copy, never the saved terrain asset.
            if (!string.IsNullOrEmpty(UnityEditor.AssetDatabase.GetAssetPath(data)))
                return;
#endif
            int res = data.heightmapResolution;
            Vector3 lp = lake.transform.position, size = data.size;
            Vector3 rp = ruins.transform.position, rs = ruins.terrainData.size;
            float[,] heights = data.GetHeights(0, 0, res, res);
            bool changed = false;
            for (int j = 0; j < res; j++)
            {
                float z = lp.z + size.z * j / (res - 1);
                if (z < rp.z || z > rp.z + rs.z) continue;
                for (int i = 0; i < res; i++)
                {
                    float x = lp.x + size.x * i / (res - 1);
                    if (x < rp.x - 2f) continue;
                    float own = heights[j, i] * size.y + lp.y;
                    float under = ruins.SampleHeight(new Vector3(x, 0f, z)) + rp.y - 0.15f;
                    if (own <= under) continue;
                    float t = Mathf.Clamp01((x - (rp.x - 2f)) / 2f);
                    heights[j, i] = (Mathf.Lerp(own, under, t) - lp.y) / size.y;
                    changed = true;
                }
            }
            if (changed)
                data.SetHeights(0, 0, heights);
        }

        private static Vector3 ShoreAt(Vector2 at, Vector3 offset)
        {
            return NewAreaSetup.GroundAt(new Vector3(at.x, 20f, at.y) + offset, StillmereLayout.MeadowHeight + offset.y);
        }

        private static void BuildNavMesh(GameObject root, Terrain terrain)
        {
            Vector3 size = terrain.terrainData.size;
            var surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = terrain.transform.position + new Vector3(size.x * 0.5f, size.y * 0.5f, size.z * 0.5f) - root.transform.position;
            surface.size = size + new Vector3(0f, 10f, 0f);
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }

        // ---------------------------------------------------------------- Frostveil

        private void BuildFrostveil(Terrain pass, GameObject herb, GameObject box)
        {
            Scene scene = pass.gameObject.scene;
            var root = NewRoot("Frostveil Extras", scene);
            Vector3 offset = pass.transform.position - FrostveilLayoutOrigin;

            // Walkable ground for enemies, over the whole pass.
            BuildNavMesh(root, pass);

            Spawn(slime, LayoutPoint(offset, 0f, 122f), root.transform, "Frostveil Slime");
            Spawn(lich, LayoutPoint(offset, 0f, 165f), root.transform, "Frostveil Lich");

            foreach (Vector2 at in new[] { new Vector2(2.5f, 110f), new Vector2(-2.5f, 150f), new Vector2(2.5f, 185f) })
                if (OnNavMesh(LayoutPoint(offset, at.x, at.y), out Vector3 p))
                    Copy(herb, p + Vector3.up * 0.2f, root.transform, "Healing Herb (Frostveil)");

            if (OnNavMesh(LayoutPoint(offset, 3.5f, 192f), out Vector3 boxAt))
                Copy(box, boxAt, root.transform, "Supply Box (Frostveil)");

            // The final arena on open, reachable ground in front of the Winter Gate.
            Vector3 gate = LayoutPoint(offset, 0f, 212f);
            if (NewAreaSetup.FindOpenSpot(gate, 0f, 30f, 5f, out Vector3 arenaAt, requireNavMesh: true)
                || OnNavMesh(gate, out arenaAt))
            {
                var arenaObject = new GameObject("Winter Gate Arena");
                arenaObject.transform.SetParent(root.transform, false);
                arenaObject.transform.position = arenaAt;
                arenaObject.AddComponent<FrostveilArena>().Setup(
                    new[]
                    {
                        new[] { slime, lich, beholder },
                        new[] { turtle, soulEater },
                        new[] { soulEater, nightmare },
                    },
                    usurper,
                    iceMaterial);
                MiniMapMarker marker = MiniMapMarker.Ensure(arenaObject, MiniMapMarker.Kind.Custom, pinToEdge: true);
                typeof(MiniMapMarker).GetField("customColor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    ?.SetValue(marker, new Color(1f, 0.35f, 0.3f)); // red: the last fight
            }
        }

        private static Vector3 LayoutPoint(Vector3 offset, float x, float z)
        {
            return NewAreaSetup.GroundAt(new Vector3(x, 40f, z) + offset, offset.y);
        }

        private static GameObject Spawn(GameObject prefab, Vector3 around, Transform parent, string name)
        {
            if (!prefab || !OnNavMesh(around, out Vector3 at))
                return null;
            GameObject enemy = Instantiate(prefab, at, Quaternion.Euler(0f, 180f, 0f));
            enemy.name = name;
            SceneManager.MoveGameObjectToScene(enemy, parent.gameObject.scene);
            return enemy;
        }

        private static bool OnNavMesh(Vector3 around, out Vector3 point)
        {
            point = around;
            if (!NavMesh.SamplePosition(around, out NavMeshHit hit, 3f, NavMesh.AllAreas)
                && !NavMesh.SamplePosition(around, out hit, 9f, NavMesh.AllAreas))
                return false;
            point = hit.position;
            return true;
        }

        // ---------------------------------------------------------------- helpers

        private static GameObject NewRoot(string name, Scene scene)
        {
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            return root;
        }

        private static void Copy(GameObject source, Vector3 at, Transform parent, string name)
        {
            GameObject copy = Instantiate(source, at, source.transform.rotation, parent);
            copy.name = name;
        }

        private static Transform Find(string sceneName, string name)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid() || !scene.isLoaded)
                return null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == name)
                    return root.transform;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name)
                        return t;
            }
            return null;
        }
    }
}
