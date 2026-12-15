using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Lets the player walk anywhere the ground goes.
    /// - Colliders left on props whose model was hidden are switched off too.
    /// - Every invisible wall (a tall, thin collider with nothing drawn) is checked once when it appears:
    ///   if there is any ground on both sides along its whole length (slopes included), it is switched off. Walls at the true
    ///   edge of the world (nothing underneath on one side) stay, and so do arena gates, bridge railings,
    ///   Stillmere's deep-water edges and the wall behind the Stone Door (Frostveil opens that one itself).
    /// - A fall rescue: if the player ever drops below the ground, or falls for several seconds, they are put
    ///   back where they last stood on solid ground.
    /// Runs at play time; no scene file changes. Delete this file to bring every wall back.
    /// </summary>
    public sealed class FreeExploration : MonoBehaviour
    {
        private const float ScanInterval = 1f;
        private const float MaxDrop = 40f;         // only a fall into nothing counts as "no ground"; slopes and drops are fine
        private const float FallSeconds = 4f;      // falling this long means off the world
        private const float BelowGround = 12f;     // this far under every terrain means off the world

        private static readonly string[] KeepNames =
        {
            "Gate", "Grille", "Wing", "Seal", "Railing", "Deep Water", "Edge 23", "Tower Colliders", "Collisions",
            "Statue", "Fox Shrine", "Blocker", "Arena", "Courtyard", "Blockout", "Barrier",
        };

        private static FreeExploration instance;

        private readonly HashSet<Collider> checkedWalls = new HashSet<Collider>();
        private float nextScan;

        private ExplorerPlayer player;
        private Vector3 lastSafe;
        private bool haveSafe;
        private float fallingFor, nextSafeSample;

        /// <summary>Names of the walls switched off this run, for checks and the build log.</summary>
        public static readonly List<string> Opened = new List<string>();
        public static readonly List<string> Kept = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance)
                return;
            Opened.Clear();
            Kept.Clear();
            var host = new GameObject("Free Exploration");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<FreeExploration>();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + ScanInterval;
                ScanWalls();
            }
            WatchFall();
        }

        // ---------------------------------------------------------------- walls

        private void ScanWalls()
        {
            // Props whose model was hidden but whose collider was left on (e.g. Mossgate's Sage Oaks)
            // are invisible obstacles too.
            foreach (MeshRenderer hidden in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (hidden.enabled || !hidden.TryGetComponent(out Collider c) || !c.enabled || c.isTrigger)
                    continue;
                if (hidden.GetComponentInParent<LODGroup>())
                    continue; // LOD levels switch renderers on and off themselves
                if (MustKeep(hidden.transform))
                    continue;
                c.enabled = false;
                Opened.Add(hidden.gameObject.scene.name + "|" + Path(hidden.transform) + " (hidden prop)");
            }

            foreach (Collider wall in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                // Walls that never pass (gates, railings...) are checked once. Walls kept for lack of ground
                // are checked again on later scans: the ground beside them may belong to a scene that loads later.
                if (!wall.enabled || checkedWalls.Contains(wall))
                    continue;
                if (!IsInvisibleWall(wall, out Vector3 along, out Vector3 across, out float length))
                    continue;

                string label = wall.gameObject.scene.name + "|" + Path(wall.transform);
                if (MustKeep(wall.transform))
                {
                    checkedWalls.Add(wall);
                    if (!Kept.Contains(label)) Kept.Add(label);
                    continue;
                }
                if (!GroundOnBothSides(wall, along, across, length))
                {
                    if (!Kept.Contains(label)) Kept.Add(label);
                    continue;
                }
                checkedWalls.Add(wall);
                Kept.Remove(label);
                wall.enabled = false;
                Opened.Add(label);
            }
        }

        private static bool IsInvisibleWall(Collider c, out Vector3 along, out Vector3 across, out float length)
        {
            along = across = Vector3.zero;
            length = 0f;
            if (c.isTrigger || c is TerrainCollider || c is MeshCollider || c.attachedRigidbody)
                return false;
            if (c.GetComponent<Renderer>() || c.GetComponentInParent<UnityEngine.AI.NavMeshAgent>() || c.GetComponentInParent<ExplorerPlayer>())
                return false;
            if (c.bounds.size.y < 2f)
                return false;

            var box = c as BoxCollider;
            if (!box)
                return false;
            Vector3 size = Vector3.Scale(box.size, c.transform.lossyScale);
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            bool xLong = size.x >= size.z;
            float thin = xLong ? size.z : size.x;
            length = xLong ? size.x : size.z;
            if (thin > 2f || length < 1.5f)
                return false;
            along = (xLong ? c.transform.right : c.transform.forward);
            across = (xLong ? c.transform.forward : c.transform.right);
            along.y = across.y = 0f;
            along.Normalize();
            across.Normalize();
            return along.sqrMagnitude > 0.5f && across.sqrMagnitude > 0.5f;
        }

        private static bool MustKeep(Transform t)
        {
            for (Transform p = t; p; p = p.parent)
                foreach (string keep in KeepNames)
                    if (p.name.Contains(keep))
                        return true;
            return false;
        }

        private static bool GroundOnBothSides(Collider wall, Vector3 along, Vector3 across, float length)
        {
            Vector3 centre = wall.bounds.center;
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / 2f));
            for (int i = 0; i <= steps; i++)
            {
                Vector3 onLine = centre + along * Mathf.Lerp(-length * 0.5f, length * 0.5f, i / (float)steps);
                if (!Ground(onLine, wall, float.NegativeInfinity, out float lineY))
                    lineY = wall.bounds.min.y;
                foreach (float side in new[] { -1f, 1f })
                    foreach (float distance in new[] { 2f, 6f })
                        if (!Ground(onLine + across * side * distance, wall, lineY - MaxDrop, out _))
                            return false;
            }
            return true;
        }

        private static bool Ground(Vector3 at, Collider ignore, float lowest, out float y)
        {
            y = float.NegativeInfinity;
            bool found = false;
            Vector3 from = new Vector3(at.x, ignore.bounds.max.y + 20f, at.z);
            foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == ignore || hit.collider.GetComponentInParent<ExplorerPlayer>())
                    continue;
                if (IsWallLike(hit.collider))
                    continue;
                if (!found || hit.point.y > y)
                    y = hit.point.y;
                found = true;
            }
            return found && y >= lowest;
        }

        // Other invisible walls are not ground.
        private static bool IsWallLike(Collider c)
        {
            return !(c is TerrainCollider) && !c.GetComponent<Renderer>() && c is BoxCollider && c.bounds.size.y >= 2f;
        }

        private static string Path(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p; p = p.parent)
                path = p.name + "/" + path;
            return path;
        }

        // ---------------------------------------------------------------- fall rescue

        private void WatchFall()
        {
            if (!player || !player.isActiveAndEnabled)
            {
                player = FindAnyObjectByType<ExplorerPlayer>();
                haveSafe = false;
                fallingFor = 0f;
                if (!player)
                    return;
            }
            if (Time.timeScale <= 0f)
                return;

            Vector3 p = player.transform.position;
            var controller = player.GetComponent<CharacterController>();
            bool grounded = controller ? controller.isGrounded : Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore);

            if (grounded)
            {
                fallingFor = 0f;
                if (Time.time >= nextSafeSample && OverTerrain(p, out float ground) && p.y > ground - 1f)
                {
                    nextSafeSample = Time.time + 0.5f;
                    lastSafe = p;
                    haveSafe = true;
                }
                return;
            }

            fallingFor += Time.deltaTime;
            bool under = OverTerrain(p, out float surface) ? p.y < surface - BelowGround : p.y < LowestTerrain() - BelowGround;
            if (haveSafe && (fallingFor > FallSeconds || under))
            {
                if (controller) controller.enabled = false;
                player.transform.position = lastSafe + Vector3.up * 0.5f;
                if (controller) controller.enabled = true;
                fallingFor = 0f;
                InteractPrompt.ShowMessage("You found the edge of the world. Back to safe ground.", 3f);
            }
        }

        private static bool OverTerrain(Vector3 p, out float height)
        {
            height = float.NegativeInfinity;
            bool found = false;
            foreach (Terrain t in Terrain.activeTerrains)
            {
                if (!t || !t.terrainData)
                    continue;
                Vector3 min = t.transform.position;
                Vector3 size = t.terrainData.size;
                if (p.x < min.x || p.z < min.z || p.x > min.x + size.x || p.z > min.z + size.z)
                    continue;
                height = Mathf.Max(height, t.SampleHeight(p) + min.y);
                found = true;
            }
            return found;
        }

        private static float LowestTerrain()
        {
            float lowest = 0f;
            foreach (Terrain t in Terrain.activeTerrains)
                if (t) lowest = Mathf.Min(lowest, t.transform.position.y);
            return lowest;
        }
    }
}
