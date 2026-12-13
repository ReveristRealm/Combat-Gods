using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Joins the west loop, the east loop and the ruins road into one ring, without editing the
    /// existing scene files. When Brookmill loads, this loads the RingRoute scene beside it. Each
    /// branch waits until its loop scene and the Autumn Ruins are in place, builds the walls of its
    /// trail, puts its Meadow pack dressing on the ground, and only then switches off the few walls
    /// that stood in the way. If any of those walls is missing, that branch stays closed. Nothing
    /// is deleted. Remove RingRoute from the build scene list and the game plays as before.
    ///
    /// All positions here are village-local: where things are when BrookmillVillage is open on its
    /// own. Open this scene beside an unmoved BrookmillVillage and the gizmos line up with it.
    /// </summary>
    public sealed class RingRouteAddOn : MonoBehaviour
    {
        [Serializable]
        public sealed class WallRun
        {
            public string name;
            [Tooltip("Corner points on the ground, x and z, village-local. One wall per pair.")]
            public Vector2[] points;
            [Tooltip("Plant a line of trees and bushes along this wall so it is never seen.")]
            public bool plant = true;
            [Tooltip("No wall here: the player can walk through. The planting stays.")]
            public bool open;
        }

        [Serializable]
        public sealed class Opening
        {
            public string scene;
            [Tooltip("Root object name, then child names, separated by '/'.")]
            public string path;
        }

        [Serializable]
        public sealed class Dressing
        {
            public GameObject prefab;
            [Tooltip("x and z, village-local. The height is found from the ground.")]
            public Vector2 position;
            public float yaw;
            public float scale = 1f;
        }

        [Serializable]
        public sealed class Branch
        {
            public string name;
            [Tooltip("The loop scene this trail starts from.")]
            public string loopScene;
            [Tooltip("Existing walls switched off once this branch's own walls are in place.")]
            public Opening[] openings;
            public WallRun[] walls;
            public Dressing[] dressing;
        }

        [SerializeField] private Branch[] branches;

        [Header("Wall shape, matching the other level walls")]
        [SerializeField] private float wallHeight = 22f;
        [SerializeField] private float wallThickness = 0.8f;
        [SerializeField] private float wallCentreY = 9f;

        [Header("Tree line along the trail walls")]
        [SerializeField] private GameObject[] edgeTrees;
        [SerializeField] private GameObject[] edgeBushes;
        [Tooltip("Metres between planted pieces along each wall. Trees and bushes take turns.")]
        [SerializeField] private float edgeSpacing = 2.6f;
        [Tooltip("Random shift along the wall, in metres. Pieces stay on the wall line so the trail keeps its width.")]
        [SerializeField] private float edgeJitter = 0.5f;
        [SerializeField] private Vector2 edgeScaleRange = new Vector2(0.85f, 1.15f);
        [SerializeField] private int edgeSeed = 23;

        [Tooltip("How long to wait for the other scenes before leaving a branch closed.")]
        [SerializeField] private float waitSeconds = 15f;

        private const string VillageScene = "BrookmillVillage";
        private const string RuinsScene = "AutumnRuins";
        private const string AddOnScene = "RingRoute";

        // Where the village terrain sits when Brookmill has not been moved.
        private static readonly Vector3 VillageTerrainPosition = new Vector3(-27f, -4f, -24f);

        private static bool requested;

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

            Transform terrain = null;
            float deadline = Time.time + waitSeconds;
            while (!terrain && Time.time < deadline)
            {
                Scene village = SceneManager.GetSceneByName(VillageScene);
                terrain = village.isLoaded ? FindRoot(village, "Brookmill Terrain") : null;
                if (!terrain)
                    yield return null;
            }

            if (!terrain)
            {
                Debug.LogWarning("Ring route: Brookmill's terrain was not found, so the loops stay closed.", this);
                yield break;
            }

            Vector3 offset = terrain.position - VillageTerrainPosition;
            if (branches == null)
                yield break;

            foreach (Branch branch in branches)
                StartCoroutine(OpenWhenReady(branch, offset));
        }

        private IEnumerator OpenWhenReady(Branch branch, Vector3 offset)
        {
            float deadline = Time.time + waitSeconds;
            while (!(IsLoaded(branch.loopScene) && IsLoaded(RuinsScene)) && Time.time < deadline)
                yield return null;

            if (!IsLoaded(branch.loopScene) || !IsLoaded(RuinsScene))
            {
                Debug.LogWarning($"Ring route: {branch.name} stays closed because {branch.loopScene} or {RuinsScene} is not loaded.", this);
                yield break;
            }

            // The loop add-ons move their scene a frame after it wakes. Give them time to finish.
            yield return null;
            yield return null;

            var blockers = new GameObject[branch.openings?.Length ?? 0];
            for (int i = 0; i < blockers.Length; i++)
            {
                Opening opening = branch.openings[i];
                blockers[i] = FindPath(opening.scene, opening.path);
                if (!blockers[i])
                {
                    Debug.LogWarning($"Ring route: {opening.scene} has no '{opening.path}', so {branch.name} stays closed.", this);
                    yield break;
                }
            }

            var root = new GameObject(branch.name);
            root.transform.SetParent(transform, false);
            BuildWalls(branch, root.transform, offset);
            Physics.SyncTransforms();
            PlaceDressing(branch, root.transform, offset);
            PlantEdges(branch, root.transform, offset);

            // Walls first, openings last, so the player can never find a gap with no trail behind it.
            foreach (GameObject blocker in blockers)
                blocker.SetActive(false);

            Physics.SyncTransforms();
        }

        private void BuildWalls(Branch branch, Transform parent, Vector3 offset)
        {
            if (branch.walls == null)
                return;

            foreach (WallRun run in branch.walls)
            {
                if (run.points == null || run.open)
                    continue;

                for (int i = 1; i < run.points.Length; i++)
                {
                    Vector2 a = run.points[i - 1];
                    Vector2 b = run.points[i];
                    Vector2 along = b - a;
                    if (along.sqrMagnitude < 0.0001f)
                        continue;

                    var wall = new GameObject($"{run.name} {i}");
                    wall.transform.SetParent(parent, false);
                    Vector2 middle = (a + b) * 0.5f;
                    wall.transform.position = new Vector3(middle.x, wallCentreY, middle.y) + offset;
                    wall.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg, 0f);

                    // A little longer than the run, so neighbouring pieces overlap at the corners.
                    var box = wall.AddComponent<BoxCollider>();
                    box.size = new Vector3(wallThickness, wallHeight, along.magnitude + wallThickness);
                }
            }
        }

        private void PlaceDressing(Branch branch, Transform parent, Vector3 offset)
        {
            if (branch.dressing == null)
                return;

            foreach (Dressing item in branch.dressing)
            {
                if (!item.prefab)
                    continue;

                Vector3 spot = new Vector3(item.position.x, 0f, item.position.y) + offset;
                if (!TryFindGround(spot, out float groundY))
                {
                    Debug.LogWarning($"Ring route: no ground under {item.prefab.name} at {item.position}, so it was left out.", this);
                    continue;
                }

                spot.y = groundY;
                GameObject placed = Instantiate(item.prefab, spot, Quaternion.Euler(0f, item.yaw, 0f), parent);
                placed.transform.localScale = item.prefab.transform.localScale * item.scale;
            }
        }

        // Trees and bushes take turns along each planted wall, so the wall itself is never seen.
        private void PlantEdges(Branch branch, Transform parent, Vector3 offset)
        {
            if (branch.walls == null || ((edgeTrees == null || edgeTrees.Length == 0) && (edgeBushes == null || edgeBushes.Length == 0)))
                return;

            var random = new System.Random(edgeSeed + (branch.name?.Length ?? 0));
            int count = 0;
            foreach (WallRun run in branch.walls)
            {
                if (!run.plant || run.points == null)
                    continue;

                for (int i = 1; i < run.points.Length; i++)
                {
                    Vector2 a = run.points[i - 1];
                    Vector2 b = run.points[i];
                    float length = Vector2.Distance(a, b);
                    if (length < 0.01f)
                        continue;

                    Vector2 along = (b - a) / length;
                    for (float d = 0f; d < length; d += Mathf.Max(0.5f, edgeSpacing))
                    {
                        GameObject[] pool = count % 2 == 0 ? edgeTrees : edgeBushes;
                        count++;
                        if (pool == null || pool.Length == 0)
                            pool = count % 2 == 0 ? edgeBushes : edgeTrees;

                        GameObject prefab = pool[random.Next(pool.Length)];
                        if (!prefab)
                            continue;

                        float shift = ((float)random.NextDouble() * 2f - 1f) * edgeJitter;
                        Vector2 at = a + along * Mathf.Clamp(d + shift, 0f, length);
                        Vector3 spot = new Vector3(at.x, 0f, at.y) + offset;
                        if (!TryFindGround(spot, out float groundY))
                            continue;

                        spot.y = groundY;
                        float yaw = (float)random.NextDouble() * 360f;
                        float scale = Mathf.Lerp(edgeScaleRange.x, edgeScaleRange.y, (float)random.NextDouble());
                        GameObject placed = Instantiate(prefab, spot, Quaternion.Euler(0f, yaw, 0f), parent);
                        placed.transform.localScale = prefab.transform.localScale * scale;
                    }
                }
            }
        }

        // Only terrain counts as ground, so trees, rocks and walls are never stood on.
        private static bool TryFindGround(Vector3 spot, out float groundY)
        {
            groundY = 0f;
            float best = float.NegativeInfinity;
            RaycastHit[] hits = Physics.RaycastAll(spot + Vector3.up * 200f, Vector3.down, 400f, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider is TerrainCollider && hit.point.y > best)
                    best = hit.point.y;
            }

            if (float.IsNegativeInfinity(best))
                return false;

            groundY = best;
            return true;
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
        // Draws the planned walls and dressing spots where they land beside an unmoved village.
        private void OnDrawGizmos()
        {
            if (Application.isPlaying || branches == null)
                return;

            foreach (Branch branch in branches)
            {
                if (branch.walls != null)
                {
                    Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.9f);
                    foreach (WallRun run in branch.walls)
                    {
                        if (run.points == null)
                            continue;

                        for (int i = 1; i < run.points.Length; i++)
                        {
                            Vector3 a = new Vector3(run.points[i - 1].x, 4f, run.points[i - 1].y);
                            Vector3 b = new Vector3(run.points[i].x, 4f, run.points[i].y);
                            Gizmos.DrawLine(a, b);
                            Gizmos.DrawLine(a + Vector3.up * 4f, b + Vector3.up * 4f);
                        }
                    }
                }

                if (branch.dressing != null)
                {
                    Gizmos.color = new Color(0.3f, 0.8f, 0.3f, 0.9f);
                    foreach (Dressing item in branch.dressing)
                        Gizmos.DrawWireSphere(new Vector3(item.position.x, 4f, item.position.y), 0.6f);
                }
            }
        }
#endif
    }
}
