using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CombatGods.EditorTools
{
    /// <summary>
    /// The Corrupted Knight's look (cracked glowing armor, faceted helmet, horns, blade trail, rock material)
    /// and the test arena's post-processing. Both menu items are safe to re-run.
    /// </summary>
    public static class KnightVisualsBuilder
    {
        const string Knight = "Assets/Game/Enemies/CorruptedKnight";
        const string Art = Knight + "/Visuals";
        const string Prefab = "Assets/Game/Enemies/CorruptedKnightEnemy.prefab";
        const string Rendering = "Assets/Game/Rendering";
        const string RuntimeMaterials = "Assets/Game/Enemies/Abilities/Resources";
        const string Arena = "Assets/Game/Enemies/EnemyTestArena.unity";

        // ---------------------------------------------------------------- helpers
        static T Asset<T>(string path, System.Func<T> create) where T : Object
        {
            var found = AssetDatabase.LoadAssetAtPath<T>(path);
            if (found) return found;
            found = create();
            AssetDatabase.CreateAsset(found, path);
            return found;
        }

        static Material Cracked(string path, Color metal, float metallic, float smooth, Color glow, float intensity,
            float width, float coverage, float cellScale)
        {
            var m = Asset(path, () => new Material(Shader.Find("CombatGods/CrackedArmor")));
            m.shader = Shader.Find("CombatGods/CrackedArmor");
            m.SetColor("_BaseColor", metal); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth);
            m.SetColor("_CrackColor", glow); m.SetFloat("_CrackIntensity", intensity);
            m.SetFloat("_CrackWidth", width); m.SetFloat("_Coverage", coverage); m.SetFloat("_CellScale", cellScale);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A saved copy of a mesh that carries its rest position in UV3 for the crack shader.</summary>
        static Mesh RestCopy(Mesh source, string name)
        {
            var path = $"{Art}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            var copy = Object.Instantiate(source);
            copy.name = name;
            copy.SetUVs(2, new List<Vector3>(copy.vertices));
            AssetDatabase.CreateAsset(copy, path);
            return copy;
        }

        // ---------------------------------------------------------------- Knight
        [MenuItem("Combat Gods/Enemies/Apply Knight Visuals")]
        public static void Apply()
        {
            Directory.CreateDirectory(Art);
            Directory.CreateDirectory(RuntimeMaterials);
            AssetDatabase.Refresh();

            var violet = new Color(0.72f, 0.07f, 1f);
            var armor = Cracked($"{Art}/KnightCrackedArmor.mat", new Color(0.42f, 0.38f, 0.6f), 0.55f, 0.38f, violet, 2.4f, 0.055f, 0.42f, 7f);
            var helm = Cracked($"{Art}/KnightCrackedHelm.mat", new Color(0.38f, 0.35f, 0.52f), 0.62f, 0.45f, violet, 2.2f, 0.04f, 0.3f, 4f);
            var blade = Cracked($"{Art}/KnightCrackedBlade.mat", new Color(0.5f, 0.48f, 0.66f), 0.7f, 0.55f, new Color(0.85f, 0.14f, 1f), 3f, 0.075f, 0.7f, 7f);
            var shield = Cracked($"{Art}/KnightCrackedShield.mat", new Color(0.34f, 0.24f, 0.42f), 0.5f, 0.32f, violet, 2.4f, 0.05f, 0.35f, 6f);
            Cracked($"{RuntimeMaterials}/KnightRock.mat", new Color(0.3f, 0.26f, 0.38f), 0.15f, 0.15f, violet, 3.2f, 0.085f, 0.6f, 3.2f);

            var trail = Asset($"{Art}/KnightBladeTrail.mat", () => new Material(Shader.Find("CombatGods/VfxGlow")));
            trail.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); trail.SetFloat("_DstBlend", (float)BlendMode.One);
            trail.SetFloat("_Intensity", 1.5f); trail.SetFloat("_Facet", 0f);
            EditorUtility.SetDirty(trail);

            // Eyes pushed past 1 so Bloom picks them up.
            var eye = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Enemies/Materials/Knight_Eye.mat");
            if (eye) { eye.SetColor("_BaseColor", new Color(5f, 0.25f, 0.2f)); EditorUtility.SetDirty(eye); }

            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.name.StartsWith("Cloak02")) continue; // the cloth cape stays cloth
                    skin.sharedMesh = RestCopy(skin.sharedMesh, "Rest_" + skin.sharedMesh.name.Replace("Rest_", ""));
                    Paint(skin, armor);
                }
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var r = filter.GetComponent<MeshRenderer>();
                    if (!r || !r.enabled) continue;
                    Material material = filter.name == "OHS03" ? blade : filter.name == "Shield08" ? shield
                        : filter.name == "Backpack01" ? armor : null;
                    if (!material || !filter.sharedMesh) continue;
                    filter.sharedMesh = RestCopy(filter.sharedMesh, "Rest_" + filter.sharedMesh.name.Replace("Rest_", ""));
                    Paint(r, material);
                }
                BuildHead(root.transform, helm);
                BuildShoulders(root.transform, helm, blade);
                BuildBladeTrail(root.transform, trail);
                if (root.TryGetComponent<KnightArtsAbility>(out var arts)) arts.veilTime = 1.5f;
                PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("Corrupted Knight visuals applied.");
        }

        static void Paint(Renderer r, Material m)
        {
            var all = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < all.Length; i++) all[i] = m;
            r.sharedMaterials = all;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        static void Piece(string name, Transform parent, Mesh mesh, Material material, Vector3 position, Quaternion rotation, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(position, rotation);
            var s = parent.lossyScale;
            go.transform.localScale = new Vector3(size.x / s.x, size.y / s.y, size.z / s.z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        static void RemoveAll(Transform root, string name)
        {
            for (var t = Find(root, name); t; t = Find(root, name)) Object.DestroyImmediate(t.gameObject);
        }

        static void BuildHead(Transform root, Material helm)
        {
            var helmet = Find(root, "Helmet");
            if (!helmet) return;
            helmet.GetComponent<MeshFilter>().sharedMesh = RestCopy(LowPoly.Sphere(1, 0.5f), "KnightHelmet");
            Paint(helmet.GetComponent<Renderer>(), helm);
            var crest = Find(root, "Crest");
            if (crest) Paint(crest.GetComponent<Renderer>(), helm);

            RemoveAll(root, "Horn");
            var bounds = helmet.GetComponent<Renderer>().bounds;
            var shard = RestCopy(AbilityVfx.Pyramid(), "KnightShard");
            foreach (var side in new[] { -1f, 1f })
            {
                var at = bounds.center + root.right * side * bounds.extents.x * 0.82f + Vector3.up * bounds.extents.y * 0.45f;
                var tilt = Quaternion.AngleAxis(-side * 42f, root.forward) * Quaternion.AngleAxis(-18f, root.right);
                Piece("Horn", helmet.parent, shard, helm, at, tilt, new Vector3(0.15f, 0.27f, 0.15f));
            }
        }

        static void BuildShoulders(Transform root, Material plate, Material glow)
        {
            RemoveAll(root, "Shoulder Plate");
            var rock = RestCopy(LowPoly.Sphere(0, 0.5f), "KnightPlate");
            var shard = RestCopy(AbilityVfx.Pyramid(), "KnightShard");
            foreach (var bone in new[] { "upperarm_l", "upperarm_r" })
            {
                var arm = Find(root, bone);
                if (!arm) continue;
                float side = Mathf.Sign(root.InverseTransformPoint(arm.position).x);
                var at = arm.position + root.right * side * 0.05f + Vector3.up * 0.05f;
                var lean = Quaternion.AngleAxis(-side * 55f, root.forward);
                Piece("Shoulder Plate", arm, rock, plate, at, lean, new Vector3(0.24f, 0.17f, 0.25f));
                Piece("Shoulder Plate", arm, shard, glow, at + lean * Vector3.up * 0.07f, lean, new Vector3(0.1f, 0.13f, 0.1f));
            }
        }

        static void BuildBladeTrail(Transform root, Material material)
        {
            RemoveAll(root, "Blade Trail");
            var sword = Find(root, "OHS03");
            if (!sword) return;
            var mesh = sword.GetComponent<MeshFilter>().sharedMesh;
            var go = new GameObject("Blade Trail");
            go.transform.SetParent(sword, false);
            go.transform.localPosition = new Vector3(0, mesh.bounds.max.y * 0.72f, 0); // two thirds along the blade
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.time = 0.22f;
            trail.minVertexDistance = 0.35f;     // long straight segments read as blocky polyart
            trail.numCornerVertices = 0; trail.numCapVertices = 0;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.42f), new Keyframe(0.5f, 0.28f), new Keyframe(1f, 0.03f));
            var colours = new Gradient();
            colours.SetKeys(new[] { new GradientColorKey(new Color(0.85f, 0.2f, 1f), 0f), new GradientColorKey(new Color(0.5f, 0.02f, 0.9f), 0.45f),
                    new GradientColorKey(new Color(0.15f, 0f, 0.4f), 1f) },
                new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0.45f, 0.5f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = colours;
            trail.shadowCastingMode = ShadowCastingMode.Off; trail.receiveShadows = false;
            trail.emitting = false;
        }

        // ---------------------------------------------------------------- Arena look
        [MenuItem("Combat Gods/Enemies/Apply Arena Look")]
        public static void ApplyArenaLook()
        {
            Directory.CreateDirectory(Rendering);
            AssetDatabase.Refresh();
            var profilePath = $"{Rendering}/CombatGodsVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
                T Add<T>() where T : VolumeComponent
                {
                    var c = profile.Add<T>(false);
                    c.name = typeof(T).Name;
                    AssetDatabase.AddObjectToAsset(c, profile);
                    return c;
                }
                Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
                var bloom = Add<Bloom>();
                bloom.threshold.Override(0.95f); bloom.intensity.Override(0.85f); bloom.scatter.Override(0.65f);
                bloom.highQualityFiltering.Override(true);
                var vignette = Add<Vignette>();
                vignette.color.Override(new Color(0.04f, 0f, 0.08f)); vignette.intensity.Override(0.3f); vignette.smoothness.Override(0.45f);
                var grade = Add<ColorAdjustments>();
                grade.postExposure.Override(0.7f); grade.contrast.Override(10f); grade.saturation.Override(8f);
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
            }

            var scene = EditorSceneManager.OpenScene(Arena);
            var volumeObject = GameObject.Find("Global Volume") ?? new GameObject("Global Volume");
            var volume = volumeObject.GetComponent<Volume>();
            if (!volume) volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 1; volume.sharedProfile = profile;

            var camera = Object.FindAnyObjectByType<Camera>();
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.allowHDR = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.13f, 0.1f, 0.22f);

            // Dusk lighting, so the glowing colours stand out against dark shadows.
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (light.type == LightType.Directional)
                {
                    light.color = new Color(0.86f, 0.82f, 1f); light.intensity = 1.8f; light.shadows = LightShadows.Soft;
                }
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.46f, 0.42f, 0.62f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = camera.backgroundColor;
            RenderSettings.fogStartDistance = 22f; RenderSettings.fogEndDistance = 60f;

            var ground = GameObject.Find("Ground");
            if (ground)
            {
                var stone = Asset($"{Rendering}/ArenaGround.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
                stone.SetColor("_BaseColor", new Color(0.3f, 0.28f, 0.38f)); stone.SetFloat("_Smoothness", 0.12f);
                EditorUtility.SetDirty(stone);
                ground.GetComponent<Renderer>().sharedMaterial = stone;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Arena look applied.");
        }
    }
}
