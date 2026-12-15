using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>Places Oblivion inside the summit after the mountain has loaded and moved.</summary>
    public sealed class OblivionSummitSpawner : MonoBehaviour
    {
        Scene destination;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "StagcrownHeights") return;
            var host = new GameObject("Oblivion Summit Placer");
            SceneManager.MoveGameObjectToScene(host, scene);
            host.AddComponent<OblivionSummitSpawner>().destination = scene;
        }

        IEnumerator Start()
        {
            // Uses real time so the opening / pause screen cannot prevent placement.
            yield return new WaitForSecondsRealtime(3.5f);
            for (int attempt = 0; attempt < 10; attempt++)
            {
                if (!destination.IsValid() || !destination.isLoaded || PlayerWeapons.HasOblivion) break;
                foreach (var stand in FindObjectsByType<WeaponStand>())
                    if (stand.WeaponKind == PlayerWeapons.Weapon.Oblivion)
                    { Destroy(gameObject); yield break; }

                var statue = Find("Stag Statue");
                var bell = Find("Stagcrown Day Bell");
                var summit = Find("Stagcrown Summit");
                var prefab = Resources.Load<WeaponStand>("OblivionStand");
                if (statue && bell && summit && prefab && TryGround((statue.position + bell.position) * .5f, out var at))
                {
                    var pickup = Instantiate(prefab, at, Quaternion.identity);
                    pickup.name = "OblivionStand (Summit)";
                    SceneManager.MoveGameObjectToScene(pickup.gameObject, destination);
                    pickup.transform.SetParent(summit, true);
                    var marker = MiniMapMarker.Ensure(pickup.gameObject, MiniMapMarker.Kind.Custom, pinToEdge: false);
                    typeof(MiniMapMarker).GetField("customColor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                        ?.SetValue(marker, new Color(.75f, .45f, 1f));
                    Destroy(gameObject);
                    yield break;
                }
                yield return new WaitForSecondsRealtime(.5f);
            }
            if (!PlayerWeapons.HasOblivion && destination.IsValid() && destination.isLoaded)
                Debug.LogWarning("Oblivion: no clear summit ground found between the Stag Statue and Day Bell.");
            Destroy(gameObject);
        }

        Transform Find(string objectName)
        {
            foreach (var root in destination.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == objectName) return t;
            return null;
        }

        bool TryGround(Vector3 center, out Vector3 point)
        {
            // Stay inside the summit plateau, away from its chest monster and treasure.
            foreach (var offset in new[] { new Vector3(0,0,-2.5f), new Vector3(2,0,-2), new Vector3(-2,0,-2), Vector3.zero })
            {
                if (!Physics.Raycast(center + offset + Vector3.up * 3f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!(hit.collider is TerrainCollider) || hit.collider.gameObject.scene != destination || hit.normal.y < .9f) continue;
                bool clear = true;
                foreach (var c in Physics.OverlapCapsule(hit.point + Vector3.up * .5f, hit.point + Vector3.up * 2f, .45f, ~0, QueryTriggerInteraction.Ignore))
                    if (c != hit.collider && !c.GetComponentInParent<ExplorerPlayer>()) { clear = false; break; }
                if (!clear) continue;
                point = hit.point;
                return true;
            }
            point = default;
            return false;
        }
    }
}
