using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Adds Stagcrown Heights, the hill above the East loop's north tip, without editing any
    /// existing scene. When Brookmill loads, this loads the StagcrownHeights scene beside it,
    /// moves it with the village, and builds the hill's ground from the height and paint data
    /// saved next to this script. The way up is a fork off the ring route's East Trail: once that
    /// trail is built, this scene's own walls go in first and only then is the one ring wall in
    /// the way switched off. Without the ring route the fork stays closed and nothing else changes.
    /// Remove StagcrownHeights from the build scene list and the game plays as before.
    ///
    /// All positions in this scene are village-local: where things are when BrookmillVillage is
    /// open on its own and has not been moved.
    /// </summary>
    public sealed class StagcrownHeightsAddOn : MonoBehaviour
    {
        [Serializable]
        public sealed class GroundTile
        {
            public string name;
            [Tooltip("Lower corner of the tile, village-local.")]
            public Vector3 origin;
            [Tooltip("Width, height range and depth in metres.")]
            public Vector3 size;
            [Tooltip("Heightmap: resolution x resolution 16-bit values, little-endian, rows run along z.")]
            public TextAsset heights;
            public int heightResolution = 129;
            [Tooltip("Paint: resolution x resolution x one byte per layer.")]
            public TextAsset paint;
            public int paintResolution = 128;
        }

        [Header("Ground")]
        [SerializeField] private GroundTile[] tiles;
        [SerializeField] private TerrainLayer[] terrainLayers;
        [SerializeField] private Material terrainMaterial;
        [SerializeField] private float pixelError = 2f;

        [Header("Fork off the ring route's East Trail")]
        [Tooltip("The ring route wall that stands across the fork. Root/child path in the RingRoute scene.")]
        [SerializeField] private string ringWallPath = "Ring Route Add-On/East Trail/East Trail Right 4";
        [SerializeField] private string ringBranchPath = "Ring Route Add-On/East Trail";
        [Tooltip("The gap in the ring wall, village-local x and z.")]
        [SerializeField] private Vector2 gapStart = new Vector2(27.53f, 44.88f);
        [SerializeField] private Vector2 gapEnd = new Vector2(26.56f, 48.76f);
        [Tooltip("Ring trees and bushes closer than this to the gap are hidden.")]
        [SerializeField] private float gapClearance = 2.4f;
        [Tooltip("This scene's walls that stand in for the switched-off ring wall.")]
        [SerializeField] private GameObject forkWalls;
        [SerializeField] private float waitSeconds = 40f;

        private const string VillageScene = "BrookmillVillage";
        private const string RingScene = "RingRoute";
        private const string AddOnScene = "StagcrownHeights";

        // Where the village terrain sits when Brookmill has not been moved.
        private static readonly Vector3 VillageTerrainPosition = new Vector3(-27f, -4f, -24f);

        private static bool requested;

        private Vector3 offset;

        /// <summary>How far the whole scene was moved to follow the village.</summary>
        public Vector3 Offset => offset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLoader()
        {
            requested = false;
            SceneManager.sceneLoaded -= LoadWithVillage;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() => SceneManager.sceneLoaded += LoadWithVillage;

        // This project enters Play Mode without reloading the open scene, so no loaded event
        // fires for it. Check the scenes that are already open as well.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CheckOpenScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded)
                    LoadWithVillage(scene, LoadSceneMode.Additive);
            }
        }

        private static void LoadWithVillage(Scene scene, LoadSceneMode mode)
        {
            // A single-mode load throws away any add-on that was open.
            if (mode == LoadSceneMode.Single)
                requested = false;

            if (scene.name == AddOnScene)
                requested = false;

            if (scene.name != VillageScene || requested || SceneManager.GetSceneByName(AddOnScene).isLoaded)
                return;

            if (Application.CanStreamedLevelBeLoaded(AddOnScene))
            {
                requested = true;
                SceneManager.LoadSceneAsync(AddOnScene, LoadSceneMode.Additive);
            }
        }

        private IEnumerator Start()
        {
            // Wait a frame so ShrinePassage has finished moving the village into place.
            yield return null;

            Scene village = SceneManager.GetSceneByName(VillageScene);
            Transform villageTerrain = village.isLoaded ? FindRoot(village, "Brookmill Terrain") : null;
            if (!villageTerrain)
            {
                Debug.LogWarning("Stagcrown Heights: Brookmill's terrain was not found, so the hill was not built.", this);
                yield break;
            }

            offset = villageTerrain.position - VillageTerrainPosition;
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                root.transform.position += offset;

            BuildGround();
            Physics.SyncTransforms();

            StartCoroutine(OpenFork());
        }

        private void BuildGround()
        {
            if (tiles == null)
                return;

            var groundRoot = new GameObject("Stagcrown Ground");
            SceneManager.MoveGameObjectToScene(groundRoot, gameObject.scene);

            foreach (GroundTile tile in tiles)
            {
                TerrainData data = BuildTerrainData(tile);
                if (!data)
                    continue;

                GameObject terrainObject = Terrain.CreateTerrainGameObject(data);
                terrainObject.name = tile.name;
                terrainObject.transform.SetParent(groundRoot.transform, false);
                terrainObject.transform.position = tile.origin + offset;

                var terrain = terrainObject.GetComponent<Terrain>();
                if (terrainMaterial)
                    terrain.materialTemplate = terrainMaterial;
                terrain.heightmapPixelError = pixelError;
                terrain.detailObjectDistance = 80f;
                terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            }
        }

        private TerrainData BuildTerrainData(GroundTile tile)
        {
            int res = tile.heightResolution;
            if (!tile.heights || tile.heights.bytes.Length < res * res * 2)
            {
                Debug.LogWarning($"Stagcrown Heights: height data for {tile.name} is missing or too short.", this);
                return null;
            }

            var data = new TerrainData { name = tile.name };
            data.heightmapResolution = res;
            // The size has to be set after the resolution, which resets it.
            data.size = tile.size;

            byte[] raw = tile.heights.bytes;
            var heights = new float[res, res];
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    int i = (z * res + x) * 2;
                    heights[z, x] = (raw[i] | (raw[i + 1] << 8)) / 65535f;
                }
            }

            data.SetHeights(0, 0, heights);

            int layerCount = terrainLayers?.Length ?? 0;
            int paintRes = tile.paintResolution;
            if (layerCount > 0)
            {
                data.terrainLayers = terrainLayers;
                if (tile.paint && tile.paint.bytes.Length >= paintRes * paintRes * layerCount)
                {
                    data.alphamapResolution = paintRes;
                    byte[] paint = tile.paint.bytes;
                    var maps = new float[paintRes, paintRes, layerCount];
                    for (int z = 0; z < paintRes; z++)
                    {
                        for (int x = 0; x < paintRes; x++)
                        {
                            int i = (z * paintRes + x) * layerCount;
                            float sum = 0f;
                            for (int l = 0; l < layerCount; l++)
                                sum += paint[i + l];

                            for (int l = 0; l < layerCount; l++)
                                maps[z, x, l] = sum > 0f ? paint[i + l] / sum : (l == 0 ? 1f : 0f);
                        }
                    }

                    data.SetAlphamaps(0, 0, maps);
                }
            }

            return data;
        }

        private IEnumerator OpenFork()
        {
            GameObject ringWall = null;
            float deadline = Time.time + waitSeconds;
            while (!ringWall && Time.time < deadline)
            {
                ringWall = FindPath(RingScene, ringWallPath);
                if (!ringWall)
                    yield return new WaitForSeconds(0.5f);
            }

            if (!ringWall)
            {
                Debug.Log("Stagcrown Heights: the ring route's East Trail was not built, so the way up stays closed.", this);
                yield break;
            }

            // The ring route builds its walls and plants in the same frame. Give it one more.
            yield return null;

            // Our walls first, the ring wall last, so there is never a gap with nothing behind it.
            if (forkWalls)
                forkWalls.SetActive(true);
            Physics.SyncTransforms();

            GameObject branch = FindPath(RingScene, ringBranchPath);
            if (branch)
                HidePlantsInGap(branch.transform);

            ringWall.SetActive(false);
            Physics.SyncTransforms();
        }

        // The ring route plants trees and bushes along its walls. The few in the gap would block it.
        private void HidePlantsInGap(Transform branch)
        {
            Vector2 a = gapStart + new Vector2(offset.x, offset.z);
            Vector2 b = gapEnd + new Vector2(offset.x, offset.z);
            foreach (Transform child in branch)
            {
                if (child.GetComponent<BoxCollider>() && child.childCount == 0)
                    continue;

                Vector2 at = new Vector2(child.position.x, child.position.z);
                if (DistanceToSegment(at, a, b) < gapClearance)
                    child.gameObject.SetActive(false);
            }
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        private static GameObject FindPath(string sceneName, string path)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(path))
                return null;

            int slash = path.IndexOf('/');
            Transform root = FindRoot(scene, slash < 0 ? path : path.Substring(0, slash));
            if (!root)
                return null;

            Transform found = slash < 0 ? root : root.Find(path.Substring(slash + 1));
            return found ? found.gameObject : null;
        }

        private static Transform FindRoot(Scene scene, string rootName)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == rootName)
                    return root.transform;
            }

            return null;
        }

#if UNITY_EDITOR
        // Outlines the ground tiles and the fork gap where they land beside an unmoved village.
        private void OnDrawGizmos()
        {
            if (Application.isPlaying)
                return;

            Gizmos.color = new Color(0.4f, 0.85f, 0.4f, 0.8f);
            if (tiles != null)
            {
                foreach (GroundTile tile in tiles)
                    Gizmos.DrawWireCube(tile.origin + new Vector3(tile.size.x, 8f, tile.size.z) * 0.5f, new Vector3(tile.size.x, 16f, tile.size.z));
            }

            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.9f);
            Gizmos.DrawLine(new Vector3(gapStart.x, 4f, gapStart.y), new Vector3(gapEnd.x, 4f, gapEnd.y));
        }
#endif
    }
}
