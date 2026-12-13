using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Gives an arena gate or grille a carving NavMeshObstacle that matches its bars, so enemies can't
    /// walk through it while it is shut. Enemies move on the NavMesh, which ignores ordinary colliders,
    /// and the grilles were switched off when the NavMesh was baked, so without this the doorway stays open
    /// to them. The obstacle lives on the gate, so it appears and disappears as the gate opens and closes.
    /// </summary>
    public static class GateNavBlocker
    {
        private const float MinThickness = 0.8f;

        /// <summary>Adds a box obstacle sized to the gate's colliders (or meshes). Safe to call more than once.</summary>
        public static NavMeshObstacle AddTo(GameObject gate, bool useMeshesIfNoColliders = true)
        {
            if (!gate) return null;
            if (gate.TryGetComponent(out NavMeshObstacle existing)) return existing;
            if (!TryLocalBounds(gate.transform, useMeshesIfNoColliders, out Bounds local)) return null;

            Vector3 size = local.size;
            // Thin bars still need a solid slab of carved NavMesh in front of and behind them.
            if (size.x < size.z) size.x = Mathf.Max(size.x, MinThickness);
            else size.z = Mathf.Max(size.z, MinThickness);
            size.y = Mathf.Max(size.y, 2f);

            NavMeshObstacle obstacle = gate.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = local.center;
            obstacle.size = size;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            return obstacle;
        }

        // Works on switched-off gates too, where Collider.bounds would be empty.
        private static bool TryLocalBounds(Transform root, bool useMeshes, out Bounds bounds)
        {
            bounds = default;
            bool any = false;

            foreach (BoxCollider box in root.GetComponentsInChildren<BoxCollider>(true))
            {
                if (box.isTrigger) continue;
                Encapsulate(root, box.transform, new Bounds(box.center, box.size), ref bounds, ref any);
            }

            if (!any && useMeshes)
            {
                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh)
                        Encapsulate(root, mf.transform, mf.sharedMesh.bounds, ref bounds, ref any);
            }
            return any;
        }

        private static void Encapsulate(Transform root, Transform part, Bounds partBounds, ref Bounds bounds, ref bool any)
        {
            Vector3 c = partBounds.center, e = partBounds.extents;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                Vector3 inRoot = root.InverseTransformPoint(part.TransformPoint(corner));
                if (!any) { bounds = new Bounds(inRoot, Vector3.zero); any = true; }
                else bounds.Encapsulate(inRoot);
            }
        }
    }
}
