using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// The shape of Stillmere Lake in one place: where the ground, lake, island, dock, hut, paths
    /// and walls go. The editor builder lays the area out from this, and the add-on uses it at
    /// runtime. All positions are village-local: where things are when BrookmillVillage is open on
    /// its own, the same space the ring route and the loop add-ons use.
    ///
    /// The lake sits north-west of the West loop, up the bank from the Upper Stream. You enter
    /// through a gap in the West loop's North Rim, just west of the ring route's West Trail.
    /// </summary>
    public static class StillmereLayout
    {
        // Ground tile. Its east strip (x -30..-24) lies over the unused west flank of the
        // Autumn Ruins ground and is kept a little above it.
        public static readonly Vector3 TilePosition = new Vector3(-78f, -4f, 38f);
        public static readonly Vector3 TileSize = new Vector3(54f, 24f, 66f);
        public const int HeightmapResolution = 129;
        public const int AlphamapResolution = 128;

        // Water.
        public const float WaterLevel = 3.55f;
        public static readonly Vector2 LakeCentre = new Vector2(-51f, 74f);
        public static readonly Vector2 LakeRadii = new Vector2(15f, 17f);

        // Island with the Fox's night bell, reached by a plank walk from the west shore.
        public static readonly Vector2 IslandCentre = new Vector2(-55f, 79f);
        public const float IslandRadius = 4.4f;
        public const float IslandTop = 4.75f;

        // Meadow ground height around the lake (world y, village-local).
        public const float MeadowHeight = 4.05f;
        public const float LakeBedDepth = 2.7f;

        // Entry through the West loop's North Rim.
        public const float RimZ = 34.3f;
        public const float GapWestX = -31.5f;
        public const float GapEastX = -25.2f;
        public const float RimWestEndX = -55.6f;
        public const float RimEastEndX = -14.6f;

        // Walls, inset from the tile edges so the rim hills and tree lines stand outside them.
        public const float WestWallX = -75.2f;
        public const float NorthWallZ = 101.4f;
        public const float SouthWallZ = 39.2f;

        // The dock leaves the south-east shore heading into the lake. Fishing moves here later.
        public const float DockBearing = 128f;   // compass bearing from the lake centre to the dock's shore end
        public const float DockLength = 9.5f;
        public const float DockWidth = 2.4f;
        public const float DockDeckHeight = WaterLevel + 0.55f;

        // Path centre lines. The ground under them is smoothed and painted as a dirt track.
        public static readonly Vector2[] EntryPath =
        {
            new Vector2(-28.3f, 33.0f),
            new Vector2(-28.3f, 41.0f),
            new Vector2(-30.5f, 47.0f),
            new Vector2(-34.5f, 52.0f),
            new Vector2(-38.0f, 55.5f),
        };

        public static readonly Vector2[] ShorePath =
        {
            new Vector2(-34.5f, 52.0f),
            new Vector2(-44.0f, 53.0f),
            new Vector2(-55.0f, 53.5f),
            new Vector2(-63.5f, 58.0f),
            new Vector2(-68.8f, 66.0f),
            new Vector2(-69.0f, 74.0f),
            new Vector2(-67.4f, 79.0f),
        };

        public const float PathHalfWidth = 1.3f;

        /// <summary>The outline of the lake at a compass bearing, with a gentle wobble.</summary>
        public static float LakeRadiusAt(float angleRadians)
        {
            float c = Mathf.Cos(angleRadians);
            float s = Mathf.Sin(angleRadians);
            float ellipse = 1f / Mathf.Sqrt((c * c) / (LakeRadii.x * LakeRadii.x) + (s * s) / (LakeRadii.y * LakeRadii.y));
            float wobble = 1f + 0.06f * Mathf.Sin(angleRadians * 3f + 0.7f) + 0.035f * Mathf.Sin(angleRadians * 5f + 2.1f);
            return ellipse * wobble;
        }

        /// <summary>0 at the lake centre, 1 on the shore line, above 1 on land.</summary>
        public static float LakeRho(Vector2 xz)
        {
            Vector2 d = xz - LakeCentre;
            if (d.sqrMagnitude < 0.0001f)
                return 0f;
            return d.magnitude / LakeRadiusAt(Mathf.Atan2(d.y, d.x));
        }

        public static Vector2 ShorePoint(float angleRadians)
        {
            return LakeCentre + new Vector2(Mathf.Cos(angleRadians), Mathf.Sin(angleRadians)) * LakeRadiusAt(angleRadians);
        }

        /// <summary>Compass bearing (0 = north, 90 = east) to the maths angle used by the outline.</summary>
        public static float BearingToAngle(float bearingDegrees) => (90f - bearingDegrees) * Mathf.Deg2Rad;

        public static Vector2 DockShoreEnd(out Vector2 intoLake)
        {
            float angle = BearingToAngle(DockBearing);
            Vector2 shore = ShorePoint(angle);
            intoLake = (LakeCentre - shore).normalized;
            return shore - intoLake * 1.6f;
        }

        public static Vector2 DockLakeEnd()
        {
            Vector2 start = DockShoreEnd(out Vector2 into);
            return start + into * DockLength;
        }

        /// <summary>The fishing hut, behind the dock's shore end, facing the water.</summary>
        public static Vector2 HutPosition(out float yaw)
        {
            Vector2 start = DockShoreEnd(out Vector2 into);
            Vector2 side = new Vector2(into.y, -into.x);
            yaw = Mathf.Atan2(into.x, into.y) * Mathf.Rad2Deg;
            return start - into * 4.2f + side * 5.2f;
        }

        // Plank walk from the west shore to the island.
        public static Vector2 IslandWalkShoreEnd => new Vector2(-67.0f, IslandCentre.y);
        public static Vector2 IslandWalkIslandEnd => new Vector2(IslandCentre.x - IslandRadius + 0.8f, IslandCentre.y);

        public static float DistanceToPolyline(Vector2 p, Vector2[] line)
        {
            float best = float.MaxValue;
            for (int i = 1; i < line.Length; i++)
                best = Mathf.Min(best, DistanceToSegment(p, line[i - 1], line[i]));
            return best;
        }

        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
            return Vector2.Distance(p, a + ab * t);
        }

        public static float PathDistance(Vector2 p)
        {
            return Mathf.Min(DistanceToPolyline(p, EntryPath), DistanceToPolyline(p, ShorePath));
        }

        /// <summary>
        /// The designed ground height (world y, village-local) before it is joined to the
        /// neighbouring ground. Rim hills rise along the outer edges that have no neighbour.
        /// </summary>
        public static float DesignHeight(Vector2 p)
        {
            float noise = (Mathf.PerlinNoise(p.x * 0.09f + 11.3f, p.y * 0.09f + 4.7f) - 0.5f) * 0.9f
                        + (Mathf.PerlinNoise(p.x * 0.23f + 2.1f, p.y * 0.23f + 8.9f) - 0.5f) * 0.25f;

            // Flatten noise near paths, the hut and the dock.
            float pathCalm = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PathHalfWidth, PathHalfWidth + 3f, PathDistance(p)));
            Vector2 hut = HutPosition(out _);
            float hutCalm = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.5f, 8f, Vector2.Distance(p, hut)));
            float calm = Mathf.Min(pathCalm, hutCalm);

            float ground = MeadowHeight + noise * calm;

            // Gentle rise to the north so the far shore climbs into woods.
            ground += Mathf.SmoothStep(0f, 1.6f, Mathf.InverseLerp(80f, 100f, p.y));

            // Lake basin.
            float rho = LakeRho(p);
            float shore = WaterLevel + 0.18f;
            if (rho < 1.25f)
            {
                float bed = WaterLevel - LakeBedDepth;
                float inner = Mathf.Lerp(bed, WaterLevel - 0.35f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, rho)));
                if (rho < 1f)
                    ground = Mathf.Min(ground, inner);
                else
                    ground = Mathf.Lerp(shore, ground, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 1.25f, rho)));
            }

            // Island: a low dome with a shelving beach.
            float id = Vector2.Distance(p, IslandCentre) / IslandRadius;
            if (id < 1.5f)
            {
                float dome = Mathf.Lerp(IslandTop, WaterLevel - 0.6f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.5f, id)));
                ground = Mathf.Max(ground, dome);
            }

            // Rim hills on the outer edges (west, north, and the south edge west of the West loop).
            float tileMinX = TilePosition.x;
            float tileMaxZ = TilePosition.z + TileSize.z;
            float west = Mathf.InverseLerp(9f, 0f, p.x - tileMinX);
            float north = Mathf.InverseLerp(8f, 0f, tileMaxZ - p.y);
            float southWest = Mathf.InverseLerp(5f, 0f, p.y - TilePosition.z) * Mathf.InverseLerp(-62f, -66f, p.x);
            float rim = Mathf.Max(west, Mathf.Max(north, southWest));
            float hill = 9f + 3f * Mathf.PerlinNoise(p.x * 0.07f, p.y * 0.07f);
            ground += Mathf.SmoothStep(0f, 1f, rim) * hill;

            return ground;
        }

        /// <summary>Depth below the water, 0 at the shore, 1 at full depth. Used for the water colour.</summary>
        public static float Depth01(float groundY)
        {
            return Mathf.Clamp01((WaterLevel - groundY) / 1.6f);
        }
    }
}
