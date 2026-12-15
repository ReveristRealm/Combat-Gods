using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Joins the Stillmere ground tile to the ground around it, so there is no step or gap where
    /// the West loop, the village and the Autumn Ruins meet the lake. The editor builder uses this
    /// with the neighbours' terrain files, and the add-on runs it again in play with the terrains
    /// as they were actually placed.
    /// </summary>
    public static class StillmereGround
    {
        /// <summary>A neighbouring terrain, placed in village-local space.</summary>
        public readonly struct Neighbour
        {
            public readonly TerrainData data;
            public readonly Vector3 position;

            public Neighbour(TerrainData data, Vector3 position)
            {
                this.data = data;
                this.position = position;
            }

            public bool Covers(float x, float z, float margin = 0f)
            {
                Vector3 size = data.size;
                return x >= position.x - margin && x <= position.x + size.x + margin
                    && z >= position.z - margin && z <= position.z + size.z + margin;
            }

            public float Height(float x, float z)
            {
                Vector3 size = data.size;
                float u = Mathf.Clamp01((x - position.x) / size.x);
                float v = Mathf.Clamp01((z - position.z) / size.z);
                return data.GetInterpolatedHeight(u, v) + position.y;
            }
        }

        public const float BlendBand = 6f;
        public const float OverlapLift = 0.12f;
        // How far past a neighbour's side its edge height is still carried, fading out.
        private const float EdgeReach = 5f;

        /// <summary>
        /// Height (world y, village-local) of whatever neighbour ground lies at this spot, or
        /// NaN if none does. The lake tile itself is never in the list.
        /// </summary>
        public static float NeighbourHeight(List<Neighbour> neighbours, float x, float z)
        {
            float best = float.NaN;
            foreach (Neighbour n in neighbours)
            {
                // Only ground the tile really lies over, not a neighbour that merely touches its edge.
                if (!n.Covers(x, z, -0.3f))
                    continue;
                float h = n.Height(x, z);
                if (float.IsNaN(best) || h > best)
                    best = h;
            }

            return best;
        }

        // The neighbour height along an edge, carried a little past the neighbour's end so corners
        // fade instead of stepping. weight is 1 on the neighbour, falling to 0 EdgeReach beyond it.
        private static float EdgeTarget(List<Neighbour> neighbours, float x, float z, bool alongX, out float weight)
        {
            weight = 0f;
            float result = float.NaN;
            foreach (Neighbour n in neighbours)
            {
                Vector3 size = n.data.size;
                float min = alongX ? n.position.x : n.position.z;
                float max = min + (alongX ? size.x : size.z);
                float along = alongX ? x : z;
                float outside = along < min ? min - along : along > max ? along - max : 0f;
                if (outside > EdgeReach)
                    continue;

                // The cross coordinate must be on the neighbour too (within a sliver).
                float cross = alongX ? z : x;
                float crossMin = alongX ? n.position.z : n.position.x;
                float crossMax = crossMin + (alongX ? size.z : size.x);
                if (cross < crossMin || cross > crossMax)
                    continue;

                float clamped = Mathf.Clamp(along, min + 0.01f, max - 0.01f);
                float h = alongX ? n.Height(clamped, z) : n.Height(x, clamped);
                float w = 1f - Mathf.SmoothStep(0f, 1f, outside / EdgeReach);
                if (w > weight)
                {
                    weight = w;
                    result = h;
                }
            }

            return result;
        }

        /// <summary>
        /// Fills heights[z, x] (world y, village-local) for the lake tile from the design, joined
        /// to the neighbours along the south and east edges and kept just above any neighbour
        /// ground the tile overlaps.
        /// </summary>
        public static float[,] BuildHeights(List<Neighbour> neighbours)
        {
            int res = StillmereLayout.HeightmapResolution;
            Vector3 tile = StillmereLayout.TilePosition;
            Vector3 size = StillmereLayout.TileSize;
            float southZ = tile.z;
            float eastX = tile.x + size.x;

            var heights = new float[res, res];
            for (int zi = 0; zi < res; zi++)
            {
                float z = tile.z + size.z * zi / (res - 1);
                for (int xi = 0; xi < res; xi++)
                {
                    float x = tile.x + size.x * xi / (res - 1);
                    float h = StillmereLayout.DesignHeight(new Vector2(x, z));

                    float southBlend = 1f - Mathf.SmoothStep(0f, 1f, (z - southZ) / BlendBand);
                    if (southBlend > 0f)
                    {
                        float target = EdgeTarget(neighbours, x, southZ - 0.02f, true, out float w);
                        if (!float.IsNaN(target))
                            h = Mathf.Lerp(h, target, southBlend * w);
                    }

                    float eastBlend = 1f - Mathf.SmoothStep(0f, 1f, (eastX - x) / BlendBand);
                    if (eastBlend > 0f)
                    {
                        float target = EdgeTarget(neighbours, eastX + 0.02f, z, false, out float w);
                        if (!float.IsNaN(target))
                            h = Mathf.Lerp(h, target, eastBlend * w);
                    }

                    float under = NeighbourHeight(neighbours, x, z);
                    if (!float.IsNaN(under))
                        h = Mathf.Max(h, under + OverlapLift);

                    heights[zi, xi] = h;
                }
            }

            return heights;
        }

        /// <summary>World heights to the 0..1 values a TerrainData stores.</summary>
        public static float[,] ToNormalised(float[,] heights)
        {
            int res = heights.GetLength(0);
            var result = new float[res, res];
            float baseY = StillmereLayout.TilePosition.y;
            float sizeY = StillmereLayout.TileSize.y;
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                    result[z, x] = Mathf.Clamp01((heights[z, x] - baseY) / sizeY);
            return result;
        }
    }
}
