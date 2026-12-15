using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// What Stillmere Lake and Frostveil Pass need to play like the other areas, made at run time:
    /// - Stillmere (a calm area, no fights): a fishing spot at the end of the dock, three healing herbs
    ///   along the shore path and a supply box by the landing.
    /// - Frostveil (the last climb): a NavMesh for the pass, three enemies on the way up (a slime, a lich
    ///   and a rock golem in front of the Winter Gate), three herbs and a supply box by the Winter Bell.
    /// Herbs and boxes are copies of the East loop's own, so they heal and refill the same way.
    /// Loaded from Resources/NewAreaExtras (which holds the enemy prefabs). Delete both to remove it.
    /// </summary>
    public sealed class NewAreaExtras : MonoBehaviour
    {
        [SerializeField] private GameObject slime, lich, golem;

        private static NewAreaExtras instance;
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

            Terrain lake = NewAreaSetup.FindTerrain("Stillmere Terrain");
            if (lake && lake.gameObject.activeInHierarchy && !Find(lake.gameObject.scene.name, "Stillmere Extras"))
                BuildStillmere(lake, herb.gameObject, box.gameObject);

            Terrain pass = NewAreaSetup.FindTerrain("Frostveil Terrain");
            if (pass && pass.gameObject.activeInHierarchy && !Find(pass.gameObject.scene.name, "Frostveil Extras"))
                BuildFrostveil(pass, herb.gameObject, box.gameObject);
        }

        // ---------------------------------------------------------------- Stillmere

        private static void BuildStillmere(Terrain lake, GameObject herb, GameObject box)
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
        }

        // ---------------------------------------------------------------- Frostveil

        private void BuildFrostveil(Terrain pass, GameObject herb, GameObject box)
        {
            Scene scene = pass.gameObject.scene;
            var root = NewRoot("Frostveil Extras", scene);
            Vector3 offset = pass.transform.position - FrostveilLayoutOrigin;

            // Walkable ground for enemies, over the whole pass.
            Vector3 size = pass.terrainData.size;
            var surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = pass.transform.position + new Vector3(size.x * 0.5f, size.y * 0.5f, size.z * 0.5f) - root.transform.position;
            surface.size = size + new Vector3(0f, 10f, 0f);
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            Spawn(slime, LayoutPoint(offset, 0f, 122f), root.transform, "Frostveil Slime");
            Spawn(lich, LayoutPoint(offset, 0f, 165f), root.transform, "Frostveil Lich");
            Spawn(golem, LayoutPoint(offset, 0f, 200f), root.transform, "Frostveil Gate Golem");

            foreach (Vector2 at in new[] { new Vector2(2.5f, 110f), new Vector2(-2.5f, 150f), new Vector2(2.5f, 185f) })
                if (OnNavMesh(LayoutPoint(offset, at.x, at.y), out Vector3 p))
                    Copy(herb, p + Vector3.up * 0.2f, root.transform, "Healing Herb (Frostveil)");

            if (OnNavMesh(LayoutPoint(offset, 3.5f, 214f), out Vector3 boxAt))
                Copy(box, boxAt, root.transform, "Supply Box (Winter Bell)");
        }

        private static Vector3 LayoutPoint(Vector3 offset, float x, float z)
        {
            return NewAreaSetup.GroundAt(new Vector3(x, 40f, z) + offset, offset.y);
        }

        private static void Spawn(GameObject prefab, Vector3 around, Transform parent, string name)
        {
            if (!prefab || !OnNavMesh(around, out Vector3 at))
                return;
            GameObject enemy = Instantiate(prefab, at, Quaternion.Euler(0f, 180f, 0f));
            enemy.name = name;
            SceneManager.MoveGameObjectToScene(enemy, parent.gameObject.scene);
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
