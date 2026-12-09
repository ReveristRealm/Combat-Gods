using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Adds Stillmere Lake north-west of the West loop without editing the existing scene files.
    /// When Brookmill loads, this loads the StillmereLake scene beside it. Once the village and the
    /// West loop are in place, the lake is moved beside them, its ground is joined to theirs, and
    /// only then is a gap opened in the West loop's North Rim. If the ring route is in the game,
    /// its rim wall across that gap is replaced the same way. Nothing is deleted. Remove
    /// StillmereLake from the build scene list and the game plays as before.
    ///
    /// Everything in the StillmereLake scene is stored village-local and saved switched off, so
    /// nothing appears or collides before it has been moved.
    /// </summary>
    public sealed class StillmereLakeAddOn : MonoBehaviour
    {
        [Tooltip("The whole lake area, saved switched off at village-local positions.")]
        [SerializeField] private Transform content;
        [SerializeField] private Terrain lakeTerrain;
        [Tooltip("Groups whose pieces stand on the ground and follow it if the edges are re-joined.")]
        [SerializeField] private Transform[] groundDressing;

        [Header("Rim walls built in play, matching the other level walls")]
        [SerializeField] private float wallHeight = 22f;
        [SerializeField] private float wallThickness = 0.8f;
        [SerializeField] private float wallCentreY = 9f;

        [Tooltip("How long to wait for the other scenes before leaving the gap closed.")]
        [SerializeField] private float waitSeconds = 15f;

        private const string VillageScene = "BrookmillVillage";
        private const string WestScene = "BrookmillWest";
        private const string RuinsScene = "AutumnRuins";
        private const string RingScene = "RingRoute";
        private const string AddOnScene = "StillmereLake";

        private const string NorthRimPath = "West Loop Boundaries/North Rim";
        private const string RingBranchPath = "Ring Route Add-On/West Trail";
        private const string RingRimWall = "West Rim West 1";

        // Ring route pieces inside this box (village-local) stand in the lake's entry and are hidden.
        private static readonly Rect EntryClearing = Rect.MinMaxRect(-31.6f, 33.4f, -24.5f, 47f);

        private static readonly Vector3 VillageTerrainPosition = new Vector3(-27f, -4f, -24f);

        private static bool requested;

        public static bool IsOpen { get; private set; }
        public static Vector3 Offset { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLoader()
        {
            requested = false;
            IsOpen = false;
            Offset = Vector3.zero;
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
            if (!content)
                yield break;

            // Wait a frame so ShrinePassage has finished moving the village into place.
            yield return null;

            float deadline = Time.time + waitSeconds;
            Transform villageTerrain = null;
            while (!villageTerrain && Time.time < deadline)
            {
                Scene village = SceneManager.GetSceneByName(VillageScene);
                villageTerrain = village.isLoaded ? FindRoot(village, "Brookmill Terrain") : null;
                if (!villageTerrain)
                    yield return null;
            }

            if (!villageTerrain)
            {
                Debug.LogWarning("Stillmere Lake: Brookmill's terrain was not found, so the lake stays hidden.", this);
                yield break;
            }

            while (!IsLoaded(WestScene) && Time.time < deadline)
                yield return null;

            // The ruins ground lies under the lake's east strip, so join to it when it is coming.
            if (Application.CanStreamedLevelBeLoaded(RuinsScene))
            {
                while (!IsLoaded(RuinsScene) && Time.time < deadline)
                    yield return null;
            }

            // The loop add-ons move their scene, and swap the village ground, a frame after it wakes.
            yield return null;
            yield return null;

            Offset = villageTerrain.position - VillageTerrainPosition;
            content.position += Offset;
            content.gameObject.SetActive(true);
            Physics.SyncTransforms();

            JoinGround();

            if (!IsLoaded(WestScene))
            {
                Debug.LogWarning("Stillmere Lake: the West loop is not loaded, so the way in stays closed.", this);
                yield break;
            }

            yield return OpenEntry();
        }

        // Re-joins the lake ground to the neighbours as they were actually placed. The builder
        // already joined it to their saved ground, so this normally changes next to nothing.
        private void JoinGround()
        {
            if (!lakeTerrain || !lakeTerrain.terrainData)
                return;

            var neighbours = new List<StillmereGround.Neighbour>();
            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                if (terrain == lakeTerrain || !terrain.terrainData)
                    continue;
                neighbours.Add(new StillmereGround.Neighbour(terrain.terrainData, terrain.GetPosition() - Offset));
            }

            float[,] wanted = StillmereGround.ToNormalised(StillmereGround.BuildHeights(neighbours));
            TerrainData current = lakeTerrain.terrainData;
            int res = current.heightmapResolution;
            if (wanted.GetLength(0) != res)
                return;

            float[,] have = current.GetHeights(0, 0, res, res);
            float worst = 0f;
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                    worst = Mathf.Max(worst, Mathf.Abs(have[z, x] - wanted[z, x]));

            float worstMetres = worst * current.size.y;
            if (worstMetres < 0.03f)
                return;

            // Remember how high each standing piece is above the ground, then swap in a copy of the
            // ground so the saved terrain file is never changed.
            var pieces = new List<(Transform piece, float aboveGround)>();
            foreach (Transform group in groundDressing)
            {
                if (!group)
                    continue;
                foreach (Transform piece in group)
                    pieces.Add((piece, piece.position.y - lakeTerrain.SampleHeight(piece.position) - lakeTerrain.GetPosition().y));
            }

            TerrainData copy = Instantiate(current);
            copy.name = current.name + " (joined)";
            copy.SetHeights(0, 0, wanted);
            lakeTerrain.terrainData = copy;
            if (lakeTerrain.TryGetComponent(out TerrainCollider collider))
                collider.terrainData = copy;

            foreach ((Transform piece, float aboveGround) in pieces)
            {
                Vector3 p = piece.position;
                p.y = lakeTerrain.SampleHeight(p) + lakeTerrain.GetPosition().y + aboveGround;
                piece.position = p;
            }

            Physics.SyncTransforms();
            Debug.Log($"Stillmere Lake: re-joined the lake ground to its neighbours (largest change {worstMetres:0.00} m).", this);
        }

        private IEnumerator OpenEntry()
        {
            GameObject northRim = FindPath(WestScene, NorthRimPath);
            if (!northRim)
            {
                Debug.LogWarning($"Stillmere Lake: {WestScene} has no '{NorthRimPath}', so the way in stays closed.", this);
                yield break;
            }

            // If the ring route is in the game, wait for its West Trail so its rim wall can be
            // replaced too. It builds that trail as soon as the West loop and the ruins are in.
            Transform ringBranch = null;
            if (Application.CanStreamedLevelBeLoaded(RingScene))
            {
                float deadline = Time.time + waitSeconds;
                while (!ringBranch && Time.time < deadline)
                {
                    GameObject found = FindPath(RingScene, RingBranchPath);
                    ringBranch = found ? found.transform : null;
                    if (!ringBranch)
                        yield return null;
                }
            }

            var rim = new GameObject("Stillmere Rim Walls");
            rim.transform.SetParent(content, false);
            rim.transform.position = Vector3.zero;

            Transform ringWall = ringBranch ? ringBranch.Find(RingRimWall) : null;
            if (ringBranch && !ringWall)
            {
                Debug.LogWarning($"Stillmere Lake: the ring route has no '{RingRimWall}', so the way in stays closed.", this);
                Destroy(rim);
                yield break;
            }

            float eastEnd = ringWall ? -24f : StillmereLayout.RimEastEndX;
            AddWall(rim.transform, "Rim West of Lake Path", new Vector2(StillmereLayout.RimWestEndX, StillmereLayout.RimZ), new Vector2(StillmereLayout.GapWestX, StillmereLayout.RimZ));
            AddWall(rim.transform, "Rim East of Lake Path", new Vector2(StillmereLayout.GapEastX, StillmereLayout.RimZ), new Vector2(eastEnd, StillmereLayout.RimZ));
            Physics.SyncTransforms();

            // Walls first, openings last, so the player never finds a gap with nothing behind it.
            northRim.SetActive(false);
            if (ringWall)
            {
                ringWall.gameObject.SetActive(false);
                foreach (Transform piece in ringBranch)
                {
                    Vector3 local = piece.position - Offset;
                    if (piece != ringWall && piece.GetComponent<BoxCollider>() == null && EntryClearing.Contains(new Vector2(local.x, local.z)))
                        piece.gameObject.SetActive(false);
                }
            }

            Physics.SyncTransforms();
            IsOpen = true;
        }

        private void AddWall(Transform parent, string wallName, Vector2 a, Vector2 b)
        {
            Vector2 along = b - a;
            if (along.sqrMagnitude < 0.0001f)
                return;

            var wall = new GameObject(wallName);
            wall.transform.SetParent(parent, false);
            Vector2 middle = (a + b) * 0.5f;
            wall.transform.position = new Vector3(middle.x, wallCentreY, middle.y) + Offset;
            wall.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg, 0f);
            var box = wall.AddComponent<BoxCollider>();
            box.size = new Vector3(wallThickness, wallHeight, along.magnitude + wallThickness);
        }

        private static bool IsLoaded(string sceneName)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            return scene.IsValid() && scene.isLoaded;
        }

        private static GameObject FindPath(string sceneName, string path)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.isLoaded || string.IsNullOrEmpty(path))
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
        // Outline of the tile, lake, island, dock and entry gap beside an unmoved village.
        private void OnDrawGizmos()
        {
            if (Application.isPlaying)
                return;

            Vector3 t = StillmereLayout.TilePosition;
            Vector3 s = StillmereLayout.TileSize;
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireCube(new Vector3(t.x + s.x * 0.5f, StillmereLayout.WaterLevel, t.z + s.z * 0.5f), new Vector3(s.x, 0.1f, s.z));

            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= 64; i++)
            {
                Vector2 p = StillmereLayout.ShorePoint(i / 64f * Mathf.PI * 2f);
                Vector3 q = new Vector3(p.x, StillmereLayout.WaterLevel, p.y);
                if (i > 0)
                    Gizmos.DrawLine(prev, q);
                prev = q;
            }

            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.9f);
            Gizmos.DrawLine(new Vector3(StillmereLayout.GapWestX, 4f, StillmereLayout.RimZ), new Vector3(StillmereLayout.GapEastX, 4f, StillmereLayout.RimZ));
        }
#endif
    }
}
