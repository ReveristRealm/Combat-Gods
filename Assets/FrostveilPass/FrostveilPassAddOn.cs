using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Frostveil Pass: the snowy climb behind the Autumn Ruins' Stone Door, ending at the Winter Gate
    /// and the Winter Bell. Nothing in the existing scenes is edited. When the Autumn Ruins load, this
    /// loads the FrostveilPass scene beside them, builds the pass terrain from the height and paint
    /// data next to this script, places the Meadow pack dressing listed in the layout file, and builds
    /// the invisible walls. The one wall at the back of the Stone Door's alcove (Ruins Boundaries/Edge 23)
    /// is switched off only once the Stone Door itself is gone, which ShrineArenaSeal already does when
    /// the Corrupted Knight dies. Remove FrostveilPass from the build scene list and the game plays as before.
    ///
    /// All positions in the layout are ruins-local: where things are when AutumnRuins is open on its own.
    /// </summary>
    public sealed class FrostveilPassAddOn : MonoBehaviour
    {
        [Serializable]
        public sealed class PaletteEntry
        {
            public string name;
            public GameObject prefab;
            [Tooltip("A raw model (Quaternius FBX) that needs the -90 degree X turn and a 100x scale.")]
            public bool model;
        }

        [Serializable]
        private sealed class Layout
        {
            public TerrainInfo terrain;
            public Item[] items;
            public Wall[] walls;
            public Markers markers;
        }

        [Serializable]
        private sealed class TerrainInfo
        {
            public float x, z, width, length, height, baseY;
            public int resolution, splatResolution, seamRows;
        }

        [Serializable]
        private sealed class Item
        {
            public string p;
            public float x, z, yaw, s = 1f, dy, r;
            public float sx, sy, sz;
        }

        [Serializable]
        private sealed class Wall
        {
            public string name;
            public float[] flat;
        }

        [Serializable]
        private sealed class Markers
        {
            public float[] bell;
            public float[] braziers;
            public float[] ice;
            public float snowStartZ;
        }

        [Header("Data written by the layout tool")]
        [SerializeField] private TextAsset layoutFile;
        [SerializeField] private TextAsset heightsFile;
        [SerializeField] private TextAsset paintFile;

        [Header("Looks")]
        [Tooltip("Snow, trail and cliff, in the order the paint file uses.")]
        [SerializeField] private TerrainLayer[] terrainLayers;
        [SerializeField] private PaletteEntry[] palette;
        [SerializeField] private Material iceMaterial;
        [SerializeField] private GameObject snowEffect;

        [Header("Pieces already in this scene")]
        [SerializeField] private Transform winterBell;
        [SerializeField] private Transform[] braziers;

        [Header("Wall shape, matching the other level walls")]
        [SerializeField] private float wallHeight = 22f;
        [SerializeField] private float wallThickness = 0.8f;

        [Tooltip("How long to wait for the Autumn Ruins before giving up.")]
        [SerializeField] private float waitSeconds = 15f;

        private const string RuinsScene = "AutumnRuins";
        private const string AddOnScene = "FrostveilPass";

        // Where the ruins terrain sits when AutumnRuins has not been moved.
        private static readonly Vector3 RuinsTerrainPosition = new Vector3(-30f, -2f, 0f);

        private static bool requested;

        /// <summary>True once the Winter Bell has been rung this run: the end of the story.</summary>
        public static bool WinterBellRung { get; private set; }

        private Layout layout;
        private Terrain passTerrain;
        private Terrain ruinsTerrain;
        private ExplorerPlayer player;
        private ParticleSystem snow;
        private ShrineBell bell;
        private bool winterRung;
        private bool snowShaderOn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLoader()
        {
            requested = false;
            WinterBellRung = false;
            SceneManager.sceneLoaded -= LoadWithRuins;
            SetSnowCover(false);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() => SceneManager.sceneLoaded += LoadWithRuins;

        // Play Mode starts without reloading the open scene, so check what is already open too.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CheckOpenScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded)
                    LoadWithRuins(scene, LoadSceneMode.Additive);
            }
        }

        private static void LoadWithRuins(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                requested = false;
                WinterBellRung = false; // Play Again starts a new run.
            }
            if (scene.name == AddOnScene)
                requested = false;
            if (scene.name != RuinsScene || requested || SceneManager.GetSceneByName(AddOnScene).isLoaded)
                return;

            if (Application.CanStreamedLevelBeLoaded(AddOnScene))
            {
                requested = true;
                SceneManager.LoadSceneAsync(AddOnScene, LoadSceneMode.Additive);
            }
        }

        private IEnumerator Start()
        {
            // Wait a frame so ShrinePassage has finished moving the ruins into place.
            yield return null;

            Transform ruinsRoot = null;
            float deadline = Time.time + waitSeconds;
            while (!ruinsRoot && Time.time < deadline)
            {
                Scene ruins = SceneManager.GetSceneByName(RuinsScene);
                ruinsRoot = ruins.isLoaded ? FindRoot(ruins, "Ruins Terrain") : null;
                if (!ruinsRoot)
                    yield return null;
            }

            if (!ruinsRoot)
            {
                Debug.LogWarning("Frostveil Pass: the Autumn Ruins terrain was not found, so the pass stays closed.", this);
                yield break;
            }

            // The ruins may still be moving this frame; wait one more so the position has settled.
            yield return null;
            ruinsTerrain = ruinsRoot.GetComponent<Terrain>();
            transform.position = ruinsRoot.position - RuinsTerrainPosition;

            if (!layoutFile || !heightsFile || !paintFile)
            {
                Debug.LogWarning("Frostveil Pass: a data file is missing, so the pass is not built.", this);
                yield break;
            }

            layout = JsonUtility.FromJson<Layout>(layoutFile.text);
            BuildTerrain();
            Physics.SyncTransforms();
            PlaceDressing();
            PlaceMarkers();
            BuildWalls();
            StartCoroutine(OpenWhenDoorIsGone());
        }

        // ---------------------------------------------------------------- terrain

        private void BuildTerrain()
        {
            TerrainInfo t = layout.terrain;
            int res = t.resolution;
            var data = new TerrainData { heightmapResolution = res };
            data.size = new Vector3(t.width, t.height, t.length);

            byte[] raw = heightsFile.bytes;
            var heights = new float[res, res];
            for (int j = 0; j < res; j++)
            for (int i = 0; i < res; i++)
            {
                int k = (j * res + i) * 2;
                heights[j, i] = (raw[k] | (raw[k + 1] << 8)) / 65535f;
            }

            // Blend the first rows into the ruins ground, so the seam has no step.
            if (ruinsTerrain && t.seamRows > 0)
            {
                for (int i = 0; i < res; i++)
                {
                    float x = t.x + i / (float)(res - 1) * t.width;
                    Vector3 edge = transform.TransformPoint(new Vector3(x, 0f, t.z - 0.05f));
                    float ruinsY = ruinsTerrain.SampleHeight(edge) + ruinsTerrain.transform.position.y;
                    float local = Mathf.Clamp01((ruinsY - transform.position.y - t.baseY) / t.height);
                    for (int j = 0; j < t.seamRows; j++)
                    {
                        float blend = Mathf.SmoothStep(0f, 1f, j / (float)t.seamRows);
                        heights[j, i] = Mathf.Lerp(local, heights[j, i], blend);
                    }
                }
            }
            data.SetHeights(0, 0, heights);

            if (terrainLayers != null && terrainLayers.Length > 0)
            {
                data.terrainLayers = terrainLayers;
                int sr = t.splatResolution;
                data.alphamapResolution = sr;
                int layers = terrainLayers.Length;
                byte[] paint = paintFile.bytes;
                var maps = new float[sr, sr, layers];
                for (int j = 0; j < sr; j++)
                for (int i = 0; i < sr; i++)
                for (int l = 0; l < layers; l++)
                    maps[j, i, l] = paint[(j * sr + i) * 3 + Mathf.Min(l, 2)] / 255f;
                data.SetAlphamaps(0, 0, maps);
            }

            GameObject go = Terrain.CreateTerrainGameObject(data);
            go.name = "Frostveil Terrain";
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(t.x, t.baseY, t.z);
            passTerrain = go.GetComponent<Terrain>();
            if (ruinsTerrain)
            {
                passTerrain.materialTemplate = ruinsTerrain.materialTemplate;
                passTerrain.drawInstanced = ruinsTerrain.drawInstanced;
            }
        }

        private float GroundY(float x, float z)
        {
            Vector3 world = transform.TransformPoint(new Vector3(x, 0f, z));
            Terrain terrain = Inside(passTerrain, world) ? passTerrain : Inside(ruinsTerrain, world) ? ruinsTerrain : null;
            if (!terrain)
                return transform.position.y + layout.terrain.baseY + 4.5f;
            return terrain.SampleHeight(world) + terrain.transform.position.y;
        }

        private float LowestGround(float x, float z, float radius)
        {
            float y = GroundY(x, z);
            if (radius > 0f)
            {
                y = Mathf.Min(y, GroundY(x + radius, z));
                y = Mathf.Min(y, GroundY(x - radius, z));
                y = Mathf.Min(y, GroundY(x, z + radius));
                y = Mathf.Min(y, GroundY(x, z - radius));
            }
            return y;
        }

        private static bool Inside(Terrain terrain, Vector3 world)
        {
            if (!terrain)
                return false;
            Vector3 p = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            return world.x >= p.x && world.x <= p.x + size.x && world.z >= p.z && world.z <= p.z + size.z;
        }

        // ---------------------------------------------------------------- dressing

        private void PlaceDressing()
        {
            var lookup = new Dictionary<string, PaletteEntry>();
            foreach (PaletteEntry entry in palette)
            {
                if (entry != null && entry.prefab && !string.IsNullOrEmpty(entry.name))
                    lookup[entry.name] = entry;
            }

            var root = new GameObject("Frostveil Dressing").transform;
            root.SetParent(transform, false);
            var missing = new HashSet<string>();

            foreach (Item item in layout.items)
            {
                if (!lookup.TryGetValue(item.p, out PaletteEntry entry))
                {
                    missing.Add(item.p);
                    continue;
                }

                float worldY = LowestGround(item.x, item.z, item.r) + item.dy;
                Vector3 local = new Vector3(item.x, worldY - transform.position.y, item.z);
                Quaternion turn = Quaternion.Euler(0f, item.yaw, 0f);
                GameObject placed = Instantiate(entry.prefab, root);
                placed.transform.localPosition = local;
                if (entry.model)
                {
                    placed.transform.localRotation = turn * Quaternion.Euler(-90f, 0f, 0f);
                    placed.transform.localScale = Vector3.one * (100f * item.s);
                }
                else
                {
                    placed.transform.localRotation = turn;
                    placed.transform.localScale = item.sx > 0f ? new Vector3(item.sx, item.sy, item.sz) : Vector3.one * item.s;
                }
            }

            if (missing.Count > 0)
                Debug.LogWarning("Frostveil Pass: no palette entry for " + string.Join(", ", missing), this);
        }

        private void PlaceMarkers()
        {
            Markers m = layout.markers;
            if (winterBell && m.bell != null && m.bell.Length >= 3)
            {
                winterBell.localPosition = new Vector3(m.bell[0], GroundY(m.bell[0], m.bell[1]) - transform.position.y, m.bell[1]);
                winterBell.localRotation = Quaternion.Euler(0f, m.bell[2], 0f);
                bell = winterBell.GetComponentInChildren<ShrineBell>();
            }

            if (braziers != null && m.braziers != null)
            {
                for (int i = 0; i < braziers.Length && i * 2 + 1 < m.braziers.Length; i++)
                {
                    if (!braziers[i])
                        continue;
                    float x = m.braziers[i * 2], z = m.braziers[i * 2 + 1];
                    braziers[i].localPosition = new Vector3(x, GroundY(x, z) - transform.position.y, z);
                }
            }

            if (iceMaterial && m.ice != null)
            {
                for (int i = 0; i + 4 < m.ice.Length; i += 5)
                {
                    float x = m.ice[i], z = m.ice[i + 1];
                    GameObject ice = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    ice.name = "Frozen Pond";
                    Destroy(ice.GetComponent<Collider>());
                    ice.transform.SetParent(transform, false);
                    ice.transform.localPosition = new Vector3(x, GroundY(x, z) - transform.position.y + 0.04f, z);
                    ice.transform.localRotation = Quaternion.Euler(90f, m.ice[i + 4], 0f);
                    ice.transform.localScale = new Vector3(m.ice[i + 2], m.ice[i + 3], 1f);
                    ice.GetComponent<MeshRenderer>().sharedMaterial = iceMaterial;
                }
            }

            if (snowEffect)
            {
                GameObject s = Instantiate(snowEffect, transform);
                s.name = "Frostveil Snowfall";
                snow = s.GetComponent<ParticleSystem>();
                if (snow)
                    snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        // ---------------------------------------------------------------- walls

        private void BuildWalls()
        {
            var root = new GameObject("Frostveil Walls").transform;
            root.SetParent(transform, false);

            foreach (Wall wall in layout.walls)
            {
                if (wall.flat == null)
                    continue;
                for (int i = 0; i + 3 < wall.flat.Length; i += 2)
                {
                    var a = new Vector2(wall.flat[i], wall.flat[i + 1]);
                    var b = new Vector2(wall.flat[i + 2], wall.flat[i + 3]);
                    float length = Vector2.Distance(a, b);
                    if (length < 0.01f)
                        continue;

                    Vector2 mid = (a + b) * 0.5f;
                    float ground = Mathf.Min(GroundY(a.x, a.y), GroundY(b.x, b.y), GroundY(mid.x, mid.y));
                    var piece = new GameObject($"{wall.name} {i / 2}");
                    piece.transform.SetParent(root, false);
                    piece.transform.localPosition = new Vector3(mid.x, ground - transform.position.y + wallHeight * 0.5f - 4f, mid.y);
                    piece.transform.localRotation = Quaternion.LookRotation(new Vector3(b.x - a.x, 0f, b.y - a.y));
                    var box = piece.AddComponent<BoxCollider>();
                    box.size = new Vector3(wallThickness, wallHeight + 8f, length + wallThickness);
                }
            }
        }

        private IEnumerator OpenWhenDoorIsGone()
        {
            Scene ruins = SceneManager.GetSceneByName(RuinsScene);
            Transform door = FindRoot(ruins, "Stone Door");
            Transform back = FindPath(ruins, "Ruins Boundaries/Edge 23");
            if (!door || !back)
            {
                Debug.LogWarning("Frostveil Pass: the Stone Door or the wall behind it was not found, so the pass stays closed.", this);
                yield break;
            }

            var wait = new WaitForSeconds(0.5f);
            while (door && door.gameObject.activeInHierarchy)
                yield return wait;

            back.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- snow

        private void Update()
        {
            if (layout == null)
                return;

            if (!player)
                player = FindFirstObjectByType<ExplorerPlayer>();
            if (!player)
                return;

            Vector3 local = transform.InverseTransformPoint(player.transform.position);
            TerrainInfo t = layout.terrain;
            bool inPass = local.z > layout.markers.snowStartZ && local.x > t.x && local.x < t.x + t.width && local.z < t.z + t.length + 10f;

            if (bell && !winterRung && bell.IsSwinging)
            {
                winterRung = true;
                WinterBellRung = true;
                VictoryScreen.ShowWinterBell();
            }

            bool snowing = inPass && !winterRung;
            if (snow)
            {
                snow.transform.position = player.transform.position + Vector3.up * 8f;
                if (snowing && !snow.isEmitting)
                    snow.Play(true);
                else if (!snowing && snow.isEmitting)
                    snow.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (inPass != snowShaderOn)
            {
                snowShaderOn = inPass;
                SetSnowCover(inPass);
            }
        }

        private void OnDisable()
        {
            if (snowShaderOn)
                SetSnowCover(false);
            snowShaderOn = false;
        }

        /// <summary>
        /// The Meadow pack's Winter (and some Summer and Autumn) materials lay snow on their tops from
        /// shader globals. Nothing else in the game sets them, so they read zero everywhere. They are
        /// switched on only while the player is in the pass, so the rest of the valley keeps its look.
        /// </summary>
        private static void SetSnowCover(bool on)
        {
            float v = on ? 1f : 0f;
            Shader.SetGlobalFloat("ASPT_TopLayerHeightStart", -5000f);
            Shader.SetGlobalFloat("ASPT_TopLayerHeightFade", 1f);
            Shader.SetGlobalFloat("ASPT_TopLayerIntensity", v);
            Shader.SetGlobalFloat("ASPT_TopLayerOffset", 1f);
            Shader.SetGlobalFloat("ASPT_TopLayerContrast", 1f);
            Shader.SetGlobalFloat("ASPT_TopLayerArrowDirection", 1f);
            Shader.SetGlobalFloat("ASPT_TopLayerBottomOffset", 1f);
            Shader.SetGlobalFloat("ASPP_TopLayerIntensity", v);
            Shader.SetGlobalFloat("ASPP_TopLayerOffset", 1f);
            Shader.SetGlobalFloat("ASPP_TopLayerContrast", 1f);
        }

        // ---------------------------------------------------------------- lookup

        private static Transform FindRoot(Scene scene, string name)
        {
            if (!scene.isLoaded)
                return null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == name)
                    return root.transform;
            }
            return null;
        }

        private static Transform FindPath(Scene scene, string path)
        {
            string[] parts = path.Split('/');
            Transform current = FindRoot(scene, parts[0]);
            for (int i = 1; current && i < parts.Length; i++)
                current = current.Find(parts[i]);
            return current;
        }

        private void OnDrawGizmosSelected()
        {
            if (!layoutFile)
                return;
            Layout l = JsonUtility.FromJson<Layout>(layoutFile.text);
            if (l?.walls == null)
                return;
            Gizmos.color = new Color(1f, 0.3f, 0.3f);
            foreach (Wall wall in l.walls)
            {
                for (int i = 0; wall.flat != null && i + 3 < wall.flat.Length; i += 2)
                {
                    Vector3 a = transform.TransformPoint(new Vector3(wall.flat[i], 6f, wall.flat[i + 1]));
                    Vector3 b = transform.TransformPoint(new Vector3(wall.flat[i + 2], 6f, wall.flat[i + 3]));
                    Gizmos.DrawLine(a, b);
                }
            }
        }
    }
}
