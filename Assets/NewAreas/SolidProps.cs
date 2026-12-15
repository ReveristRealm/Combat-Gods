using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Makes solid scenery solid. Many pack props (trees, rocks, statues, columns, fences, huts) were placed
    /// without colliders, so the player and enemies walked through them once the invisible walls opened.
    /// When a scene appears, every such prop with no collider gets one: a trunk capsule for trees, a mesh
    /// collider in the exact shape for rocks, cliffs and mountains (their pack models are imported readable
    /// for this), and a box fitted to the mesh for everything else, plus a carving NavMeshObstacle so
    /// enemies path around it. Rocks and mountains that came with a low-detail (LOD1/LOD2) mesh collider get
    /// their full-detail mesh instead, so their visible cliffs can't be walked into.
    /// Grass, flowers, bushes, reeds and other soft plants stay walk-through, and so do arches (their opening
    /// must stay open). Runs at play time; no scene or prefab changes. Delete this file to undo it.
    /// </summary>
    public sealed class SolidProps : MonoBehaviour
    {
        private static readonly string[] Solid =
        {
            "tree", "pine", "birch", "oak", "fir", "rock", "boulder", "stone", "cliff", "mountain", "house", "hut", "build",
            "fence", "wall", "barrel", "crate", "log", "stump", "pillar", "column", "statue", "ruin", "tower",
            "mill", "cart", "door",
        };

        private static readonly string[] Soft =
        {
            "grass", "flower", "bush", "fern", "reed", "lily", "plant", "mushroom", "leaf", "leaves", "clover",
            "petal", "weed", "pebble", "firefl", "particle", "vfx", "water", "decal", "moss", "shrub", "ivy",
            "vine", "snowflake", "cloud", "sky", "arch", "bridge", "dock", "stair", "floor", "path", "plank", "road",
            "tile", "rug", "banner", "flag",
        };

        private static SolidProps instance;
        private readonly HashSet<Object> done = new HashSet<Object>();
        private float nextScan;

        /// <summary>How many props got a collider this run (for checks).</summary>
        public static int Added { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance)
                return;
            Added = 0;
            Upgraded = 0;
            var host = new GameObject("Solid Props");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<SolidProps>();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScan)
                return;
            nextScan = Time.unscaledTime + 1f;

            foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!renderer || !renderer.enabled)
                    continue;
                // One prop = its LOD group, or the renderer itself when it has none.
                LODGroup group = renderer.GetComponentInParent<LODGroup>();
                Object key = group ? group : renderer;
                if (done.Contains(key))
                    continue;
                done.Add(key);

                Transform root = group ? group.transform : renderer.transform;
                if (group)
                    UpgradeRockCollider(group);
                if (!IsSolid(root) || HasCollider(root))
                    continue;
                if (root.GetComponentInParent<NavMeshAgent>() || root.GetComponentInParent<Rigidbody>() || root.GetComponentInParent<ExplorerPlayer>())
                    continue;

                MeshFilter mesh = BestMesh(group, renderer);
                if (!mesh || !mesh.sharedMesh)
                    continue;
                Bounds world = mesh.GetComponent<Renderer>().bounds;
                if (world.size.y < 0.8f || Mathf.Max(world.size.x, world.size.z) < 0.5f)
                    continue;

                // Judge by the model itself: a LOD group can be a container ("Meadow Swap") holding
                // trees and rocks alike, and its own name says nothing about them.
                Transform model = mesh.transform;
                AddCollider(mesh, world, IsTree(model) || IsTree(root), IsRock(model) || IsRock(root));
                Added++;
            }
        }

        private static bool IsSolid(Transform root)
        {
            string chain = "";
            for (Transform p = root; p && chain.Length < 200; p = p.parent)
                chain += p.name.ToLowerInvariant() + "/";
            foreach (string soft in Soft)
                if (chain.Contains(soft))
                    return false;
            string own = root.name.ToLowerInvariant() + "/" + (root.parent ? root.parent.name.ToLowerInvariant() : "");
            foreach (string solid in Solid)
                if (own.Contains(solid))
                    return true;
            return false;
        }

        private static bool IsTree(Transform root)
        {
            string n = (root.name + "/" + (root.TryGetComponent(out MeshFilter f) && f.sharedMesh ? f.sharedMesh.name : "")).ToLowerInvariant();
            if (n.Contains("rock") || n.Contains("stone")) return false;
            return n.Contains("tree") || n.Contains("pine") || n.Contains("birch") || n.Contains("oak") || n.Contains("fir");
        }

        /// <summary>Swap each low-detail mesh collider in a LOD group for the matching LOD0 mesh it stands in for.</summary>
        private static void UpgradeRockCollider(LODGroup group)
        {
            LOD[] lods = group.GetLODs();
            if (lods.Length == 0) return;
            var full = new Dictionary<string, Mesh>();
            foreach (Renderer r in lods[0].renderers)
                if (r && r.TryGetComponent(out MeshFilter f) && f.sharedMesh && f.sharedMesh.isReadable)
                    full[f.sharedMesh.name] = f.sharedMesh;
            if (full.Count == 0) return;
            foreach (MeshCollider collider in group.GetComponentsInChildren<MeshCollider>())
            {
                Mesh current = collider.sharedMesh;
                if (!current || collider.convex) continue;
                int mark = current.name.LastIndexOf("_LOD");
                if (mark < 0 || current.name.EndsWith("_LOD0")) continue;
                if (full.TryGetValue(current.name.Substring(0, mark) + "_LOD0", out Mesh better))
                {
                    collider.sharedMesh = better;
                    Upgraded++;
                }
            }
        }

        /// <summary>How many low-detail rock and mountain colliders were swapped for full detail.</summary>
        public static int Upgraded { get; private set; }

        private static bool IsRock(Transform root)
        {
            string n = (root.name + "/" + (root.TryGetComponent(out MeshFilter f) && f.sharedMesh ? f.sharedMesh.name : "")).ToLowerInvariant();
            if (n.Contains("tree")) return false;
            return n.Contains("rock") || n.Contains("boulder") || n.Contains("cliff") || n.Contains("mountain") || n.Contains("stone");
        }

        private static bool HasCollider(Transform root)
        {
            foreach (Collider c in root.GetComponentsInChildren<Collider>())
                if (c.enabled && !c.isTrigger)
                    return true;
            foreach (Collider c in root.GetComponentsInParent<Collider>())
                if (c.enabled && !c.isTrigger)
                    return true;
            return false;
        }

        private static MeshFilter BestMesh(LODGroup group, MeshRenderer fallback)
        {
            if (group)
            {
                LOD[] lods = group.GetLODs();
                if (lods.Length > 0)
                    foreach (Renderer r in lods[0].renderers)
                        if (r && r.TryGetComponent(out MeshFilter f) && f.sharedMesh)
                            return f;
            }
            return fallback.GetComponent<MeshFilter>();
        }

        private static void AddCollider(MeshFilter mesh, Bounds world, bool tree, bool rock)
        {
            GameObject go = mesh.gameObject;
            Bounds local = mesh.sharedMesh.bounds;
            Vector3 scale = go.transform.lossyScale;

            if (rock && mesh.sharedMesh.isReadable)
            {
                // The rock's own shape, so the player can neither walk into it nor bump into empty air.
                var shape = go.AddComponent<MeshCollider>();
                shape.sharedMesh = mesh.sharedMesh;
                AddObstacle(go, NavMeshObstacleShape.Box, local.center, local.size * 0.9f);
            }
            else if (tree)
            {
                // Just the trunk: thin, from the ground up through the lower canopy.
                var capsule = go.AddComponent<CapsuleCollider>();
                float footprint = Mathf.Min(world.size.x, world.size.z);
                float radiusWorld = Mathf.Clamp(footprint * 0.06f, 0.25f, 0.7f);
                float heightWorld = world.size.y * 0.7f;
                float sx = Mathf.Max(0.0001f, Mathf.Abs(scale.x)), sy = Mathf.Max(0.0001f, Mathf.Abs(scale.y));
                capsule.direction = 1;
                capsule.radius = radiusWorld / sx;
                capsule.height = heightWorld / sy;
                Vector3 baseWorld = new Vector3(go.transform.position.x, world.min.y, go.transform.position.z);
                Vector3 centreWorld = baseWorld + Vector3.up * heightWorld * 0.5f;
                capsule.center = go.transform.InverseTransformPoint(centreWorld);
                AddObstacle(go, NavMeshObstacleShape.Capsule, capsule.center, new Vector3(capsule.radius, capsule.height, capsule.radius));
            }
            else
            {
                // Rocks and props: the mesh's box, slightly inset so the player can get close.
                // (A mesh collider would follow the shape better, but most pack meshes are not readable in a build.)
                var box = go.AddComponent<BoxCollider>();
                box.center = local.center;
                box.size = new Vector3(local.size.x * 0.9f, local.size.y, local.size.z * 0.9f);
                AddObstacle(go, NavMeshObstacleShape.Box, box.center, box.size);
            }
        }

        private static void AddObstacle(GameObject go, NavMeshObstacleShape shape, Vector3 centre, Vector3 size)
        {
            if (go.GetComponent<NavMeshObstacle>())
                return;
            var obstacle = go.AddComponent<NavMeshObstacle>();
            obstacle.shape = shape;
            obstacle.center = centre;
            if (shape == NavMeshObstacleShape.Capsule)
            {
                obstacle.radius = size.x;
                obstacle.height = size.y;
            }
            else
            {
                obstacle.size = size;
            }
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
        }
    }
}
