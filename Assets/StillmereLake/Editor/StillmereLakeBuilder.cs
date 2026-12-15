using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CombatGods.EditorTools
{
    /// <summary>
    /// Builds Stillmere Lake from StillmereLayout: the ground tile (joined to the West loop, the
    /// village and the Autumn Ruins ground), the lake water, the dock, the fishing hut, the island
    /// with the Fox's night bell, the woods that hide the walls, and the StillmereLake scene that
    /// the add-on loads beside the village. Visuals come from the Meadow and KayKit packs already
    /// in the project, the Shrine Bell and Guardian Fox from Mossgate, and the boat, reeds and
    /// lily pads made for this area in Blender.
    ///
    /// Run it again after changing the layout: it rebuilds the generated files and the scene.
    /// It opens the neighbouring scenes only to read them and closes them again unchanged.
    /// </summary>
    public static class StillmereLakeBuilder
    {
        private const string Root = "Assets/StillmereLake";
        private const string Generated = Root + "/Generated";
        private const string ScenePath = "Assets/Scenes/StillmereLake.unity";
        private const string TerrainPath = Generated + "/Terrain_StillmereLake.asset";
        private const string WaterMeshPath = Generated + "/Stillmere Lake Water.asset";
        private const string WaterMaterialPath = Root + "/Stillmere Water.mat";
        private const string ModelDir = Root + "/Models";

        private const string Meadow = "Assets/ANGRY MESH/Stylized Pack - Meadow Environment";
        private const string KayKit = "Assets/BrookmillVillage/KayKit";
        private const string KayKitAtlas = "Assets/BrookmillVillage/KayKit Village Atlas.mat";

        private static readonly Vector3 RuinsOffset = new Vector3(0f, 0.81f, 38f);
        private const string OpenVillageGround = "Assets/BrookmillWest/Terrain_BrookmillOpenWest.asset";

        private static System.Random random;
        private static float[,] finalHeights;
        private static List<StillmereGround.Neighbour> neighbours;
        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>();

        [MenuItem("Tools/Combat Gods/Build Stillmere Lake")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("Stillmere Lake: leave Play Mode before building.");
                return;
            }

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogError($"Stillmere Lake: save or revert '{SceneManager.GetSceneAt(i).name}' first. The builder only runs with clean scenes.");
                    return;
                }
            }

            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            var opened = new List<Scene>();
            try
            {
                random = new System.Random(4127);
                PrefabCache.Clear();
                Directory.CreateDirectory(Generated);

                neighbours = ReadNeighbours(opened, out GameObject shrineBell, out GameObject foxPedestal);
                finalHeights = StillmereGround.BuildHeights(neighbours);

                TerrainData terrainData = BuildTerrainData();
                Mesh waterMesh = BuildWaterMesh();
                Material waterMaterial = WaterMaterial();

                BuildScene(terrainData, waterMesh, waterMaterial, shrineBell, foxPedestal);
                AddToBuildList();
                Debug.Log("Stillmere Lake: built. Start Play from MossgateShrine to walk there (West loop, north rim).");
            }
            finally
            {
                foreach (Scene scene in opened)
                {
                    if (scene.IsValid() && scene.isLoaded)
                        EditorSceneManager.CloseScene(scene, true);
                }

                if (setup != null && setup.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
                AssetDatabase.SaveAssets();
            }
        }

        // ---------------------------------------------------------------- neighbours

        private static List<StillmereGround.Neighbour> ReadNeighbours(List<Scene> opened, out GameObject shrineBell, out GameObject foxPedestal)
        {
            var list = new List<StillmereGround.Neighbour>();

            Scene west = OpenForReading("Assets/Scenes/BrookmillWest.unity", opened);
            foreach (Terrain t in Terrains(west))
                list.Add(new StillmereGround.Neighbour(t.terrainData, t.transform.position));

            // The West loop swaps the village ground for a copy with a gentler west side.
            Scene village = OpenForReading("Assets/Scenes/BrookmillVillage.unity", opened);
            var openGround = AssetDatabase.LoadAssetAtPath<TerrainData>(OpenVillageGround);
            foreach (Terrain t in Terrains(village))
                list.Add(new StillmereGround.Neighbour(openGround ? openGround : t.terrainData, t.transform.position));

            Scene ruins = OpenForReading("Assets/Scenes/AutumnRuins.unity", opened);
            foreach (Terrain t in Terrains(ruins))
                list.Add(new StillmereGround.Neighbour(t.terrainData, t.transform.position + RuinsOffset));

            Scene mossgate = OpenForReading("Assets/Scenes/MossgateShrine.unity", opened);
            shrineBell = FindInScene(mossgate, "Shrine Bell");
            foxPedestal = FindInScene(mossgate, "Shrine Arena Polish/Guardian Fox Pedestal");
            if (!shrineBell)
                Debug.LogWarning("Stillmere Lake: Mossgate's Shrine Bell was not found; the island gets no bell.");
            if (!foxPedestal)
                Debug.LogWarning("Stillmere Lake: Mossgate's Guardian Fox Pedestal was not found; the island gets no fox.");

            Debug.Log($"Stillmere Lake: joining to {list.Count} neighbouring terrains.");
            return list;
        }

        private static Scene OpenForReading(string path, List<Scene> opened)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            if (scene.IsValid() && scene.isLoaded)
                return scene;

            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            opened.Add(scene);
            return scene;
        }

        private static IEnumerable<Terrain> Terrains(Scene scene)
        {
            return scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Terrain>(true)).Where(t => t.terrainData);
        }

        private static GameObject FindInScene(Scene scene, string path)
        {
            string[] parts = path.Split('/');
            GameObject root = scene.GetRootGameObjects().FirstOrDefault(r => r.name == parts[0]);
            if (!root)
                return null;
            if (parts.Length == 1)
                return root;
            Transform found = root.transform.Find(string.Join("/", parts.Skip(1)));
            return found ? found.gameObject : null;
        }

        // ---------------------------------------------------------------- ground

        private static float GroundY(float x, float z)
        {
            Vector3 t = StillmereLayout.TilePosition;
            Vector3 s = StillmereLayout.TileSize;
            float u = (x - t.x) / s.x;
            float v = (z - t.z) / s.z;
            if (u >= 0f && u <= 1f && v >= 0f && v <= 1f)
            {
                int res = finalHeights.GetLength(0);
                float fx = u * (res - 1);
                float fz = v * (res - 1);
                int x0 = Mathf.Min((int)fx, res - 2);
                int z0 = Mathf.Min((int)fz, res - 2);
                float ax = fx - x0;
                float az = fz - z0;
                float a = Mathf.Lerp(finalHeights[z0, x0], finalHeights[z0, x0 + 1], ax);
                float b = Mathf.Lerp(finalHeights[z0 + 1, x0], finalHeights[z0 + 1, x0 + 1], ax);
                return Mathf.Lerp(a, b, az);
            }

            float h = StillmereGround.NeighbourHeight(neighbours, x, z);
            return float.IsNaN(h) ? StillmereLayout.MeadowHeight : h;
        }

        private static float GroundY(Vector2 p) => GroundY(p.x, p.y);

        private static float Slope(Vector2 p)
        {
            const float e = 0.5f;
            float dx = GroundY(p.x + e, p.y) - GroundY(p.x - e, p.y);
            float dz = GroundY(p.x, p.y + e) - GroundY(p.x, p.y - e);
            return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz) / (2f * e)) * Mathf.Rad2Deg;
        }

        private static TerrainData BuildTerrainData()
        {
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainPath);
            if (!data)
            {
                data = new TerrainData();
                AssetDatabase.CreateAsset(data, TerrainPath);
            }

            data.heightmapResolution = StillmereLayout.HeightmapResolution;
            data.alphamapResolution = StillmereLayout.AlphamapResolution;
            data.baseMapResolution = 256;
            data.size = StillmereLayout.TileSize;
            data.SetHeights(0, 0, StillmereGround.ToNormalised(finalHeights));

            // Ground layers: the West loop's main grass so the join is invisible, then the Meadow
            // pack's dry grass for paths, mud for the shore and cliffs for steep banks.
            var layers = new List<TerrainLayer>();
            TerrainData westData = neighbours.Count > 0 ? neighbours[0].data : null;
            TerrainLayer grass = westData && westData.terrainLayers.Length > 0 ? westData.terrainLayers[0] : null;
            layers.Add(grass ? grass : Layer("ME_Grass_Terrain_Layer"));
            layers.Add(Layer("ME_DryGrass_Terrain_Layer"));
            layers.Add(Layer("ME_Mud_Terrain_Layer"));
            layers.Add(Layer("ME_Cliffs_Terrain_Layer"));
            data.terrainLayers = layers.ToArray();

            int res = data.alphamapResolution;
            var alpha = new float[res, res, 4];
            Vector3 tile = StillmereLayout.TilePosition;
            Vector3 size = StillmereLayout.TileSize;
            for (int zi = 0; zi < res; zi++)
            {
                for (int xi = 0; xi < res; xi++)
                {
                    var p = new Vector2(tile.x + size.x * (xi + 0.5f) / res, tile.z + size.z * (zi + 0.5f) / res);
                    float h = GroundY(p);
                    float path = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StillmereLayout.PathHalfWidth - 0.3f, StillmereLayout.PathHalfWidth + 0.9f, StillmereLayout.PathDistance(p)));
                    float mud = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StillmereLayout.WaterLevel + 0.05f, StillmereLayout.WaterLevel + 0.4f, h));
                    float cliff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(28f, 40f, Slope(p)));
                    float patch = Mathf.PerlinNoise(p.x * 0.15f + 3f, p.y * 0.15f) > 0.68f ? 0.35f : 0f;

                    float wPath = Mathf.Max(path, patch * (1f - mud));
                    float wMud = mud;
                    float wCliff = cliff * (1f - mud);
                    float wGrass = Mathf.Max(0f, 1f - wPath - wMud - wCliff);
                    float sum = wGrass + wPath + wMud + wCliff;
                    alpha[zi, xi, 0] = wGrass / sum;
                    alpha[zi, xi, 1] = wPath / sum;
                    alpha[zi, xi, 2] = wMud / sum;
                    alpha[zi, xi, 3] = wCliff / sum;
                }
            }

            data.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(data);
            return data;
        }

        private static TerrainLayer Layer(string name)
        {
            string guid = AssetDatabase.FindAssets(name + " t:TerrainLayer", new[] { Meadow }).FirstOrDefault();
            return guid == null ? null : AssetDatabase.LoadAssetAtPath<TerrainLayer>(AssetDatabase.GUIDToAssetPath(guid));
        }

        // ---------------------------------------------------------------- water

        private static Mesh BuildWaterMesh()
        {
            const float step = 0.7f;
            Vector2 c = StillmereLayout.LakeCentre;
            float rx = StillmereLayout.LakeRadii.x * 1.25f;
            float rz = StillmereLayout.LakeRadii.y * 1.25f;
            int nx = Mathf.CeilToInt(rx * 2f / step) + 1;
            int nz = Mathf.CeilToInt(rz * 2f / step) + 1;
            float water = StillmereLayout.WaterLevel;

            var vertices = new List<Vector3>();
            var colours = new List<Color>();
            var index = new int[nx, nz];
            var wet = new bool[nx, nz];
            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < nz; j++)
                {
                    float x = c.x - rx + i * step;
                    float z = c.y - rz + j * step;
                    float g = GroundY(x, z);
                    wet[i, j] = g < water + 0.12f;
                    index[i, j] = vertices.Count;
                    vertices.Add(new Vector3(x, water, z));
                    colours.Add(new Color(StillmereLayout.Depth01(g), 0f, 0f, 1f));
                }
            }

            var triangles = new List<int>();
            for (int i = 0; i < nx - 1; i++)
            {
                for (int j = 0; j < nz - 1; j++)
                {
                    if (!(wet[i, j] || wet[i + 1, j] || wet[i, j + 1] || wet[i + 1, j + 1]))
                        continue;
                    int a = index[i, j], b = index[i + 1, j], d = index[i, j + 1], e = index[i + 1, j + 1];
                    triangles.AddRange(new[] { a, d, e, a, e, b });
                }
            }

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(WaterMeshPath);
            if (!mesh)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, WaterMeshPath);
            }

            mesh.Clear();
            mesh.name = "Stillmere Lake Water";
            mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.SetNormals(Enumerable.Repeat(Vector3.up, vertices.Count).ToList());
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Material WaterMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(WaterMaterialPath);
            if (material)
                return material;

            Shader shader = Shader.Find("CombatGods/Stillmere Water");
            if (!shader)
            {
                Debug.LogError("Stillmere Lake: the Stillmere Water shader did not compile; the lake uses Brook Water instead.");
                return AssetDatabase.LoadAssetAtPath<Material>("Assets/BrookmillVillage/Brook Water.mat");
            }

            material = new Material(shader) { name = "Stillmere Water" };
            AssetDatabase.CreateAsset(material, WaterMaterialPath);
            return material;
        }

        // ---------------------------------------------------------------- scene

        private static void BuildScene(TerrainData terrainData, Mesh waterMesh, Material waterMaterial, GameObject shrineBell, GameObject foxPedestal)
        {
            Scene existing = SceneManager.GetSceneByPath(ScenePath);
            if (existing.IsValid() && existing.isLoaded)
                EditorSceneManager.CloseScene(existing, true);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            Scene previousActive = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);

            var addOnObject = new GameObject("Stillmere Lake Add-On");
            var addOn = addOnObject.AddComponent<StillmereLakeAddOn>();

            var content = new GameObject("Stillmere Lake");

            // Ground.
            GameObject terrainObject = Terrain.CreateTerrainGameObject(terrainData);
            terrainObject.name = "Stillmere Terrain";
            terrainObject.transform.SetParent(content.transform, false);
            terrainObject.transform.position = StillmereLayout.TilePosition;
            var terrain = terrainObject.GetComponent<Terrain>();
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 4f;
            terrain.basemapDistance = 120f;
            terrain.treeDistance = 200f;
            terrain.detailObjectDistance = 80f;
            // Nothing here is marked static: the add-on moves the whole area into place in play.

            // Water.
            var water = new GameObject("Lake Water");
            water.transform.SetParent(content.transform, false);
            water.AddComponent<MeshFilter>().sharedMesh = waterMesh;
            var waterRenderer = water.AddComponent<MeshRenderer>();
            waterRenderer.sharedMaterial = waterMaterial;
            waterRenderer.shadowCastingMode = ShadowCastingMode.Off;
            waterRenderer.receiveShadows = true;

            Transform walls = Group(content, "Boundary Walls");
            Transform woods = Group(content, "Woods");
            Transform meadow = Group(content, "Meadow");
            Transform shore = Group(content, "Shore");
            Transform dock = Group(content, "Dock");
            Transform hut = Group(content, "Fishing Hut");
            Transform island = Group(content, "Island");
            Transform night = Group(content, "Night Lights");

            BuildWalls(walls);
            BuildDeepWaterEdges(Group(content, "Deep Water Edges"));
            Transform fishingSpot = BuildDock(dock);
            BuildHut(hut);
            Transform islandWalkShore = BuildIsland(island, shrineBell, foxPedestal);
            PlantWoods(woods);
            DressMeadow(meadow);
            DressShore(shore);
            BuildNight(night, content);

            var landings = new List<Transform>();
            landings.Add(Marker(content, "Landing Dock", StillmereLayout.DockShoreEnd(out _) + new Vector2(0.4f, -1.2f)));
            if (islandWalkShore)
                landings.Add(islandWalkShore);
            landings.Add(Marker(content, "Landing South Shore", new Vector2(-50f, 53.5f)));
            landings.Add(Marker(content, "Landing North Shore", StillmereLayout.ShorePoint(StillmereLayout.BearingToAngle(10f)) + new Vector2(0f, 3f)));
            var rescue = content.AddComponent<LakeRescue>();
            SetArray(rescue, "landings", landings.Cast<Object>().ToArray());

            // Wire the add-on.
            var so = new SerializedObject(addOn);
            so.FindProperty("content").objectReferenceValue = content.transform;
            so.FindProperty("lakeTerrain").objectReferenceValue = terrain;
            SetArray(so, "groundDressing", new Object[] { woods, meadow });
            so.ApplyModifiedPropertiesWithoutUndo();

            // Saved switched off; the add-on moves it beside the village and switches it on.
            Vector3 fishingSpotAt = fishingSpot ? fishingSpot.position : Vector3.zero;
            content.SetActive(false);

            EditorSceneManager.SaveScene(scene, ScenePath);
            if (previousActive.IsValid())
                SceneManager.SetActiveScene(previousActive);
            EditorSceneManager.CloseScene(scene, true);

            Debug.Log($"Stillmere Lake: dock fishing spot at village-local {fishingSpotAt}.");
        }

        private static Transform Group(GameObject parent, string name) => Group(parent.transform, name);

        private static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Transform Marker(GameObject parent, string name, Vector2 at, float lift = 0.1f)
        {
            Transform t = Group(parent, name);
            t.position = new Vector3(at.x, GroundY(at) + lift, at.y);
            return t;
        }

        private static void SetArray(Object target, string property, Object[] values)
        {
            var so = new SerializedObject(target);
            SetArray(so, property, values);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(SerializedObject so, string property, Object[] values)
        {
            SerializedProperty p = so.FindProperty(property);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        // ---------------------------------------------------------------- prefabs

        private static GameObject Prefab(string name)
        {
            if (PrefabCache.TryGetValue(name, out GameObject cached))
                return cached;

            string guid = AssetDatabase.FindAssets(name)
                .FirstOrDefault(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == name
                    && AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)));
            GameObject prefab = guid == null ? null : AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (!prefab)
                Debug.LogWarning($"Stillmere Lake: '{name}' was not found in the project.");
            PrefabCache[name] = prefab;
            return prefab;
        }

        private static GameObject Place(string prefabName, Transform parent, Vector3 position, float yaw, float scale = 1f)
        {
            GameObject prefab = Prefab(prefabName);
            if (!prefab)
                return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = prefab.transform.localScale * scale;
            return go;
        }

        private static bool HasGround(Vector2 p)
        {
            Vector3 t = StillmereLayout.TilePosition;
            Vector3 s = StillmereLayout.TileSize;
            if (p.x >= t.x && p.x <= t.x + s.x && p.y >= t.z && p.y <= t.z + s.z)
                return true;
            return !float.IsNaN(StillmereGround.NeighbourHeight(neighbours, p.x, p.y));
        }

        private static GameObject PlaceOnGround(string prefabName, Transform parent, Vector2 at, float yaw, float scale = 1f, float sink = 0.05f)
        {
            if (!HasGround(at))
                return null;
            return Place(prefabName, parent, new Vector3(at.x, GroundY(at) - sink, at.y), yaw, scale);
        }

        private static GameObject PlaceKayKit(string model, Transform parent, Vector3 position, float yaw, float scale)
        {
            GameObject go = Place(model, parent, position, yaw, scale);
            var atlas = AssetDatabase.LoadAssetAtPath<Material>(KayKitAtlas);
            if (go && atlas)
            {
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials = Enumerable.Repeat(atlas, r.sharedMaterials.Length).ToArray();
            }

            return go;
        }

        private static Bounds LocalBounds(GameObject prefab)
        {
            var temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            temp.transform.position = Vector3.zero;
            temp.transform.rotation = Quaternion.identity;
            var bounds = new Bounds();
            bool first = true;
            foreach (Renderer r in temp.GetComponentsInChildren<Renderer>())
            {
                if (first)
                {
                    bounds = r.bounds;
                    first = false;
                }
                else
                    bounds.Encapsulate(r.bounds);
            }

            Object.DestroyImmediate(temp);
            return bounds;
        }

        private static float Rand(float min, float max) => min + (float)random.NextDouble() * (max - min);

        private static T Pick<T>(IReadOnlyList<T> items) => items[random.Next(items.Count)];

        // ---------------------------------------------------------------- walls

        private static readonly Vector2[][] WallRuns =
        {
            // Corridor west side, then the tile's south, west, north and east sides.
            new[] { new Vector2(StillmereLayout.GapWestX, StillmereLayout.RimZ), new Vector2(StillmereLayout.GapWestX, StillmereLayout.SouthWallZ) },
            new[] { new Vector2(StillmereLayout.GapWestX, StillmereLayout.SouthWallZ), new Vector2(StillmereLayout.WestWallX, StillmereLayout.SouthWallZ) },
            new[] { new Vector2(StillmereLayout.WestWallX, StillmereLayout.SouthWallZ), new Vector2(StillmereLayout.WestWallX, StillmereLayout.NorthWallZ) },
            new[] { new Vector2(StillmereLayout.WestWallX, StillmereLayout.NorthWallZ), new Vector2(StillmereLayout.GapEastX, StillmereLayout.NorthWallZ) },
            new[] { new Vector2(StillmereLayout.GapEastX, StillmereLayout.NorthWallZ), new Vector2(StillmereLayout.GapEastX, StillmereLayout.RimZ) },
        };

        private static void BuildWalls(Transform parent)
        {
            int n = 0;
            foreach (Vector2[] run in WallRuns)
                for (int i = 1; i < run.Length; i++)
                    Wall(parent, $"Lake Wall {++n}", run[i - 1], run[i], 9f, 22f);
        }

        private static void Wall(Transform parent, string name, Vector2 a, Vector2 b, float centreY, float height, float thickness = 0.8f)
        {
            Vector2 along = b - a;
            var wall = new GameObject(name);
            wall.transform.SetParent(parent, false);
            Vector2 middle = (a + b) * 0.5f;
            wall.transform.position = new Vector3(middle.x, centreY, middle.y);
            wall.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg, 0f);
            wall.AddComponent<BoxCollider>().size = new Vector3(thickness, height, along.magnitude + thickness);
        }

        // Invisible edges where the water gets too deep to wade, around the lake and the island.
        // The top sits under the dock and the island walk, so both pass over it.
        private static void BuildDeepWaterEdges(Transform parent)
        {
            float wadeLimit = StillmereLayout.WaterLevel - 0.5f;
            float top = StillmereLayout.WaterLevel + 0.3f;
            float bottom = StillmereLayout.WaterLevel - StillmereLayout.LakeBedDepth - 1f;
            const int sides = 56;

            var lake = new Vector2[sides + 1];
            for (int i = 0; i <= sides; i++)
            {
                float angle = i % sides / (float)sides * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float r = StillmereLayout.LakeRadiusAt(angle);
                // Walk in from the shore until the ground is deeper than wading depth (or the island).
                float d = r;
                for (; d > 0.5f; d -= 0.1f)
                {
                    Vector2 p = StillmereLayout.LakeCentre + dir * d;
                    if (GroundY(p) < wadeLimit || Vector2.Distance(p, StillmereLayout.IslandCentre) < StillmereLayout.IslandRadius * 1.6f)
                        break;
                }

                lake[i] = StillmereLayout.LakeCentre + dir * d;
            }

            var isle = new Vector2[sides + 1];
            for (int i = 0; i <= sides; i++)
            {
                float angle = i % sides / (float)sides * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float d = 0.5f;
                for (; d < StillmereLayout.IslandRadius * 2f; d += 0.1f)
                {
                    if (GroundY(StillmereLayout.IslandCentre + dir * d) < wadeLimit)
                        break;
                }

                isle[i] = StillmereLayout.IslandCentre + dir * d;
            }

            for (int i = 1; i <= sides; i++)
            {
                Wall(parent, $"Lake Deep Edge {i}", lake[i - 1], lake[i], (top + bottom) * 0.5f, top - bottom, 0.5f);
                Wall(parent, $"Island Deep Edge {i}", isle[i - 1], isle[i], (top + bottom) * 0.5f, top - bottom, 0.5f);
            }
        }

        // ---------------------------------------------------------------- dock and walks

        /// <summary>Lays a plank walk from a to b at deck height with log posts and fence rails.</summary>
        private static void PlankWalk(Transform parent, Vector2 a, Vector2 b, float deckTop, float width, bool railEnd)
        {
            Vector2 dir = (b - a).normalized;
            Vector2 side = new Vector2(dir.y, -dir.x);
            float length = Vector2.Distance(a, b);
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;

            // Walkable deck.
            var deck = new GameObject("Deck Collider");
            deck.transform.SetParent(parent, false);
            Vector2 mid = (a + b) * 0.5f;
            deck.transform.position = new Vector3(mid.x, deckTop - 0.15f, mid.y);
            deck.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            deck.AddComponent<BoxCollider>().size = new Vector3(width, 0.3f, length);

            // Rails the player can't fall past.
            foreach (float s in new[] { -1f, 1f })
            {
                Vector2 o = side * (s * (width * 0.5f + 0.1f));
                Wall(parent, s < 0 ? "Rail Collider Left" : "Rail Collider Right", a + o, b + o, deckTop + 0.6f, 1.2f, 0.2f);
            }

            if (railEnd)
                Wall(parent, "Rail Collider End", b + side * (width * 0.5f), b - side * (width * 0.5f), deckTop + 0.6f, 1.2f, 0.2f);

            // Planks across the walk, each scaled to the walk's width and set flush with the deck top.
            GameObject plank = Prefab("P_Plank_01_Summer");
            if (plank)
            {
                Bounds pb = LocalBounds(plank);
                bool longX = pb.size.x >= pb.size.z;
                float plankLong = Mathf.Max(0.1f, longX ? pb.size.x : pb.size.z);
                float plankWide = Mathf.Max(0.12f, longX ? pb.size.z : pb.size.x);
                float k = width / plankLong;
                float plankYaw = yaw + (longX ? 0f : 90f);
                int count = Mathf.Max(1, Mathf.FloorToInt(length / (plankWide * k + 0.03f)));
                for (int i = 0; i < count; i++)
                {
                    Vector2 at = a + dir * ((i + 0.5f) * length / count);
                    GameObject p = Place("P_Plank_01_Summer", parent, Vector3.zero, plankYaw + Rand(-1.5f, 1.5f));
                    if (!p)
                        break;
                    Vector3 s = p.transform.localScale;
                    p.transform.localScale = new Vector3(s.x * k, s.y * Mathf.Max(1f, k * 0.6f), s.z * k);
                    Bounds wb = WorldBounds(p);
                    p.transform.position += new Vector3(at.x - wb.center.x, deckTop - wb.max.y + Rand(-0.015f, 0f), at.y - wb.center.z);
                    foreach (Collider c in p.GetComponentsInChildren<Collider>())
                        Object.DestroyImmediate(c);
                }
            }

            // Log posts down into the water at the corners and every 2.5 m.
            GameObject log = Prefab("P_Log_01_Summer");
            if (log)
            {
                Bounds lb = LocalBounds(log);
                float logLong = Mathf.Max(lb.size.x, Mathf.Max(lb.size.y, lb.size.z));
                int posts = Mathf.Max(2, Mathf.CeilToInt(length / 2.5f) + 1);
                for (int i = 0; i < posts; i++)
                {
                    Vector2 along = a + dir * (length * i / (posts - 1));
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector2 at = along + side * (s * width * 0.5f);
                        float ground = GroundY(at);
                        float postHeight = deckTop + 0.55f - (ground - 0.4f);
                        GameObject post = Place("P_Log_01_Summer", parent, Vector3.zero, 0f);
                        if (!post)
                            break;
                        float scale = postHeight / logLong;
                        post.transform.localScale = log.transform.localScale * scale;
                        // Stand the log's long axis upright.
                        Quaternion upright = lb.size.y >= lb.size.x && lb.size.y >= lb.size.z ? Quaternion.identity
                            : lb.size.x >= lb.size.z ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(90f, 0f, 0f);
                        post.transform.rotation = Quaternion.Euler(0f, Rand(0f, 360f), 0f) * upright;
                        Bounds wb = WorldBounds(post);
                        post.transform.position += new Vector3(at.x - wb.center.x, (ground - 0.4f) - wb.min.y, at.y - wb.center.z);
                        foreach (Collider c in post.GetComponentsInChildren<Collider>())
                            Object.DestroyImmediate(c);
                    }
                }
            }

            // Meadow fences along both sides as the visible rail.
            GameObject fence = Prefab("P_Fence_01_Summer");
            if (fence)
            {
                Bounds fb = LocalBounds(fence);
                bool longX = fb.size.x >= fb.size.z;
                float fenceLong = Mathf.Max(0.5f, longX ? fb.size.x : fb.size.z);
                int pieces = Mathf.Max(1, Mathf.RoundToInt(length / fenceLong));
                float scaleAlong = length / (pieces * fenceLong);
                foreach (float s in new[] { -1f, 1f })
                {
                    for (int i = 0; i < pieces; i++)
                    {
                        Vector2 at = a + dir * ((i + 0.5f) * length / pieces) + side * (s * (width * 0.5f - 0.05f));
                        GameObject f = Place("P_Fence_01_Summer", parent, Vector3.zero, yaw + (longX ? 90f : 0f));
                        if (!f)
                            break;
                        Vector3 ls = f.transform.localScale;
                        f.transform.localScale = longX ? new Vector3(ls.x * scaleAlong, ls.y, ls.z) : new Vector3(ls.x, ls.y, ls.z * scaleAlong);
                        Bounds wb = WorldBounds(f);
                        f.transform.position += new Vector3(at.x - wb.center.x, deckTop - 0.02f - wb.min.y, at.y - wb.center.z);
                        foreach (Collider c in f.GetComponentsInChildren<Collider>())
                            Object.DestroyImmediate(c);
                    }
                }
            }
        }

        private static Bounds WorldBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers)
                b.Encapsulate(r.bounds);
            return b;
        }

        private static Transform BuildDock(Transform parent)
        {
            Vector2 start = StillmereLayout.DockShoreEnd(out Vector2 into);
            Vector2 end = StillmereLayout.DockLakeEnd();
            float deck = StillmereLayout.DockDeckHeight;

            // Start where the ground meets the deck, so there is no step up.
            for (int i = 0; i < 40 && GroundY(start - into * 0.1f) < deck - 0.12f; i++)
                start -= into * 0.1f;

            PlankWalk(parent, start, end, deck, StillmereLayout.DockWidth, railEnd: false);

            Vector2 side = new Vector2(into.y, -into.x);
            float yaw = Mathf.Atan2(into.x, into.y) * Mathf.Rad2Deg;

            // Crates and a barrel at the shore end of the dock.
            Vector2 near = start + into * 1.2f;
            PlaceKayKit("crate_B_small", parent, new Vector3(near.x + side.x * 0.75f, deck, near.y + side.y * 0.75f), yaw + 12f, 3.6f);
            PlaceKayKit("barrel", parent, new Vector3(near.x + side.x * 0.8f + into.x * 0.8f, deck, near.y + side.y * 0.8f + into.y * 0.8f), 0f, 3.4f);

            // The rowboat, moored alongside.
            Vector2 boatAt = start + into * (StillmereLayout.DockLength * 0.55f) - side * (StillmereLayout.DockWidth * 0.5f + 0.85f);
            GameObject boat = Place("Stillmere_Rowboat", parent, new Vector3(boatAt.x, StillmereLayout.WaterLevel, boatAt.y), yaw + 8f);
            if (boat)
            {
                boat.name = "Moored Rowboat";
                boat.AddComponent<LakeDrift>();
            }

            // Where fishing will stand: the open lake end of the dock, facing out over the water.
            Transform spot = Group(parent, "Fishing Dock Spot");
            Vector2 spotAt = end - into * 0.9f;
            spot.position = new Vector3(spotAt.x, deck, spotAt.y);
            spot.rotation = Quaternion.Euler(0f, yaw, 0f);
            return spot;
        }

        private static void BuildHut(Transform parent)
        {
            Vector2 at = StillmereLayout.HutPosition(out float facing);
            float ground = GroundY(at);

            // KayKit homes face -Z in their model space; turn the door to the lake.
            GameObject home = PlaceKayKit("building_home_A_blue", parent, new Vector3(at.x, ground - 0.1f, at.y), facing + 180f, 1f);
            if (home)
            {
                home.name = "Fishing Hut";
                home.transform.localScale = new Vector3(5.6f, 4.6f, 5.4f);
            }

            Vector2 into = StillmereLayout.LakeCentre - at;
            into.Normalize();
            Vector2 side = new Vector2(into.y, -into.x);
            (string model, Vector2 offset, float scale)[] props =
            {
                ("barrel", into * 3.2f + side * 2.6f, 3.8f),
                ("barrel", into * 2.6f + side * 3.4f, 3.6f),
                ("crate_A_big", into * 3.4f - side * 2.8f, 3.8f),
                ("crate_open", into * 2.4f - side * 3.6f, 3.2f),
                ("sack", into * 1.8f - side * 3.9f, 3.7f),
                ("bucket_water", into * 3.6f + side * 1.6f, 3.4f),
                ("resource_lumber", -into * 3.6f + side * 3.4f, 2.8f),
                ("wheelbarrow", side * 4.4f - into * 1.0f, 3f),
            };

            foreach ((string model, Vector2 offset, float scale) in props)
            {
                Vector2 p = at + offset;
                PlaceKayKit(model, parent, new Vector3(p.x, GroundY(p) - 0.03f, p.y), Rand(0f, 360f), scale);
            }

            // A short fence line beside the hut, from the Meadow pack.
            for (int i = 0; i < 3; i++)
            {
                Vector2 p = at - into * 3.8f - side * (4.4f - i * 2.2f);
                PlaceOnGround(i == 1 ? "P_Fence_02_Summer" : "P_Fence_01_Summer", parent, p, Mathf.Atan2(side.x, side.y) * Mathf.Rad2Deg + 90f);
            }
        }

        private static Transform BuildIsland(Transform parent, GameObject shrineBell, GameObject foxPedestal)
        {
            Vector2 centre = StillmereLayout.IslandCentre;
            float deck = StillmereLayout.WaterLevel + 0.5f;

            // Plank walk from the west shore, trimmed so both ends meet the ground at deck height.
            Vector2 a = StillmereLayout.IslandWalkShoreEnd;
            Vector2 b = StillmereLayout.IslandWalkIslandEnd;
            Vector2 dir = (b - a).normalized;
            for (int i = 0; i < 60 && GroundY(a) > deck + 0.08f; i++)
                a += dir * 0.1f;
            for (int i = 0; i < 60 && GroundY(b) > deck + 0.08f; i++)
                b -= dir * 0.1f;
            b += dir * 0.6f;
            a -= dir * 0.4f;
            Transform walk = Group(parent, "Island Walk");
            PlankWalk(walk, a, b, deck, 1.8f, railEnd: false);

            Transform shoreLanding = Group(parent, "Landing Island Walk");
            Vector2 landing = a - dir * 1.2f;
            shoreLanding.position = new Vector3(landing.x, GroundY(landing) + 0.1f, landing.y);

            Transform shrine = Group(parent, "Fox Shrine");
            shrine.position = new Vector3(centre.x, GroundY(centre), centre.y);

            // The night bell, copied from Mossgate's Shrine Bell so it looks and rings the same.
            ShrineBell bell = null;
            if (shrineBell)
            {
                GameObject copy = Object.Instantiate(shrineBell);
                copy.name = "Stillmere Night Bell";
                SceneManager.MoveGameObjectToScene(copy, parent.gameObject.scene);
                copy.transform.SetParent(shrine, false);
                Vector2 bellAt = centre + new Vector2(0.4f, 0f);
                copy.transform.position = new Vector3(bellAt.x, GroundY(bellAt), bellAt.y);
                copy.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                copy.transform.localScale = shrineBell.transform.lossyScale;
                bell = copy.GetComponent<ShrineBell>();
            }

            // The Fox, copied from Mossgate's guardian, watching the bell from the north.
            Transform foxTransform = shrine;
            if (foxPedestal)
            {
                GameObject fox = Object.Instantiate(foxPedestal);
                fox.name = "Stillmere Fox";
                SceneManager.MoveGameObjectToScene(fox, parent.gameObject.scene);
                fox.transform.SetParent(shrine, false);
                Vector2 foxAt = centre + new Vector2(0.6f, 2.5f);
                fox.transform.position = new Vector3(foxAt.x, GroundY(foxAt) - 0.05f, foxAt.y);
                // Same facing and size as at Mossgate, where the guardians look south over the arena.
                fox.transform.rotation = foxPedestal.transform.rotation;
                fox.transform.localScale = foxPedestal.transform.lossyScale;
                foxTransform = fox.transform;
            }

            // Standing stones in a broken ring, open to the west where the walk arrives.
            string[] stones = { "P_Rock_07_Summer", "P_Rock_10_Summer", "P_Rock_06_Summer", "P_Rock_08_Summer", "P_Rock_12_Summer", "P_Rock_09_Summer" };
            Transform ring = Group(shrine, "Standing Stones");
            for (int i = 0; i < 6; i++)
            {
                float angle = (-55f + i * 44f) * Mathf.Deg2Rad;
                Vector2 p = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 3.0f;
                GameObject stone = PlaceOnGround(stones[i], ring, p, Rand(0f, 360f), 1f, 0.25f);
                if (!stone)
                    continue;
                Bounds sb = WorldBounds(stone);
                float tall = Rand(1.6f, 2.3f);
                Vector3 ls = stone.transform.localScale;
                float wide = Mathf.Max(0.01f, Mathf.Max(sb.size.x, sb.size.z));
                stone.transform.localScale = new Vector3(ls.x * 0.9f / wide, ls.y * tall / Mathf.Max(0.01f, sb.size.y), ls.z * 0.9f / wide);
                Bounds nb = WorldBounds(stone);
                stone.transform.position += new Vector3(0f, GroundY(p) - 0.25f - nb.min.y, 0f);
            }

            // Birches and flowers on the island.
            Vector2[] birches = { new Vector2(-2.6f, -2.4f), new Vector2(2.9f, -1.9f), new Vector2(-2.2f, 2.9f), new Vector2(3.2f, 1.6f) };
            string[] birchNames = { "P_BirchTree_04_Summer", "P_BirchTree_02_Summer", "P_BirchTree_07_Summer", "P_BirchTree_03_Summer" };
            for (int i = 0; i < birches.Length; i++)
                PlaceOnGround(birchNames[i], parent, centre + birches[i], Rand(0f, 360f), Rand(0.85f, 1f));
            for (int i = 0; i < 18; i++)
            {
                float angle = Rand(0f, Mathf.PI * 2f);
                Vector2 p = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Rand(1.6f, StillmereLayout.IslandRadius * 0.9f);
                if (GroundY(p) < StillmereLayout.WaterLevel + 0.15f || p.x < centre.x - 2.5f && Mathf.Abs(p.y - centre.y) < 1.4f)
                    continue;
                PlaceOnGround(i % 3 == 0 ? "P_Flower_05_01" : i % 3 == 1 ? "P_Flower_03_02" : "P_Grass_01_Summer_02", parent, p, Rand(0f, 360f));
            }

            // The blessing: a cool glow on the Fox and gathering fireflies, switched on by FoxBlessing.
            var effects = new GameObject("Fox Blessing Effects");
            effects.transform.SetParent(shrine, false);
            Vector3 foxPos = foxTransform.position;
            effects.transform.position = foxPos;
            for (int i = 0; i < 3; i++)
            {
                float angle = i * 120f * Mathf.Deg2Rad;
                Place("P_VFX_Firefly_01", effects.transform, foxPos + new Vector3(Mathf.Cos(angle) * 1.4f, 1.2f, Mathf.Sin(angle) * 1.4f), 0f);
            }

            Place("P_VFX_Wind_01", effects.transform, foxPos + Vector3.up * 0.5f, 0f);
            effects.SetActive(false);

            var lightObject = new GameObject("Fox Blessing Light");
            lightObject.transform.SetParent(shrine, false);
            lightObject.transform.position = foxPos + Vector3.up * 2.2f;
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.62f, 0.8f, 1f);
            light.range = 10f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            var blessing = shrine.gameObject.AddComponent<FoxBlessing>();
            var so = new SerializedObject(blessing);
            so.FindProperty("bell").objectReferenceValue = bell;
            so.FindProperty("blessingEffects").objectReferenceValue = effects;
            so.FindProperty("blessingLight").objectReferenceValue = light;
            so.ApplyModifiedPropertiesWithoutUndo();

            return shoreLanding;
        }

        // ---------------------------------------------------------------- planting

        private static readonly string[] EdgeTrees =
        {
            "P_BirchTree_04_Summer", "P_BirchTree_02_Summer", "P_OakTree_04_Summer", "P_BirchTree_07_Summer",
            "P_OakTree_03_Summer", "P_BirchTree_03_Summer", "P_OakTree_06_Summer", "P_BirchTree_05_Summer",
        };

        private static readonly string[] EdgeBushes =
        {
            "P_BirchBush_01_Summer", "P_BirchBush_02_Summer", "P_BirchBush_03_Summer", "P_BirchBush_04_Summer", "P_BirchBush_05_Summer",
        };

        private static bool InsidePlayArea(Vector2 p, float margin)
        {
            bool inTile = p.x > StillmereLayout.WestWallX + margin && p.x < StillmereLayout.GapEastX - margin
                       && p.y > StillmereLayout.SouthWallZ + margin && p.y < StillmereLayout.NorthWallZ - margin;
            bool inCorridor = p.x > StillmereLayout.GapWestX + margin && p.x < StillmereLayout.GapEastX - margin
                       && p.y > StillmereLayout.RimZ && p.y <= StillmereLayout.SouthWallZ + margin;
            return inTile || inCorridor;
        }

        private static bool KeepClear(Vector2 p, float pathClear, float waterClear)
        {
            if (StillmereLayout.PathDistance(p) < pathClear)
                return true;
            if (StillmereLayout.LakeRho(p) < 1f + waterClear)
                return true;
            if (Vector2.Distance(p, StillmereLayout.HutPosition(out _)) < 7.5f)
                return true;
            Vector2 dock = StillmereLayout.DockShoreEnd(out _);
            if (Vector2.Distance(p, dock) < 4f)
                return true;
            Vector2 walk = StillmereLayout.IslandWalkShoreEnd;
            return Vector2.Distance(p, walk) < 3.5f;
        }

        // Woods along every wall, inside and out, so no wall is ever seen; then groves by the lake.
        private static void PlantWoods(Transform parent)
        {
            int n = 0;
            foreach (Vector2[] run in WallRuns)
            {
                for (int i = 1; i < run.Length; i++)
                {
                    Vector2 a = run[i - 1];
                    Vector2 b = run[i];
                    float length = Vector2.Distance(a, b);
                    Vector2 dir = (b - a) / length;
                    Vector2 normal = new Vector2(-dir.y, dir.x);
                    // Which side is inside the play area?
                    Vector2 mid = (a + b) * 0.5f;
                    if (!InsidePlayArea(mid + normal * 1.5f, 0f))
                        normal = -normal;

                    for (float d = 0f; d <= length; d += 2.3f)
                    {
                        Vector2 on = a + dir * Mathf.Clamp(d + Rand(-0.4f, 0.4f), 0f, length);
                        // Line on the wall itself, alternating trees and bushes.
                        string onName = n++ % 2 == 0 ? Pick(EdgeTrees) : Pick(EdgeBushes);
                        PlaceOnGround(onName, parent, on, Rand(0f, 360f), Rand(0.85f, 1.15f));

                        // Bushes just inside, trees just outside, thinning out.
                        Vector2 inner = on + normal * Rand(1.0f, 1.8f);
                        if (random.NextDouble() < 0.55 && !KeepClear(inner, StillmereLayout.PathHalfWidth + 0.6f, 0.05f))
                            PlaceOnGround(Pick(EdgeBushes), parent, inner, Rand(0f, 360f), Rand(0.8f, 1.1f));
                        // Nothing outside the east wall: the ring route's West Trail runs there.
                        Vector2 outer = on - normal * Rand(2.2f, 3.6f);
                        bool eastSide = Mathf.Abs(a.x - StillmereLayout.GapEastX) < 0.01f && Mathf.Abs(b.x - StillmereLayout.GapEastX) < 0.01f;
                        if (!eastSide && random.NextDouble() < 0.7)
                            PlaceOnGround(Pick(EdgeTrees), parent, outer, Rand(0f, 360f), Rand(0.9f, 1.2f));
                    }
                }
            }

            // Groves of birch and oak around the lake.
            int placed = 0;
            for (int tries = 0; tries < 900 && placed < 46; tries++)
            {
                var p = new Vector2(Rand(StillmereLayout.WestWallX, StillmereLayout.GapEastX), Rand(StillmereLayout.SouthWallZ, StillmereLayout.NorthWallZ));
                if (!InsidePlayArea(p, 2.5f) || KeepClear(p, StillmereLayout.PathHalfWidth + 2.2f, 0.18f))
                    continue;
                // Clumped: more likely where a low-frequency noise is high.
                if (Mathf.PerlinNoise(p.x * 0.08f + 7f, p.y * 0.08f + 1f) < 0.45f)
                    continue;
                string name = random.NextDouble() < 0.65 ? Pick(new[] { "P_BirchTree_01_Summer", "P_BirchTree_02_Summer", "P_BirchTree_04_Summer", "P_BirchTree_06_Summer" })
                                                         : Pick(new[] { "P_OakTree_01_Summer", "P_OakTree_04_Summer", "P_OakTree_05_Summer" });
                PlaceOnGround(name, parent, p, Rand(0f, 360f), Rand(0.8f, 1.1f));
                placed++;
                if (random.NextDouble() < 0.5)
                    PlaceOnGround(Pick(EdgeBushes), parent, p + new Vector2(Rand(-2f, 2f), Rand(-2f, 2f)), Rand(0f, 360f), Rand(0.7f, 1f));
            }

            // Stumps and logs, as if the fisher cut wood here.
            Vector2 hut = StillmereLayout.HutPosition(out _);
            PlaceOnGround("P_Stump_01_Summer", parent, hut + new Vector2(-6.5f, 4.5f), Rand(0f, 360f));
            PlaceOnGround("P_Log_02_Summer", parent, hut + new Vector2(-7.5f, 6.2f), Rand(0f, 360f));
            PlaceOnGround("P_Stump_02_Summer", parent, new Vector2(-60f, 52f), Rand(0f, 360f));
        }

        private static void DressMeadow(Transform parent)
        {
            string[] grass = { "P_Grass_01_Summer_01", "P_Grass_01_Summer_02", "P_Grass_01_Summer_03", "P_Grass_02_Summer_03" };
            string[] flowers = { "P_Flower_05_01", "P_Flower_05_02", "P_Flower_03_02", "P_Flower_03_03", "P_Flower_01_02" };
            int grassCount = 0, flowerCount = 0;
            for (int tries = 0; tries < 4000 && (grassCount < 380 || flowerCount < 110); tries++)
            {
                var p = new Vector2(Rand(StillmereLayout.WestWallX, StillmereLayout.GapEastX), Rand(StillmereLayout.RimZ, StillmereLayout.NorthWallZ));
                if (!InsidePlayArea(p, 0.6f) || StillmereLayout.LakeRho(p) < 1.06f || Slope(p) > 30f)
                    continue;
                if (Vector2.Distance(p, StillmereLayout.IslandCentre) < StillmereLayout.IslandRadius * 1.6f)
                    continue;
                float path = StillmereLayout.PathDistance(p);
                bool flower = random.NextDouble() < 0.25;
                if (flower)
                {
                    if (flowerCount >= 110 || path < StillmereLayout.PathHalfWidth + 0.8f)
                        continue;
                    PlaceOnGround(Pick(flowers), parent, p, Rand(0f, 360f), Rand(0.9f, 1.2f), 0.02f);
                    flowerCount++;
                }
                else
                {
                    if (grassCount >= 380 || path < StillmereLayout.PathHalfWidth * 0.6f)
                        continue;
                    PlaceOnGround(Pick(grass), parent, p, Rand(0f, 360f), Rand(0.85f, 1.2f), 0.02f);
                    grassCount++;
                }
            }

            // A few cover plants and mushrooms at the wood edge.
            string[] cover = { "P_CoverPlant_01_Summer", "P_CoverPlant_03_Summer", "P_CoverPlant_04_Summer", "P_Mushroom_Brown_02_Summer", "P_Mushroom_Red_05_Summer" };
            for (int i = 0, tries = 0; i < 30 && tries < 600; tries++)
            {
                var p = new Vector2(Rand(StillmereLayout.WestWallX, StillmereLayout.GapEastX), Rand(StillmereLayout.SouthWallZ, StillmereLayout.NorthWallZ));
                if (!InsidePlayArea(p, 1f) || InsidePlayArea(p, 4f) || KeepClear(p, StillmereLayout.PathHalfWidth + 0.5f, 0.1f))
                    continue;
                PlaceOnGround(Pick(cover), parent, p, Rand(0f, 360f), Rand(0.9f, 1.2f), 0.02f);
                i++;
            }
        }

        private static void DressShore(Transform parent)
        {
            float water = StillmereLayout.WaterLevel;
            Vector2 dock = StillmereLayout.DockShoreEnd(out Vector2 into);
            Vector2 dockEnd = StillmereLayout.DockLakeEnd();

            // Reeds in the shallows, in clumps, away from the dock and the island walk.
            int reeds = 0;
            for (int tries = 0; tries < 3000 && reeds < 46; tries++)
            {
                float angle = Rand(0f, Mathf.PI * 2f);
                float rho = Rand(0.86f, 1.02f);
                Vector2 p = StillmereLayout.LakeCentre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * StillmereLayout.LakeRadiusAt(angle) * rho;
                float depth = water - GroundY(p);
                if (depth < 0.05f || depth > 0.55f)
                    continue;
                if (StillmereLayout.DistanceToSegment(p, dock, dockEnd) < 3.2f || Mathf.Abs(p.y - StillmereLayout.IslandCentre.y) < 2.4f && p.x < StillmereLayout.IslandCentre.x)
                    continue;
                if (Mathf.PerlinNoise(p.x * 0.2f, p.y * 0.2f) < 0.42f)
                    continue;
                GameObject r = PlaceOnGround(random.NextDouble() < 0.6 ? "Stillmere_Reeds_A" : "Stillmere_Reeds_B", parent, p, Rand(0f, 360f), Rand(0.85f, 1.25f), 0.1f);
                if (r)
                {
                    LakeDrift drift = r.AddComponent<LakeDrift>();
                    var so = new SerializedObject(drift);
                    so.FindProperty("bobHeight").floatValue = 0f;
                    so.FindProperty("rollDegrees").floatValue = 2.5f;
                    so.FindProperty("pitchDegrees").floatValue = 2f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                reeds++;
            }

            // Reeds and rushes around the island's shallows too.
            for (int i = 0; i < 8; i++)
            {
                float angle = (i * 45f + 20f) * Mathf.Deg2Rad;
                if (Mathf.Cos(angle) < -0.8f)
                    continue;
                Vector2 p = StillmereLayout.IslandCentre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * StillmereLayout.IslandRadius * 1.08f;
                PlaceOnGround("Stillmere_Reeds_B", parent, p, Rand(0f, 360f), Rand(0.8f, 1.1f), 0.1f);
            }

            // Lily pads on calm water: the north-east cove and between island and shore.
            Vector2[] lilies =
            {
                new Vector2(-41.5f, 82f), new Vector2(-43.5f, 85.5f), new Vector2(-39.8f, 78.5f), new Vector2(-46f, 87.5f),
                new Vector2(-61.5f, 86f), new Vector2(-63f, 71f), new Vector2(-48f, 60.5f), new Vector2(-55f, 60f),
                new Vector2(-52.5f, 88.5f), new Vector2(-58.5f, 89f), new Vector2(-37.8f, 74f), new Vector2(-60.5f, 66.5f),
            };
            string[] lilyNames = { "Stillmere_LilyPads_A", "Stillmere_LilyPads_B", "Stillmere_LilyPads_C" };
            for (int i = 0; i < lilies.Length; i++)
            {
                Vector2 p = lilies[i];
                if (GroundY(p) > water - 0.15f || StillmereLayout.DistanceToSegment(p, dock, dockEnd) < 3f)
                    continue;
                GameObject pad = Place(lilyNames[i % 3], parent, new Vector3(p.x, water + 0.015f, p.y), Rand(0f, 360f), Rand(1f, 1.5f));
                if (pad)
                {
                    LakeDrift drift = pad.AddComponent<LakeDrift>();
                    var so = new SerializedObject(drift);
                    so.FindProperty("bobHeight").floatValue = 0.012f;
                    so.FindProperty("rollDegrees").floatValue = 0.6f;
                    so.FindProperty("pitchDegrees").floatValue = 0.6f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // Shore rocks.
            string[] rocks = { "P_Rock_01_Summer", "P_Rock_03_Summer", "P_Rock_04_Summer", "P_Rock_05_Summer", "P_RockGroup_02_Summer" };
            for (int i = 0, tries = 0; i < 14 && tries < 400; tries++)
            {
                float angle = Rand(0f, Mathf.PI * 2f);
                Vector2 p = StillmereLayout.LakeCentre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * StillmereLayout.LakeRadiusAt(angle) * Rand(1.0f, 1.12f);
                if (StillmereLayout.PathDistance(p) < StillmereLayout.PathHalfWidth + 0.8f || StillmereLayout.DistanceToSegment(p, dock, dockEnd) < 3.5f)
                    continue;
                if (Vector2.Distance(p, StillmereLayout.IslandWalkShoreEnd) < 3f)
                    continue;
                PlaceOnGround(Pick(rocks), parent, p, Rand(0f, 360f), Rand(0.7f, 1.1f), 0.2f);
                i++;
            }
        }

        private static void BuildNight(Transform parent, GameObject content)
        {
            var targets = new List<Object>();
            Vector2[] spots =
            {
                new Vector2(-44f, 56f), new Vector2(-63f, 62f), new Vector2(-66f, 84f), new Vector2(-40f, 84f),
                new Vector2(-52f, 92f), StillmereLayout.IslandCentre + new Vector2(-1.5f, -2f), StillmereLayout.HutPosition(out _) + new Vector2(-3f, 2f),
            };

            foreach (Vector2 s in spots)
            {
                GameObject f = Place("P_VFX_Firefly_01", parent, new Vector3(s.x, Mathf.Max(GroundY(s), StillmereLayout.WaterLevel) + 0.8f, s.y), 0f);
                if (f)
                    targets.Add(f);
            }

            // Warm light in the fishing hut's window at night.
            Vector2 hut = StillmereLayout.HutPosition(out float facing);
            Vector2 front = hut + new Vector2(Mathf.Sin(facing * Mathf.Deg2Rad), Mathf.Cos(facing * Mathf.Deg2Rad)) * 2.4f;
            var glow = new GameObject("Hut Window Glow");
            glow.transform.SetParent(parent, false);
            glow.transform.position = new Vector3(front.x, GroundY(hut) + 1.6f, front.y);
            var light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.74f, 0.44f);
            light.range = 6.5f;
            light.intensity = 1.6f;
            light.shadows = LightShadows.None;
            targets.Add(glow);

            var nightOnly = parent.gameObject.AddComponent<NightOnly>();
            SetArray(nightOnly, "targets", targets.ToArray());
        }

        // ---------------------------------------------------------------- build list

        private static void AddToBuildList()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath))
                return;
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
