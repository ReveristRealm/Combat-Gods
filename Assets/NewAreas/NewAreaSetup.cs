using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Sets up the new areas at run time, without editing any scene file:
    /// - places the four walk-around mini games (Herb Run at the Village Well, Bell Echo beside
    ///   Mossgate's Shrine Bell, Stag Trial near the Stagcrown Day Bell, Follow the Fox along the
    ///   Stillmere shore path), each on open, flat ground on the near side of any wall;
    /// - shows a name banner with a one-line description the first time the player walks onto
    ///   Stillmere Lake, Stagcrown Heights or Frostveil Pass (and again after a minute away).
    /// Each game is parented into the scene of its anchor, so it goes away with that scene and is
    /// placed again when the scene comes back (Play Again). Remove this file and nothing else changes.
    /// </summary>
    public sealed class NewAreaSetup : MonoBehaviour
    {
        private const float CheckInterval = 0.5f;
        private const float BannerSeconds = 6f;
        private const float BannerRepeatSeconds = 60f;

        private static NewAreaSetup instance;

        private HerbRun herbRun;
        private BellEcho bellEcho;
        private StagTrial stagTrial;
        private FollowTheFox followTheFox;

        private ExplorerPlayer player;
        private float nextCheck;
        private string currentArea;
        private readonly Dictionary<string, float> bannerShownAt = new Dictionary<string, float>();

        private struct Area
        {
            public string Title, Description;
            public string[] Terrains;
        }

        private static readonly Area[] Areas =
        {
            new Area
            {
                Title = "Stillmere Lake",
                Description = "A quiet lake north-west of Brookmill. Fish from the dock, follow the fox wisp along the shore, and ring the island bell at night for the Fox's blessing.",
                Terrains = new[] { "Stillmere Terrain" },
            },
            new Area
            {
                Title = "Stagcrown Heights",
                Description = "A guarded hill north-east of Brookmill. Climb past the guards, ring the Day Bell at the summit to light the beacon, and take the Stag Trial.",
                Terrains = new[] { "Stagcrown Hill", "Stagcrown Skirt" },
            },
            new Area
            {
                Title = "Frostveil Pass",
                Description = "A snowy climb behind the ruins' Stone Door, open once the Corrupted Knight falls. Reach the Winter Gate and ring the Winter Bell.",
                Terrains = new[] { "Frostveil Terrain" },
            },
        };

        // Runs on every entry into Play Mode, also when the project skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance)
                return;
            var host = new GameObject("New Area Setup");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<NewAreaSetup>();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck)
                return;
            nextCheck = Time.unscaledTime + CheckInterval;

            if (!herbRun) herbRun = PlaceHerbRun();
            if (!bellEcho) bellEcho = PlaceBellEcho();
            if (!stagTrial) stagTrial = PlaceStagTrial();
            if (!followTheFox) followTheFox = PlaceFollowTheFox();

            UpdateBanner();
        }

        // ---------------------------------------------------------------- mini games

        private static HerbRun PlaceHerbRun()
        {
            GameObject well = FindActive("BrookmillVillage", "Village Well");
            if (!well || !FindOpenSpot(well.transform.position, 2.5f, 6f, 1.0f, out Vector3 spot))
                return null;

            GameObject root = NewRoot("Herb Run", well.scene, spot, well.transform.position);
            AddStone(root.transform, new Color(0.55f, 1f, 0.45f));
            var game = AddGame<HerbRun>(root);
            return game;
        }

        private static BellEcho PlaceBellEcho()
        {
            GameObject shrineBell = FindActive("MossgateShrine", "Shrine Bell");
            if (!shrineBell || !shrineBell.GetComponent<ShrineBell>())
                return null;
            if (!FindOpenSpot(shrineBell.transform.position, 6f, 20f, 4.5f, out Vector3 spot))
                return null;

            GameObject root = NewRoot("Bell Echo", shrineBell.scene, spot, shrineBell.transform.position);
            AddStone(root.transform, new Color(1f, 0.75f, 0.3f));

            const int count = 4;
            var bells = new ShrineBell[count];
            for (int i = 0; i < count; i++)
            {
                float angle = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 at = spot + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 3.6f;
                at = GroundAt(at, spot.y);
                GameObject copy = Instantiate(shrineBell, at, Quaternion.LookRotation(spot - at, Vector3.up), root.transform);
                copy.name = "Rite Bell " + (i + 1);
                copy.transform.localScale = shrineBell.transform.lossyScale * 0.7f;
                bells[i] = copy.GetComponent<ShrineBell>();
            }

            return AddGame<BellEcho>(root, game => SetField(game, "bells", bells));
        }

        private static StagTrial PlaceStagTrial()
        {
            GameObject dayBell = FindActive("StagcrownHeights", "Stagcrown Day Bell");
            Breakable template = FindTemplateBreakable();
            if (!dayBell || !template)
                return null;
            if (!FindOpenSpot(dayBell.transform.position, 6f, 40f, 4f, out Vector3 spot, requireNavMesh: true))
                return null;

            GameObject root = NewRoot("Stag Trial", dayBell.scene, spot, dayBell.transform.position);
            AddStone(root.transform, new Color(1f, 0.8f, 0.25f));

            // Target slots in a ring around the post.
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f * Mathf.Deg2Rad;
                float radius = i % 2 == 0 ? 2.5f : 3.8f;
                Vector3 at = GroundAt(spot + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius, spot.y);
                var slot = new GameObject("Slot " + (i + 1)).transform;
                slot.SetParent(root.transform, false);
                slot.position = at;
                slot.rotation = Quaternion.LookRotation(spot - at, Vector3.up);
            }

            // An inactive holder keeps the template out of the world; copies of an active child of
            // an inactive parent come out active, which is what Stag Trial expects.
            var holder = new GameObject("Target Template");
            holder.transform.SetParent(root.transform, false);
            holder.SetActive(false);
            Breakable target = Instantiate(template, holder.transform);
            target.name = "Trial Target";
            target.gameObject.SetActive(true);

            return AddGame<StagTrial>(root, game => SetField(game, "targetPrefab", target));
        }

        private static FollowTheFox PlaceFollowTheFox()
        {
            Terrain lake = FindTerrain("Stillmere Terrain");
            if (!lake || !lake.gameObject.activeInHierarchy)
                return null;

            // The layout is stored village-local; the add-on moves the whole lake by one offset.
            Vector3 offset = lake.transform.position - StillmereLayout.TilePosition;
            Vector2[] shore = StillmereLayout.ShorePath;
            Vector3 start = GroundAt(new Vector3(shore[0].x, 20f, shore[0].y) + offset, StillmereLayout.MeadowHeight + offset.y);

            GameObject root = NewRoot("Follow the Fox", lake.gameObject.scene, start, start + Vector3.forward);
            AddStone(root.transform, new Color(1f, 0.6f, 0.25f));
            for (int i = 1; i < shore.Length; i++)
            {
                var waypoint = new GameObject("Waypoint " + i).transform;
                waypoint.SetParent(root.transform, false);
                waypoint.position = GroundAt(new Vector3(shore[i].x, 20f, shore[i].y) + offset, StillmereLayout.MeadowHeight + offset.y);
            }

            return AddGame<FollowTheFox>(root);
        }

        // ---------------------------------------------------------------- banners

        private void UpdateBanner()
        {
            if (!player || !player.isActiveAndEnabled)
                player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player)
                return;

            string area = AreaAt(player.transform.position, out string description);
            if (area == currentArea)
                return;
            currentArea = area;
            if (area == null)
                return;

            if (bannerShownAt.TryGetValue(area, out float shownAt) && Time.unscaledTime - shownAt < BannerRepeatSeconds)
                return;
            bannerShownAt[area] = Time.unscaledTime;
            InteractPrompt.ShowMessage($"<b>{area}</b>\n{description}", BannerSeconds);
        }

        private static string AreaAt(Vector3 position, out string description)
        {
            description = null;
            foreach (Area area in Areas)
                foreach (string terrainName in area.Terrains)
                {
                    Terrain t = FindTerrain(terrainName);
                    if (!t || !t.gameObject.activeInHierarchy || !t.terrainData)
                        continue;
                    Vector3 min = t.transform.position;
                    Vector3 size = t.terrainData.size;
                    if (position.x >= min.x && position.x <= min.x + size.x && position.z >= min.z && position.z <= min.z + size.z)
                    {
                        description = area.Description;
                        return area.Title;
                    }
                }
            return null;
        }

        // ---------------------------------------------------------------- helpers

        private static T AddGame<T>(GameObject root, System.Action<T> configure = null) where T : MiniGameZone
        {
            // Added while switched off so Awake runs after the fields are set.
            root.SetActive(false);
            T game = root.AddComponent<T>();
            SetField(game, "useRange", 2f);
            configure?.Invoke(game);
            root.SetActive(true);

            MiniMapMarker marker = MiniMapMarker.Ensure(root, MiniMapMarker.Kind.Custom, pinToEdge: false);
            SetField(marker, "customColor", new Color(0.95f, 0.55f, 0.95f)); // pink: a mini game
            return game;
        }

        private static GameObject NewRoot(string name, Scene scene, Vector3 at, Vector3 faceTowards)
        {
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = at;
            Vector3 look = faceTowards - at;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                root.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
            return root;
        }

        /// <summary>A small marker stone with a coloured glow, so the start point can be found.</summary>
        private static void AddStone(Transform parent, Color glow)
        {
            GameObject stone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stone.name = "Start Stone";
            stone.transform.SetParent(parent, false);
            stone.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            stone.transform.localScale = new Vector3(0.7f, 0.45f, 0.7f);
            var renderer = stone.GetComponent<Renderer>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit)
            {
                var material = new Material(lit);
                material.SetColor("_BaseColor", new Color(0.46f, 0.44f, 0.4f));
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", glow * 0.25f);
                renderer.sharedMaterial = material;
            }

            var light = new GameObject("Start Glow").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            light.type = LightType.Point;
            light.color = glow;
            light.range = 4f;
            light.intensity = 2f;
        }

        private static GameObject FindActive(string sceneName, string objectName)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid() || !scene.isLoaded)
                return null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (!root.activeInHierarchy)
                    continue;
                if (root.name == objectName)
                    return root;
                foreach (Transform t in root.GetComponentsInChildren<Transform>())
                    if (t.name == objectName)
                        return t.gameObject;
            }
            return null;
        }

        internal static Terrain FindTerrain(string name)
        {
            foreach (Terrain t in Terrain.activeTerrains)
                if (t && t.name == name)
                    return t;
            return null;
        }

        private static Breakable FindTemplateBreakable()
        {
            foreach (Breakable b in FindObjectsByType<Breakable>(FindObjectsSortMode.None))
                if (b && !b.IsBroken && b.GetComponentInChildren<Renderer>())
                    return b;
            return null;
        }

        internal static Vector3 GroundAt(Vector3 at, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(at.x, at.y + 15f, at.z), Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider is TerrainCollider)
                return hit.point;
            foreach (Terrain t in Terrain.activeTerrains)
            {
                Vector3 min = t.transform.position;
                Vector3 size = t.terrainData.size;
                if (at.x >= min.x && at.x <= min.x + size.x && at.z >= min.z && at.z <= min.z + size.z)
                    return new Vector3(at.x, t.SampleHeight(at) + min.y, at.z);
            }
            return new Vector3(at.x, fallbackY, at.z);
        }

        /// <summary>
        /// Flat open terrain between minRadius and maxRadius from near, with clearRadius of free
        /// space, and a clear line from near (so it is not behind an invisible wall).
        /// </summary>
        internal static bool FindOpenSpot(Vector3 near, float minRadius, float maxRadius, float clearRadius, out Vector3 spot, bool requireNavMesh = false)
        {
            spot = near;
            // Where the anchor stands on a NavMesh, the spot must be reachable on foot from it.
            bool useNav = UnityEngine.AI.NavMesh.SamplePosition(near, out UnityEngine.AI.NavMeshHit anchorNav, 4f, UnityEngine.AI.NavMesh.AllAreas);
            if (requireNavMesh && !useNav)
                return false;
            var path = new UnityEngine.AI.NavMeshPath();
            var blockers = new Collider[24];
            for (float radius = minRadius; radius <= maxRadius; radius += 1.5f)
                for (int step = 0; step < 16; step++)
                {
                    float angle = step * 22.5f * Mathf.Deg2Rad;
                    Vector3 probe = near + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    if (!Physics.Raycast(probe + Vector3.up * 12f, Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore))
                        continue;
                    if (!(hit.collider is TerrainCollider) || hit.normal.y < 0.94f)
                        continue;

                    // Flat across the whole patch.
                    bool flat = true;
                    for (int k = 0; k < 8 && flat; k++)
                    {
                        float a = k * 45f * Mathf.Deg2Rad;
                        Vector3 edge = hit.point + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * clearRadius;
                        if (!Physics.Raycast(edge + Vector3.up * 6f, Vector3.down, out RaycastHit e, 12f, ~0, QueryTriggerInteraction.Ignore)
                            || !(e.collider is TerrainCollider) || Mathf.Abs(e.point.y - hit.point.y) > 0.8f)
                            flat = false;
                    }
                    if (!flat)
                        continue;

                    int count = Physics.OverlapCapsuleNonAlloc(hit.point + Vector3.up * (clearRadius + 0.3f), hit.point + Vector3.up * (clearRadius + 1.5f),
                        clearRadius, blockers, ~0, QueryTriggerInteraction.Ignore);
                    bool clear = true;
                    for (int i = 0; i < count && clear; i++)
                        if (!(blockers[i] is TerrainCollider) && !blockers[i].GetComponentInParent<ExplorerPlayer>())
                            clear = false;
                    if (!clear)
                        continue;

                    // Same side of any wall as the anchor.
                    Vector3 from = near + Vector3.up * 1.2f;
                    Vector3 to = hit.point + Vector3.up * 1.2f;
                    if (Physics.Linecast(from, to, out RaycastHit block, ~0, QueryTriggerInteraction.Ignore)
                        && !(block.collider is TerrainCollider) && !IsPartOfAnchor(near, block.collider))
                        continue;

                    if (useNav)
                    {
                        if (!UnityEngine.AI.NavMesh.SamplePosition(hit.point, out UnityEngine.AI.NavMeshHit spotNav, 1.5f, UnityEngine.AI.NavMesh.AllAreas))
                            continue;
                        if (!UnityEngine.AI.NavMesh.CalculatePath(anchorNav.position, spotNav.position, UnityEngine.AI.NavMesh.AllAreas, path)
                            || path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete)
                            continue;
                    }

                    spot = hit.point;
                    return true;
                }
            return false;
        }

        // The anchor's own colliders (a bell frame, the well) may sit on the line; anything
        // within 2 m of the anchor counts as part of it.
        private static bool IsPartOfAnchor(Vector3 anchor, Collider hit)
        {
            return (hit.ClosestPoint(anchor) - anchor).sqrMagnitude < 4f;
        }

        private static void SetField(object target, string name, object value)
        {
            for (System.Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field == null)
                    continue;
                field.SetValue(target, value);
                return;
            }
            Debug.LogWarning($"New Area Setup: no field '{name}' on {target.GetType().Name}.");
        }
    }
}
