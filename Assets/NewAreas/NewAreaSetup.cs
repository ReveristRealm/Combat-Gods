using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Shows a name banner with a one-line description the first time the player walks onto
    /// Stillmere Lake, Stagcrown Heights or Frostveil Pass (and again after a minute away).
    /// Also holds the ground helpers NewAreaExtras uses. Runs at play time; no scene file changes.
    /// </summary>
    public sealed class NewAreaSetup : MonoBehaviour
    {
        private const float CheckInterval = 0.5f;
        private const float BannerSeconds = 6f;
        private const float BannerRepeatSeconds = 60f;

        private static NewAreaSetup instance;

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
                Description = "A quiet lake north-west of Brookmill. Fish from the dock and ring the island bell at night for the Fox's blessing.",
                Terrains = new[] { "Stillmere Terrain" },
            },
            new Area
            {
                Title = "Stagcrown Heights",
                Description = "A guarded hill north-east of Brookmill. Climb past the guards, and ring the Day Bell at the summit to light the beacon.",
                Terrains = new[] { "Stagcrown Hill", "Stagcrown Skirt" },
            },
            new Area
            {
                Title = "Frostveil Pass",
                Description = "A snowy climb behind the ruins' Stone Door, open once the ruins' guardian falls. Fight your way up to the arena at the Winter Gate.",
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

            UpdateBanner();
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

            // The first visit is told by the story card (MossgateStory), so the banner would only repeat it.
            if (!bannerShownAt.TryGetValue(area, out float shownAt))
            {
                bannerShownAt[area] = Time.unscaledTime;
                return;
            }
            if (Time.unscaledTime - shownAt < BannerRepeatSeconds)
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

        internal static Terrain FindTerrain(string name)
        {
            foreach (Terrain t in Terrain.activeTerrains)
                if (t && t.name == name)
                    return t;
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

    }
}
