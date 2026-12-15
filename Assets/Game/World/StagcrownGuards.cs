using System.Collections;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Gives the Stagcrown hill something to fight for: three enemies along the winding trail and, at the top,
    /// a Chest Monster sitting beside a real supply box and herbs. The hill had no enemy pathing, so a NavMesh
    /// is built for it when it loads. Everything is made at run time; delete this file to remove it.
    /// </summary>
    public sealed class StagcrownGuards : MonoBehaviour
    {
        const string Area = "StagcrownHeights";

        [SerializeField] private GameObject lich, turtle, beholder, chestMonster;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != Area) return;
            var prefab = Resources.Load<StagcrownGuards>("StagcrownGuards");
            if (prefab) Instantiate(prefab).StartCoroutine(prefab.Place(scene));
        }

        private IEnumerator Place(Scene scene)
        {
            // Wait for the hill to be moved into place and the inner walls to be switched off.
            yield return new WaitForSecondsRealtime(3f);

            Transform statue = Find(scene, "Stag Statue"), bell = Find(scene, "Stagcrown Day Bell");
            if (!statue || !bell) { Destroy(gameObject); yield break; }

            // Walkable ground for the hill only: a box around the trail and the summit.
            var summit = (statue.position + bell.position) * 0.5f;
            var navHost = new GameObject("Stagcrown NavMesh");
            SceneManager.MoveGameObjectToScene(navHost, scene);
            navHost.transform.position = new Vector3(summit.x - 10f, summit.y - 10f, summit.z - 14f);
            var surface = navHost.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.size = new Vector3(80f, 50f, 70f);
            surface.center = Vector3.zero;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            // Along the trail: midway between each inner trail wall and its nearest outer wall.
            Spawn(scene, lich, TrailPoint(scene, 6), "Stagcrown Lich");
            Spawn(scene, turtle, TrailPoint(scene, 13), "Stagcrown Turtle");
            Spawn(scene, beholder, TrailPoint(scene, 21), "Stagcrown Beholder");

            // At the top: the chest monster and, just past it, the real treasure.
            var top = summit;
            Spawn(scene, chestMonster, top + new Vector3(0f, 0f, 3f), "Stagcrown Chest Monster");
            var east = SceneManager.GetSceneByName("BrookmillEast");
            var box = Find(east, "Supply Box (East Bell Hollow)");
            var herb = Find(east, "Healing Herb East 1");
            // Any walkable spot a few metres past the chest monster.
            if (box)
                foreach (var offset in new[] { new Vector3(2.5f, 0f, 5.5f), new Vector3(-3f, 0f, 3f), new Vector3(3f, 0f, 1f), new Vector3(0f, 0f, 6f), new Vector3(-2f, 0f, -2f) })
                    if (Ground(top + offset, out var boxAt) && (boxAt - top).sqrMagnitude > 4f)
                    {
                        Copy(box.gameObject, boxAt, scene, "Supply Box (Stagcrown Summit)");
                        break;
                    }
            if (herb)
                foreach (var offset in new[] { new Vector3(-2.5f, 0f, 5f), new Vector3(4.5f, 0f, 3.5f) })
                    if (Ground(top + offset, out var herbAt))
                        Copy(herb.gameObject, herbAt + Vector3.up * 0.2f, scene, "Healing Herb (Stagcrown Summit)");

            Destroy(gameObject);
        }

        private static Vector3 TrailPoint(Scene scene, int index)
        {
            var inner = Find(scene, "Trail Inner " + index);
            if (!inner) return Vector3.positiveInfinity;
            Transform nearest = null;
            float best = float.MaxValue;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Trail Outer"))
                    {
                        float d = (t.position - inner.position).sqrMagnitude;
                        if (d < best) { best = d; nearest = t; }
                    }
            return nearest ? (inner.position + nearest.position) * 0.5f : inner.position;
        }

        private static void Spawn(Scene scene, GameObject prefab, Vector3 around, string name)
        {
            if (!prefab || float.IsInfinity(around.x) || !Ground(around, out var at)) return;
            var enemy = Instantiate(prefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            enemy.name = name;
            SceneManager.MoveGameObjectToScene(enemy, scene);
        }

        private static void Copy(GameObject source, Vector3 at, Scene scene, string name)
        {
            var copy = Instantiate(source, at, source.transform.rotation);
            copy.name = name;
            SceneManager.MoveGameObjectToScene(copy, scene);
        }

        private static bool Ground(Vector3 around, out Vector3 point)
        {
            point = around;
            if (!Physics.Raycast(new Vector3(around.x, around.y + 25f, around.z), Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (!NavMesh.SamplePosition(hit.point, out var nav, 3f, NavMesh.AllAreas)) return false;
            point = nav.position;
            return true;
        }

        private static Transform Find(Scene scene, string name)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t;
            return null;
        }
    }
}
