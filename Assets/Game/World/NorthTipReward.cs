using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// A small optional reward at the north tip of the east loop: a Rock Golem guards a supply box and a few
    /// healing herbs, and a campfire marks the place. Everything is created at run time next to copies of
    /// things already in the east loop, so no scene file changes. Delete this file to remove it.
    /// </summary>
    public sealed class NorthTipReward : MonoBehaviour
    {
        const string Area = "BrookmillEast";
        static readonly Vector3 GolemSpot = new Vector3(51f, 7f, 133f);
        static readonly Vector3 CampSpot = new Vector3(52f, 7f, 129f);
        static readonly Vector3 BoxSpot = new Vector3(55.5f, 7f, 135.5f);
        static readonly Vector3[] HerbSpots = { new Vector3(54f, 7f, 136.5f), new Vector3(56.5f, 7f, 133.5f), new Vector3(57f, 7f, 136.5f) };

        [SerializeField] private GameObject golem;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != Area) return;
            var prefab = Resources.Load<NorthTipReward>("NorthTipReward");
            if (prefab) Instantiate(prefab).StartCoroutine(prefab.Place(scene));
        }

        private IEnumerator Place(Scene scene)
        {
            for (int i = 0; i < 40; i++) yield return null; // the scene is moved into place just after it loads

            var box = FindIn(scene, "Supply Box (East Bell Hollow)");
            var herb = FindIn(scene, "Healing Herb East 1");
            var fire = FindIn(scene, "Lookout Campfire");

            if (golem && OnGround(GolemSpot, out var golemAt))
            {
                var look = Quaternion.LookRotation(new Vector3(0f, 0f, -1f));
                var guard = Instantiate(golem, golemAt, look);
                guard.name = "North Tip Rock Golem";
                SceneManager.MoveGameObjectToScene(guard, scene);
            }
            if (box && OnGround(BoxSpot, out var boxAt))
            {
                var copy = Instantiate(box, boxAt, box.transform.rotation);
                copy.name = "Supply Box (North Tip)";
                SceneManager.MoveGameObjectToScene(copy, scene);
            }
            if (herb)
                foreach (var spot in HerbSpots)
                    if (OnGround(spot, out var herbAt))
                    {
                        var copy = Instantiate(herb, herbAt + Vector3.up * 0.2f, Quaternion.identity);
                        copy.name = "Healing Herb (North Tip)";
                        SceneManager.MoveGameObjectToScene(copy, scene);
                    }
            if (fire && OnGround(CampSpot, out var campAt)) PlaceCampfire(fire, campAt, scene);
            Destroy(gameObject);
        }

        // The campfire is a loose set of stones and logs. Copy each piece to the same spot relative to the fire's
        // middle, under a new parent, so the copy does not depend on where the original group sits.
        private static void PlaceCampfire(GameObject source, Vector3 target, Scene scene)
        {
            var centre = Vector3.zero;
            int stones = 0;
            foreach (Transform child in source.transform)
                if (child.name == "Fire Stone") { centre += child.position; stones++; }
            if (stones == 0) return;
            centre /= stones;

            var camp = new GameObject("Guardian Campfire");
            SceneManager.MoveGameObjectToScene(camp, scene);
            camp.transform.position = target;
            foreach (Transform child in source.transform)
            {
                var piece = Instantiate(child.gameObject, target + (child.position - centre), child.rotation, camp.transform);
                piece.name = child.name;
                foreach (var light in piece.GetComponentsInChildren<Light>(true))
                {
                    light.range = 22f;     // a glow you can see from across the loop
                    light.intensity *= 2f;
                }
            }

            var marker = MiniMapMarker.Ensure(camp, MiniMapMarker.Kind.Custom, pinToEdge: false);
            if (marker)
                typeof(MiniMapMarker).GetField("customColor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    ?.SetValue(marker, new Color(0.85f, 0.15f, 0.12f));
        }

        private static bool OnGround(Vector3 around, out Vector3 point)
        {
            point = around;
            if (!Physics.Raycast(new Vector3(around.x, around.y + 20f, around.z), Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (!NavMesh.SamplePosition(hit.point, out var nav, 2f, NavMesh.AllAreas)) return false;
            point = nav.position;
            return true;
        }

        private static GameObject FindIn(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t.gameObject;
            }
            return null;
        }
    }
}
