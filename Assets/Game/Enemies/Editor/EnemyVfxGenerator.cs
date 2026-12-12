using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CombatGods.EditorTools
{
    /// <summary>
    /// Builds every effect the new monsters use as real prefabs: layered particle systems (core, sparks, smoke, trails),
    /// HDR emissive materials (so bloom picks them up), procedural textures and point lights. Nothing needs hand setup.
    /// Menu: Tools / GenerateEnemyVFXPrefabs. Safe to run again; it rebuilds the same assets.
    /// </summary>
    public static class EnemyVfxGenerator
    {
        const string Root = "Assets/Game/Enemies/VFX";
        const string PrefabDir = Root + "/Prefabs", MatDir = Root + "/Materials", TexDir = Root + "/Textures", MeshDir = Root + "/Meshes";
        const string LibraryPath = "Assets/Game/Enemies/Abilities/Resources/EnemyVfxLibrary.asset";

        static Shader particleShader, solidShader;
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly List<EnemyVfxLibrary.Entry> entries = new List<EnemyVfxLibrary.Entry>();

        // Palette. Values above 1 are HDR, so they glow under bloom.
        static readonly Color NecroGreen = new Color(0.15f, 3.2f, 1.7f), NecroCyan = new Color(0.2f, 2.2f, 3.2f);
        static readonly Color Violet = new Color(2.4f, 0.7f, 4.2f), SoulBlue = new Color(0.9f, 1.4f, 4.2f);
        static readonly Color Fire = new Color(4.2f, 1.7f, 0.3f), Gold = new Color(4.2f, 3.1f, 0.7f), Crimson = new Color(3.8f, 0.2f, 0.25f);
        static readonly Color White = new Color(3f, 3f, 3f);

        // ------------------------------------------------------------------ entry point

        [MenuItem("Tools/GenerateEnemyVFXPrefabs")]
        public static void Generate()
        {
            foreach (var d in new[] { Root, PrefabDir, MatDir, TexDir, MeshDir }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            // Use the stock shaders of the active pipeline so the effects never fall back to the magenta error shader.
            var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            string pipelineName = pipeline == null ? "Built-in" : pipeline.GetType().Name.Contains("Universal") ? "URP" : pipeline.GetType().Name.Contains("HDRenderPipeline") ? "HDRP" : pipeline.GetType().Name;
            if (pipelineName == "URP")
            {
                particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                solidShader = Shader.Find("Universal Render Pipeline/Lit");
            }
            else if (pipelineName == "HDRP")
            {
                particleShader = Shader.Find("HDRP/Unlit");
                solidShader = Shader.Find("HDRP/Lit");
            }
            else
            {
                particleShader = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Legacy Shaders/Particles/Additive");
                solidShader = Shader.Find("Standard");
            }
            if (!particleShader || !solidShader || !particleShader.isSupported || !solidShader.isSupported)
            { Debug.LogError($"Enemy VFX: no usable particle/lit shader for the {pipelineName} pipeline."); return; }
            Debug.Log($"Enemy VFX: building for {pipelineName} with '{particleShader.name}' and '{solidShader.name}'.");
            textures.Clear(); materials.Clear(); meshes.Clear(); entries.Clear();
            MakeTextures();

            Lich(); Golem(); Dragons(); Shared();
            BuildBoulder();

            var library = AssetDatabase.LoadAssetAtPath<EnemyVfxLibrary>(LibraryPath);
            if (!library) { library = ScriptableObject.CreateInstance<EnemyVfxLibrary>(); AssetDatabase.CreateAsset(library, LibraryPath); }
            library.entries = new List<EnemyVfxLibrary.Entry>(entries);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            // Materials were deleted and recreated, so reload the prefabs; otherwise open editors can show stale, empty material slots.
            AssetDatabase.ImportAsset(PrefabDir, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ImportRecursive);
            AssetDatabase.Refresh();
            Debug.Log($"Generated {entries.Count} enemy VFX prefabs in {PrefabDir}.");
        }

        // ------------------------------------------------------------------ textures

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        static Texture2D Tex(string name, int size, Func<float, float, float> alphaAt)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(alphaAt(u, v)));
                }
            t.SetPixels(px); t.Apply();
            var path = name == "SoftRadial" ? $"{Root}/SoftRadial.png" : $"{TexDir}/{name}.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return textures[name] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void MakeTextures()
        {
            Tex("SoftRadial", 256, (u, v) => { float d = Mathf.Sqrt(u * u + v * v); return Mathf.Pow(1f - Smooth(0f, 1f, d), 2f); });
            Tex("soft", 128, (u, v) => { float d = Mathf.Sqrt(u * u + v * v); return Mathf.Pow(1f - Smooth(0f, 1f, d), 1.6f); });
            Tex("ring", 256, (u, v) => { float d = Mathf.Sqrt(u * u + v * v); return Mathf.Exp(-Mathf.Pow((d - 0.82f) * 11f, 2f)) + 0.12f * (1 - Smooth(0, 0.85f, d)) * Smooth(0.2f, 0.5f, d); });
            Tex("smoke", 128, (u, v) =>
            {
                float d = Mathf.Sqrt(u * u + v * v);
                float n = Mathf.PerlinNoise(u * 2.2f + 5f, v * 2.2f + 5f) * 0.6f + Mathf.PerlinNoise(u * 5f + 1f, v * 5f + 9f) * 0.4f;
                return (1f - Smooth(0.25f, 1f, d)) * Mathf.Clamp01(n * 1.5f - 0.1f);
            });
            Tex("scorch", 128, (u, v) =>
            {
                float d = Mathf.Sqrt(u * u + v * v);
                float n = Mathf.PerlinNoise(u * 3f + 2f, v * 3f + 7f);
                return (1f - Smooth(0.35f + n * 0.25f, 1f, d)) * (0.55f + n * 0.45f);
            });
            Tex("rune", 256, (u, v) =>
            {
                float d = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                float outer = Mathf.Exp(-Mathf.Pow((d - 0.92f) * 22f, 2f));
                float inner = Mathf.Exp(-Mathf.Pow((d - 0.62f) * 26f, 2f));
                float ticks = Mathf.Pow(Mathf.Max(0, Mathf.Cos(a * 12f)), 24f) * Smooth(0.66f, 0.7f, d) * (1 - Smooth(0.86f, 0.9f, d));
                float glyph = Mathf.Pow(Mathf.Max(0, Mathf.Cos(a * 6f + d * 9f)), 40f) * Smooth(0.2f, 0.3f, d) * (1 - Smooth(0.56f, 0.6f, d));
                float star = Mathf.Pow(Mathf.Max(0, Mathf.Cos(a * 5f)), 60f) * (1 - Smooth(0.2f, 0.58f, d));
                float glow = (1 - Smooth(0f, 1f, d)) * 0.12f;
                return outer + inner * 0.8f + ticks + glyph * 0.9f + star * 0.7f + glow;
            });
            Tex("crack", 256, (u, v) =>
            {
                float d = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                float wob = (Mathf.PerlinNoise(d * 3.5f, a * 1.5f + 3f) - 0.5f) * 2.6f;
                float line = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin(a * 4.5f + wob)), 14f);
                float line2 = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin(a * 9f + wob * 1.7f + 1f)), 18f) * 0.6f;
                float fade = (1f - Smooth(0.2f, 0.98f, d)) * Smooth(0.02f, 0.12f, d);
                return (line + line2) * fade + (1 - Smooth(0, 0.25f, d)) * 0.55f;
            });
            Tex("slash", 256, (u, v) =>
            {
                float outer = Mathf.Sqrt(u * u + (v + 0.35f) * (v + 0.35f));
                float inner = Mathf.Sqrt(u * u + (v + 0.7f) * (v + 0.7f));
                float body = Smooth(1f, 0.93f, outer) * Smooth(0.82f, 0.9f, inner);
                float ends = 1f - Smooth(0.55f, 1f, Mathf.Abs(u));
                float core = Mathf.Exp(-Mathf.Pow((outer - 0.93f) * 22f, 2f)) * 0.6f;
                return (body * 0.65f + core) * ends;
            });
        }

        // ------------------------------------------------------------------ materials & meshes

        static Material Mat(string name, string tex, Color color, bool additive, float intensity = 1f)
        {
            if (materials.TryGetValue(name, out var cached)) return cached;
            var path = $"{MatDir}/VFX_{name}.mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(particleShader) { name = name };
            var hdr = new Color(color.r * intensity, color.g * intensity, color.b * intensity, color.a);
            var texture = textures[tex];
            // Base texture and colour under every name the stock shaders use (URP _BaseMap/_BaseColor, HDRP _UnlitColor..., built-in _MainTex/_Color).
            foreach (var t in new[] { "_BaseMap", "_MainTex", "_UnlitColorMap", "_BaseColorMap" }) if (m.HasProperty(t)) m.SetTexture(t, texture);
            foreach (var c in new[] { "_BaseColor", "_Color", "_UnlitColor", "_TintColor" }) if (m.HasProperty(c)) m.SetColor(c, hdr);

            // Transparent surface: additive glow, or alpha-blended smoke and scorch marks.
            var src = UnityEngine.Rendering.BlendMode.SrcAlpha;
            var dst = additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha;
            m.SetFloat("_Surface", 1f);                    // URP: Transparent
            m.SetFloat("_Blend", additive ? 2f : 0f);     // URP: 2 Additive, 0 Alpha
            m.SetFloat("_SurfaceType", 1f);                // HDRP: Transparent
            m.SetFloat("_SrcBlend", (float)src); m.SetFloat("_DstBlend", (float)dst);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)dst);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.DisableKeyword("_ALPHAPREMULTIPLY_ON"); 
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            AssetDatabase.CreateAsset(m, path);
            return materials[name] = m;
        }

        /// <summary>Opaque glowing meshes (orb cores, spectral spikes): Lit with HDR emission so bloom picks them up.</summary>
        static Material Solid(string name, Color baseColor, Color rim, float rimPower, Color emission, float spec = 0.6f)
        {
            if (materials.TryGetValue(name, out var cached)) return cached;
            var path = $"{MatDir}/VFX_{name}.mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(solidShader) { name = name };
            var glow = emission + rim * 0.25f;   // the stock Lit shader has no rim term, so fold some of it into the emission
            foreach (var c in new[] { "_BaseColor", "_Color" }) if (m.HasProperty(c)) m.SetColor(c, baseColor);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", spec);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", spec);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.1f);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", glow);
            if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", glow);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            AssetDatabase.CreateAsset(m, path);
            return materials[name] = m;
        }

        static Material Stone(string name, Color color, float smooth = 0.2f)
        {
            if (materials.TryGetValue(name, out var cached)) return cached;
            var path = $"{MatDir}/VFX_{name}.mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(solidShader) { name = name };
            foreach (var c in new[] { "_BaseColor", "_Color" }) if (m.HasProperty(c)) m.SetColor(c, color); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(m, path);
            return materials[name] = m;
        }

        static Mesh SaveMesh(string name, Mesh source)
        {
            if (meshes.TryGetValue(name, out var cached)) return cached;
            var path = $"{MeshDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var copy = UnityEngine.Object.Instantiate(source); copy.name = name;
            AssetDatabase.CreateAsset(copy, path);
            return meshes[name] = copy;
        }

        static Mesh Shard() => SaveMesh("VfxShard", AbilityVfx.Pyramid());
        static Mesh Chunk(int seed) => SaveMesh("VfxChunk" + seed, LowPoly.Rock(seed));
        static Mesh Orb() => SaveMesh("VfxOrb", LowPoly.Sphere(2, 1f));

        // ------------------------------------------------------------------ particle building blocks

        class P
        {
            public string name = "fx";
            public Material mat;
            public Mesh mesh;
            public float life = 1f, lifeMax = -1f, size = 0.5f, sizeMax = -1f, speed, speedMax = -1f, rate, gravity, duration = 1f, delay;
            public int burst;
            public bool loop = true, world = true, stretch, horizontal, randomRotate = true, tilt;
            public float stretchLength = 2f, stretchSpeed = 0.1f, spin, noise, radial;
            public ParticleSystemShapeType shape = ParticleSystemShapeType.Sphere;
            public bool noShape;
            public float shapeRadius = 0.3f, shapeAngle = 25f, shapeArc = 360f, thickness = 1f;
            public Vector3 shapeScale = Vector3.one, pos, rot;
            public Gradient over;
            public AnimationCurve sizeCurve;
            public Color start = Color.white;
            public int max = 300;
        }

        static Gradient G(Color a, Color b, Color c, float fadeIn = 0.1f, float fadeOut = 0.55f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, 0.5f), new GradientColorKey(c, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, fadeIn), new GradientAlphaKey(1, fadeOut), new GradientAlphaKey(0, 1) });
            return g;
        }
        static Gradient Mono(float fadeIn = 0.1f, float fadeOut = 0.5f) => G(Color.white, Color.white, Color.white, fadeIn, fadeOut);

        static readonly AnimationCurve Grow = new AnimationCurve(new Keyframe(0, 0.25f), new Keyframe(1, 1f));
        static readonly AnimationCurve Shrink = new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0f));
        static readonly AnimationCurve Pop = new AnimationCurve(new Keyframe(0, 0.1f), new Keyframe(0.2f, 1f), new Keyframe(1, 0.5f));
        static readonly AnimationCurve Spike = new AnimationCurve(new Keyframe(0, 0f), new Keyframe(0.12f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1, 0f));

        static ParticleSystem Add(Transform parent, P p)
        {
            var go = new GameObject(p.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = p.pos; go.transform.localEulerAngles = p.rot;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = Mathf.Max(0.1f, p.duration); main.loop = p.loop; main.playOnAwake = true; main.maxParticles = p.max;
            main.startDelay = p.delay;
            main.startLifetime = new ParticleSystem.MinMaxCurve(p.life, p.lifeMax < 0 ? p.life : p.lifeMax);
            main.startSize = new ParticleSystem.MinMaxCurve(p.size, p.sizeMax < 0 ? p.size : p.sizeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(p.speed, p.speedMax < 0 ? p.speed : p.speedMax);
            main.gravityModifier = p.gravity;
            main.startColor = p.start;
            main.simulationSpace = p.world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            if (p.randomRotate && p.mesh == null) main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2f);
            if (p.tilt) { main.startRotation3D = true; main.startRotationX = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f); main.startRotationY = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2f); main.startRotationZ = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f); }

            var emission = ps.emission;
            emission.rateOverTime = p.rate;
            if (p.burst > 0) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)p.burst) });

            var shape = ps.shape; shape.enabled = !p.noShape;
            if (!p.noShape)
            {
                shape.shapeType = p.shape; shape.radius = p.shapeRadius; shape.angle = p.shapeAngle; shape.arc = p.shapeArc;
                shape.radiusThickness = p.thickness; shape.scale = p.shapeScale;
            }
            if (p.over != null) { var col = ps.colorOverLifetime; col.enabled = true; col.color = p.over; }
            if (p.sizeCurve != null) { var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, p.sizeCurve); }
            if (p.spin != 0) { var rol = ps.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(Mathf.Deg2Rad * p.spin * -1f, Mathf.Deg2Rad * p.spin); }
            if (p.noise > 0) { var n = ps.noise; n.enabled = true; n.strength = p.noise; n.frequency = 0.8f; n.quality = ParticleSystemNoiseQuality.Medium; }
            if (p.radial != 0) { var vol = ps.velocityOverLifetime; vol.enabled = true; vol.space = ParticleSystemSimulationSpace.Local; vol.radial = new ParticleSystem.MinMaxCurve(p.radial); }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = p.mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.minParticleSize = 0f; r.maxParticleSize = 20f;
            if (p.mesh != null) { r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = p.mesh; r.enableGPUInstancing = false; }
            else if (p.stretch) { r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = p.stretchLength; r.velocityScale = p.stretchSpeed; }
            else if (p.horizontal) r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            else r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        static GameObject Root_(string name) => new GameObject(name);

        static Light AddLight(GameObject go, Color color, float intensity, float range, Vector3 pos, float pulseLife = -1f)
        {
            var l = new GameObject("Light");
            l.transform.SetParent(go.transform, false); l.transform.localPosition = pos;
            var light = l.AddComponent<Light>();
            light.type = LightType.Point; light.color = new Color(Mathf.Clamp01(color.r / 3f), Mathf.Clamp01(color.g / 3f), Mathf.Clamp01(color.b / 3f));
            if (color.maxColorComponent <= 1.01f) light.color = color;
            light.intensity = intensity; light.range = range; light.shadows = LightShadows.None;
            if (pulseLife > 0) { var lp = l.AddComponent<LightPulse>(); lp.peak = intensity; lp.life = pulseLife; }
            return light;
        }

        /// <summary>A flat or upright quad that grows and fades (shockwave rings, slashes, scorch decals).</summary>
        static GameObject Quad(GameObject parent, string name, Material mat, float size, bool flat, float life, float grow, Vector3? euler = null, float startAlpha = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localRotation = flat ? Quaternion.Euler(90, 0, 0) : Quaternion.Euler(euler ?? Vector3.zero);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            var fade = go.AddComponent<VfxFade>();
            fade.life = life; fade.grow = grow; fade.startAlpha = startAlpha;
            return go;
        }

        static void Save(GameObject root, string key)
        {
            var path = $"{PrefabDir}/VFX_{key}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            entries.Add(new EnemyVfxLibrary.Entry { name = key, prefab = prefab });
        }

        static ParticleSystem Glow(Transform t, string name, Color tint, float size, float life, int burst = 0, float rate = 0, bool loop = false, AnimationCurve curve = null, float intensity = 1.2f, float sizeMax = -1)
            => Add(t, new P { name = name, mat = Mat("Glow" + Key(tint), "soft", tint, true, intensity), size = size, sizeMax = sizeMax, life = life, burst = burst, rate = rate, loop = loop, noShape = true, over = Mono(0.1f, 0.4f), sizeCurve = curve ?? Pop, world = false });

        static ParticleSystem Sparks(Transform t, string name, Color tint, int burst, float speed, float size, float life, float gravity = 4f, float rate = 0, bool loop = false, ParticleSystemShapeType shape = ParticleSystemShapeType.Sphere, float radius = 0.15f)
            => Add(t, new P { name = name, mat = Mat("Spark" + Key(tint), "soft", tint, true, 1.5f), size = size, sizeMax = size * 1.8f, speed = speed * 0.5f, speedMax = speed, life = life, lifeMax = life * 1.5f, burst = burst, rate = rate, loop = loop, gravity = gravity, stretch = true, stretchLength = 3f, stretchSpeed = 0.08f, shape = shape, shapeRadius = radius, over = Mono(0.02f, 0.5f), sizeCurve = Shrink });

        static ParticleSystem Smoke(Transform t, string name, Color tint, int burst, float size, float life, float speed, float rise = -0.05f, float rate = 0, bool loop = false, float radius = 0.3f, bool additive = false)
            => Add(t, new P { name = name, mat = Mat("Smoke" + Key(tint) + (additive ? "A" : ""), "smoke", tint, additive, 1f), size = size, sizeMax = size * 1.4f, speed = speed * 0.4f, speedMax = speed, life = life, lifeMax = life * 1.3f, burst = burst, rate = rate, loop = loop, gravity = rise, shapeRadius = radius, over = Mono(0.12f, 0.4f), sizeCurve = new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(1, 1.5f)), spin = 40f, noise = 0.35f });

        static string Key(Color c) => $"{(int)(c.r * 10)}_{(int)(c.g * 10)}_{(int)(c.b * 10)}";

        static void Ring(GameObject root, string name, Color tint, bool additive, float size, float life, float grow, bool flat = true, float alpha = 1f)
            => Quad(root, name, Mat("Ring" + Key(tint) + (additive ? "A" : "N"), "ring", tint, additive, 1.2f), size, flat, life, grow, null, alpha);

        // ================================================================== Lich

        static void Lich()
        {
            // Gathering glow at the staff while the cast winds up.
            var g = Root_("NecroticCharge");
            Glow(g.transform, "Glow", NecroGreen, 0.9f, 0.5f, rate: 6, loop: true, curve: Pop);
            Add(g.transform, new P { name = "Motes", mat = Mat("Spark" + Key(NecroGreen), "soft", NecroGreen, true, 1.5f), size = 0.07f, life = 0.7f, rate = 22, loop = true, shape = ParticleSystemShapeType.Sphere, shapeRadius = 0.7f, thickness = 0f, radial = -1.4f, over = Mono(0.1f, 0.6f), sizeCurve = Shrink, world = false });
            AddLight(g, NecroGreen, 1.6f, 4f, Vector3.zero);
            Save(g, "NecroticCharge");

            // The homing orb: obsidian core, necrotic rim, glow, drifting runes, a ribbon and a trail of sparks.
            var b = Root_("NecroticBolt");
            var core = new GameObject("Core"); core.transform.SetParent(b.transform, false); core.transform.localScale = Vector3.one * 0.3f;
            core.AddComponent<MeshFilter>().sharedMesh = Orb();
            var cr = core.AddComponent<MeshRenderer>();
            cr.sharedMaterial = Solid("ObsidianNecrotic", new Color(0.015f, 0.02f, 0.03f), NecroGreen, 2.2f, new Color(0.02f, 0.25f, 0.15f), 0.9f);
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Glow(b.transform, "Halo", NecroGreen, 1.5f, 0.45f, rate: 14, loop: true, curve: Pop, intensity: 1.1f);
            Add(b.transform, new P { name = "Runes", mat = Mat("RuneGreen", "rune", NecroGreen, true, 1.6f), size = 0.32f, sizeMax = 0.5f, life = 0.9f, rate = 9, loop = true, shape = ParticleSystemShapeType.Sphere, shapeRadius = 0.5f, thickness = 1f, speed = 0.1f, over = Mono(0.15f, 0.5f), spin = 120f, sizeCurve = Shrink, world = true });
            Sparks(b.transform, "Trail Sparks", NecroCyan, 0, 0.6f, 0.07f, 0.7f, 0.8f, 45, true);
            Smoke(b.transform, "Soot", new Color(0.02f, 0.05f, 0.04f, 0.9f), 0, 0.5f, 0.8f, 0.2f, 0.1f, 16, true, 0.12f);
            var tr = b.AddComponent<TrailRenderer>();
            tr.time = 0.5f; tr.minVertexDistance = 0.05f; tr.widthCurve = new AnimationCurve(new Keyframe(0, 0.3f), new Keyframe(1, 0f));
            tr.sharedMaterial = Mat("RibbonGreen", "soft", NecroGreen, true, 1.4f);
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(new Color(0.7f, 1f, 0.9f), 0), new GradientColorKey(new Color(0.1f, 0.9f, 0.5f), 0.4f), new GradientColorKey(new Color(0.02f, 0.2f, 0.3f), 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0, 1) });
            tr.colorGradient = gradient; tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            AddLight(b, NecroGreen, 3f, 6.5f, Vector3.zero);
            Save(b, "NecroticBolt");

            var i = Root_("NecroticImpact");
            Glow(i.transform, "Flash", NecroGreen, 3.2f, 0.28f, burst: 1);
            Sparks(i.transform, "Shards", NecroCyan, 26, 9f, 0.09f, 0.55f, 7f);
            Smoke(i.transform, "Smoke", new Color(0.03f, 0.08f, 0.06f, 0.85f), 9, 1.4f, 1.3f, 1.6f, 0.15f);
            Add(i.transform, new P { name = "Runes", mat = Mat("RuneGreen", "rune", NecroGreen, true, 1.6f), size = 0.5f, sizeMax = 0.8f, life = 0.9f, burst = 7, loop = false, speed = 2.5f, speedMax = 4f, over = Mono(0.1f, 0.5f), spin = 160f, sizeCurve = Shrink });
            Ring(i, "Ring", NecroGreen, true, 1.0f, 0.5f, 3.4f, true);
            AddLight(i, NecroGreen, 5f, 9f, Vector3.up * 0.3f, 0.5f);
            Save(i, "NecroticImpact");

            // Graveyard Zone: runes spin on the ground and cracked earth glows, with embers rising. Scales with the radius.
            var r = Root_("GraveyardRunes");
            Add(r.transform, new P { name = "Rune Disc", mat = Mat("RuneGreen", "rune", NecroGreen, true, 1.7f), size = 2.1f, life = 4f, rate = 2.5f, loop = true, noShape = true, horizontal = true, randomRotate = false, spin = 25f, over = Mono(0.2f, 0.8f), pos = Vector3.up * 0.12f, world = false });
            Add(r.transform, new P { name = "Cracks", mat = Mat("CrackGreen", "crack", NecroGreen, true, 1.2f), size = 2.15f, life = 2.2f, rate = 1.5f, loop = true, noShape = true, horizontal = true, randomRotate = true, over = Mono(0.25f, 0.7f), pos = Vector3.up * 0.1f, world = false });
            Add(r.transform, new P { name = "Embers", mat = Mat("Spark" + Key(NecroGreen), "soft", NecroGreen, true, 1.5f), size = 0.06f, sizeMax = 0.1f, life = 1.4f, rate = 20, loop = true, shape = ParticleSystemShapeType.Circle, shapeRadius = 0.95f, thickness = 1f, speed = 0.7f, speedMax = 1.2f, over = Mono(0.1f, 0.6f), sizeCurve = Shrink, shapeAngle = 0, rot = new Vector3(-90, 0, 0) });
            AddLight(r, NecroGreen, 2.2f, 3.2f, Vector3.up * 0.5f);
            Save(r, "GraveyardRunes");

            // Eruption: spectral spikes burst out of the circle in a ring, with dark smoke and rising soul wisps.
            var e = Root_("GraveyardEruption");
            Add(e.transform, new P { name = "Spikes", mat = Solid("SpectralBone", new Color(0.22f, 0.38f, 0.34f), NecroCyan * 0.45f, 2.4f, new Color(0.03f, 0.3f, 0.2f), 0.5f), mesh = Shard(), size = 0.3f, sizeMax = 0.6f, life = 1.3f, burst = 18, loop = false, shape = ParticleSystemShapeType.Circle, shapeRadius = 0.78f, thickness = 0.35f, speed = 0f, tilt = true, sizeCurve = Spike, shapeAngle = 0, rot = new Vector3(-90, 0, 0), randomRotate = false });
            Add(e.transform, new P { name = "Wisps", mat = Mat("Wisp" + Key(NecroCyan), "soft", NecroCyan, true, 1.3f), size = 0.35f, sizeMax = 0.7f, life = 1.2f, lifeMax = 1.8f, burst = 22, loop = false, shape = ParticleSystemShapeType.Circle, shapeRadius = 0.8f, speed = 1.5f, speedMax = 3.2f, over = Mono(0.1f, 0.5f), sizeCurve = Shrink, noise = 0.8f, shapeAngle = 0, rot = new Vector3(-90, 0, 0) });
            Smoke(e.transform, "Dark Smoke", new Color(0.02f, 0.04f, 0.04f, 0.85f), 12, 1.5f, 1.8f, 1.2f, -0.12f, radius: 0.7f);
            Glow(e.transform, "Flash", NecroGreen, 4.5f, 0.35f, burst: 1, sizeMax: 5f);
            Ring(e, "Ring", NecroGreen, true, 1.1f, 0.6f, 2.1f);
            AddLight(e, NecroGreen, 6f, 10f, Vector3.up * 0.6f, 0.7f);
            Save(e, "GraveyardEruption");

            var t = Root_("SoulTether");
            var lr = t.AddComponent<LineRenderer>();
            lr.positionCount = 18; lr.widthMultiplier = 0.2f; lr.numCornerVertices = 2; lr.alignment = LineAlignment.View;
            lr.sharedMaterial = Mat("TetherGreen", "soft", NecroGreen, true, 1.5f);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.widthCurve = new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.5f, 1f), new Keyframe(1, 0.6f));
            var lg = new Gradient();
            lg.SetKeys(new[] { new GradientColorKey(new Color(0.6f, 1f, 0.9f), 0), new GradientColorKey(new Color(0.2f, 1f, 0.5f), 1) }, new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0.9f, 1) });
            lr.colorGradient = lg;
            t.AddComponent<TetherBeam>();
            AddLight(t, NecroGreen, 1.2f, 4f, Vector3.zero);
            Save(t, "SoulTether");
        }

        // ================================================================== Golem

        static void Golem()
        {
            var tan = new Color(0.52f, 0.42f, 0.3f, 0.85f);
            var dust = Root_("BoulderDust");
            Smoke(dust.transform, "Dust", tan, 12, 1.6f, 1.5f, 2.4f, 0.05f, radius: 0.4f);
            Add(dust.transform, new P { name = "Pebbles", mat = Stone("PebbleGrey", new Color(0.45f, 0.43f, 0.4f)), mesh = Chunk(3), size = 0.12f, sizeMax = 0.26f, life = 1.2f, burst = 10, loop = false, speed = 3f, speedMax = 6f, gravity = 1.6f, shapeAngle = 40f, shape = ParticleSystemShapeType.Cone, rot = new Vector3(-90, 0, 0), spin = 0 });
            Save(dust, "BoulderDust");

            var imp = Root_("BoulderImpact");
            Smoke(imp.transform, "Dust", tan, 18, 2.2f, 1.8f, 3.6f, 0.05f, radius: 0.6f);
            Add(imp.transform, new P { name = "Chunks", mat = Stone("ChunkGrey", new Color(0.42f, 0.4f, 0.38f)), mesh = Chunk(5), size = 0.18f, sizeMax = 0.4f, life = 1.6f, burst = 16, loop = false, speed = 5f, speedMax = 10f, gravity = 2.4f, shape = ParticleSystemShapeType.Cone, shapeAngle = 55f, rot = new Vector3(-90, 0, 0) });
            Glow(imp.transform, "Flash", new Color(2.2f, 1.2f, 0.5f), 3f, 0.2f, burst: 1);
            Ring(imp, "Ring", new Color(0.55f, 0.45f, 0.33f, 0.9f), false, 1.0f, 0.55f, 3.0f);
            AddLight(imp, new Color(2.2f, 1.2f, 0.5f), 3f, 7f, Vector3.up * 0.4f, 0.35f);
            Save(imp, "BoulderImpact");

            var crack = Root_("CrackedEarth");
            Quad(crack, "Scorch", Mat("ScorchDark", "scorch", new Color(0.03f, 0.025f, 0.02f, 0.9f), false), 2f, true, 9f, 1f);
            Quad(crack, "Cracks", Mat("CracksGlow", "crack", new Color(3.2f, 1.2f, 0.25f), true, 1.2f), 2f, true, 3.5f, 1f, null, 1f);
            crack.transform.GetChild(0).localScale = Vector3.one * 2f; crack.transform.GetChild(1).localScale = Vector3.one * 2f;
            foreach (var f in crack.GetComponentsInChildren<VfxFade>()) f.useScale = false;
            Save(crack, "CrackedEarth");

            var spike = Root_("RockSpike");
            var s = new GameObject("Spike"); s.transform.SetParent(spike.transform, false); s.transform.localScale = new Vector3(0.7f, 1.7f, 0.7f); s.transform.localPosition = Vector3.up * 0.2f;
            s.AddComponent<MeshFilter>().sharedMesh = Shard();
            var sr = s.AddComponent<MeshRenderer>(); sr.sharedMaterial = Stone("SpikeRock", new Color(0.36f, 0.33f, 0.3f), 0.15f);
            Smoke(spike.transform, "Dust", tan, 4, 1.1f, 1f, 1.4f, 0.05f, radius: 0.3f);
            var rs = spike.AddComponent<RiseAndSink>(); rs.height = 1.9f; rs.hold = 1.2f;
            Save(spike, "RockSpike");

            var deb = Root_("CrumbleDebris");
            Add(deb.transform, new P { name = "Chunks", mat = Stone("ChunkGrey", new Color(0.42f, 0.4f, 0.38f)), mesh = Chunk(8), size = 0.18f, sizeMax = 0.42f, life = 1.7f, burst = 14, loop = false, speed = 1f, speedMax = 3.5f, gravity = 2.8f, shape = ParticleSystemShapeType.Box, shapeScale = new Vector3(1.6f, 0.4f, 1.6f), world = true });
            Smoke(deb.transform, "Dust", tan, 8, 1.4f, 1.3f, 1.2f, 0.02f, radius: 0.9f);
            Save(deb, "CrumbleDebris");

            Shock("ShockwaveDust", new Color(0.55f, 0.45f, 0.33f, 0.9f), false, new Color(0.5f, 0.4f, 0.3f, 0.7f));
        }

        // ================================================================== Dragons

        static void Shock(string key, Color tint, bool additive, Color? dust = null)
        {
            var w = Root_(key);
            Ring(w, "Ring", tint, additive, 2.0f, 0.65f, 1.0f, true);
            Ring(w, "Ring2", tint, additive, 2.0f, 0.95f, 0.7f, true, 0.55f);
            if (dust.HasValue) Smoke(w.transform, "Dust Wave", dust.Value, 22, 1.2f, 0.9f, 7f, 0.05f, radius: 0.4f);
            if (additive) Sparks(w.transform, "Sparks", tint, 24, 8f, 0.08f, 0.7f, 2f);
            AddLight(w, additive ? tint : new Color(1f, 0.8f, 0.5f), 2.5f, 8f, Vector3.up * 0.5f, 0.4f);
            Save(w, key);
        }

        static void Fireball(string key, Color glow, Color rim, Color emission, Color baseColor, string trailMat)
        {
            var b = Root_(key);
            var core = new GameObject("Core"); core.transform.SetParent(b.transform, false); core.transform.localScale = Vector3.one * 0.38f;
            core.AddComponent<MeshFilter>().sharedMesh = Orb();
            var cr = core.AddComponent<MeshRenderer>(); cr.sharedMaterial = Solid(key + "Core", baseColor, rim, 1.8f, emission, 0.9f);
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Glow(b.transform, "Halo", glow, 1.8f, 0.45f, rate: 16, loop: true, curve: Pop, intensity: 1.1f);
            Add(b.transform, new P { name = "Flames", mat = Mat("Flame" + Key(glow), "smoke", glow, true, 1.4f), size = 0.7f, sizeMax = 1.1f, life = 0.5f, rate = 40, loop = true, speed = 0.4f, over = Mono(0.1f, 0.4f), sizeCurve = Shrink, spin = 90f, noise = 0.5f, shapeRadius = 0.2f });
            Sparks(b.transform, "Trail Sparks", glow, 0, 0.8f, 0.08f, 0.7f, 0.5f, 50, true);
            var tr = b.AddComponent<TrailRenderer>();
            tr.time = 0.45f; tr.minVertexDistance = 0.05f; tr.widthCurve = new AnimationCurve(new Keyframe(0, 0.42f), new Keyframe(1, 0f));
            tr.sharedMaterial = Mat(trailMat, "soft", glow, true, 1.3f); tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(Mathf.Clamp01(glow.r / 4), Mathf.Clamp01(glow.g / 4), Mathf.Clamp01(glow.b / 4)), 0.5f), new GradientColorKey(new Color(0.1f, 0.05f, 0.2f), 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0, 1) });
            tr.colorGradient = g;
            AddLight(b, glow, 3.2f, 7f, Vector3.zero);
            Save(b, key);
        }

        static void Impact(string key, Color glow, Color smokeColor, float flash, float shake = 0f)
        {
            var i = Root_(key);
            Glow(i.transform, "Flash", glow, flash, 0.3f, burst: 1);
            Sparks(i.transform, "Sparks", glow, 30, 10f, 0.1f, 0.6f, 6f);
            Smoke(i.transform, "Smoke", smokeColor, 9, 1.5f, 1.4f, 1.8f, 0.12f);
            Ring(i, "Ring", glow, true, 1f, 0.5f, 3.2f, true);
            AddLight(i, glow, 5f, 9f, Vector3.up * 0.3f, 0.5f);
            Save(i, key);
        }

        static void Zone(string key, Color flame, Color smokeTint, Color lightColor, float flameSize)
        {
            var z = Root_(key);
            Add(z.transform, new P { name = "Flames", mat = Mat("Flame" + Key(flame), "smoke", flame, true, 1.5f), size = flameSize, sizeMax = flameSize * 1.5f, life = 1.0f, lifeMax = 1.5f, rate = 46, loop = true, shape = ParticleSystemShapeType.Circle, shapeRadius = 0.8f, thickness = 1f, speed = 1.0f, speedMax = 2.0f, over = G(Color.white, new Color(0.8f, 0.7f, 0.9f), new Color(0.2f, 0.1f, 0.3f), 0.12f, 0.45f), sizeCurve = Shrink, spin = 60f, noise = 0.45f, shapeAngle = 0, rot = new Vector3(-90, 0, 0), world = true });
            Add(z.transform, new P { name = "Embers", mat = Mat("Spark" + Key(flame), "soft", flame, true, 1.5f), size = 0.05f, sizeMax = 0.1f, life = 1.6f, rate = 14, loop = true, shape = ParticleSystemShapeType.Circle, shapeRadius = 0.85f, speed = 1.4f, speedMax = 2.6f, over = Mono(0.1f, 0.6f), sizeCurve = Shrink, shapeAngle = 0, rot = new Vector3(-90, 0, 0), noise = 0.6f });
            Smoke(z.transform, "Smoke", smokeTint, 0, 1.1f, 1.8f, 0.8f, -0.15f, 7, true, 0.7f);
            AddLight(z, lightColor, 2f, 5f, Vector3.up * 0.6f);
            Save(z, key);
        }

        static void Slash(string key, Color tint, bool flat, Vector3 euler, float size)
        {
            var s = Root_(key);
            var material = Mat("Slash" + Key(tint), "slash", tint, true, 1.5f);
            Quad(s, "Arc", material, size, flat, 0.38f, 1.15f, euler);
            Quad(s, "Arc Echo", material, size * 0.82f, flat, 0.26f, 1.05f, euler, 0.7f);
            Sparks(s.transform, "Sparks", tint, 22, 8f, 0.08f, 0.5f, 3f, 0, false, ParticleSystemShapeType.Cone, 0.6f);
            AddLight(s, tint, 3.5f, 7f, Vector3.up * 0.2f, 0.35f);
            Save(s, key);
        }

        static void Dragons()
        {
            // --- Nightmare
            var fissure = Root_("MagmaFissure");
            Add(fissure.transform, new P { name = "Magma", mat = Mat("MagmaGlow", "crack", Fire, true, 1.6f), size = 1.1f, sizeMax = 1.7f, life = 0.9f, rate = 14, loop = true, shape = ParticleSystemShapeType.Sphere, shapeRadius = 0.9f, thickness = 0f, over = Mono(0.15f, 0.5f), sizeCurve = Pop, spin = 30f, world = false });
            Add(fissure.transform, new P { name = "Heat", mat = Mat("Flame" + Key(Fire), "smoke", Fire, true, 1.4f), size = 0.6f, sizeMax = 1f, life = 0.7f, rate = 22, loop = true, shape = ParticleSystemShapeType.Sphere, shapeRadius = 0.9f, thickness = 0f, speed = 0.6f, over = G(new Color(1, 0.9f, 0.5f), new Color(1, 0.4f, 0.1f), new Color(0.3f, 0.05f, 0.02f)), sizeCurve = Shrink, noise = 0.4f });
            Sparks(fissure.transform, "Embers", Fire, 0, 1.6f, 0.05f, 1.2f, -0.2f, 28, true, ParticleSystemShapeType.Sphere, 0.9f);
            AddLight(fissure, Fire, 2.6f, 6.5f, Vector3.zero);
            Save(fissure, "MagmaFissure");

            var trail = Root_("DirtTrail");
            Smoke(trail.transform, "Dust", new Color(0.4f, 0.3f, 0.2f, 0.8f), 0, 1.0f, 1.1f, 1.0f, 0.05f, 55, true, 0.7f);
            Add(trail.transform, new P { name = "Clods", mat = Stone("Clod", new Color(0.26f, 0.19f, 0.12f)), mesh = Chunk(11), size = 0.1f, sizeMax = 0.24f, life = 1f, rate = 18, loop = true, speed = 1.5f, speedMax = 4f, gravity = 2f, shape = ParticleSystemShapeType.Cone, shapeAngle = 35f, rot = new Vector3(-60, 180, 0) });
            Sparks(trail.transform, "Scrape Sparks", Fire, 0, 3f, 0.05f, 0.4f, 3f, 30, true, ParticleSystemShapeType.Cone, 0.3f);
            Save(trail, "DirtTrail");

            var crater = Root_("FieryCrater");
            Quad(crater, "Scorch", Mat("ScorchDark", "scorch", new Color(0.03f, 0.025f, 0.02f, 0.9f), false), 2.4f, true, 10f, 1f).GetComponent<VfxFade>().useScale = false;
            Quad(crater, "Cracks", Mat("CracksGlow", "crack", new Color(3.2f, 1.2f, 0.25f), true, 1.2f), 2.4f, true, 4f, 1f).GetComponent<VfxFade>().useScale = false;
            Glow(crater.transform, "Flash", Fire, 5.5f, 0.35f, burst: 1);
            Sparks(crater.transform, "Embers", Fire, 44, 9f, 0.09f, 1.2f, 3f, 0, false, ParticleSystemShapeType.Cone, 0.8f);
            Smoke(crater.transform, "Smoke Column", new Color(0.05f, 0.04f, 0.04f, 0.85f), 9, 2f, 2.4f, 1.4f, -0.22f, radius: 0.8f);
            Add(crater.transform, new P { name = "Flames", mat = Mat("Flame" + Key(Fire), "smoke", Fire, true, 1.5f), size = 1.4f, sizeMax = 2.2f, life = 0.8f, burst = 14, loop = false, shape = ParticleSystemShapeType.Circle, shapeRadius = 0.8f, speed = 2.4f, speedMax = 4f, over = G(new Color(1, 0.9f, 0.5f), new Color(1, 0.4f, 0.1f), new Color(0.2f, 0.05f, 0.02f)), sizeCurve = Shrink, noise = 0.5f, shapeAngle = 0, rot = new Vector3(-90, 0, 0) });
            AddLight(crater, Fire, 7f, 13f, Vector3.up * 0.5f, 1.1f);
            Save(crater, "FieryCrater");

            Shock("ShockwaveEmber", Fire, true, null);

            var roar = Root_("RoarWave");
            Ring(roar, "Wave", Fire, true, 2.0f, 0.9f, 1.0f, true);
            Ring(roar, "Wave 2", new Color(2f, 0.9f, 0.3f), true, 2.0f, 1.2f, 0.8f, true, 0.7f);
            Ring(roar, "Vertical Ripple", new Color(1.5f, 0.7f, 0.3f), true, 2.0f, 0.8f, 0.9f, false, 0.45f);
            Sparks(roar.transform, "Embers", Fire, 60, 9f, 0.07f, 1.1f, -0.3f, 0, false, ParticleSystemShapeType.Circle, 0.2f);
            AddLight(roar, Fire, 3f, 9f, Vector3.up * 0.7f, 0.7f);
            Save(roar, "RoarWave");

            var eb = Root_("EmberBurst");
            Sparks(eb.transform, "Embers", Fire, 70, 7f, 0.07f, 1.5f, -0.25f, 0, false, ParticleSystemShapeType.Sphere, 0.3f);
            Glow(eb.transform, "Flash", Fire, 3.5f, 0.3f, burst: 1);
            Smoke(eb.transform, "Smoke", new Color(0.06f, 0.05f, 0.05f, 0.8f), 7, 1.8f, 1.6f, 1.6f, -0.12f);
            Save(eb, "EmberBurst");

            var sheen = Root_("IronSheen");
            Sparks(sheen.transform, "Glints", White, 0, 0.4f, 0.04f, 0.35f, 0f, 30, true, ParticleSystemShapeType.Sphere, 1.4f);
            Add(sheen.transform, new P { name = "Shimmer", mat = Mat("Shimmer", "soft", new Color(1.4f, 1.6f, 2.2f), true, 1.2f), size = 0.5f, sizeMax = 0.9f, life = 0.5f, rate = 8, loop = true, shape = ParticleSystemShapeType.Sphere, shapeRadius = 1.3f, thickness = 0f, over = Mono(0.3f, 0.4f), sizeCurve = Pop, world = false });
            Save(sheen, "IronSheen");

            var ss = Root_("ShieldSpark");
            Glow(ss.transform, "Flash", new Color(3f, 2.6f, 1.6f), 2.2f, 0.18f, burst: 1);
            Sparks(ss.transform, "Sparks", new Color(4f, 3.2f, 1.5f), 36, 12f, 0.07f, 0.45f, 5f, 0, false, ParticleSystemShapeType.Cone, 0.1f);
            AddLight(ss, new Color(3f, 2.4f, 1.2f), 3f, 5f, Vector3.zero, 0.25f);
            Save(ss, "ShieldSpark");

            Slash("ClawImpact", new Color(4f, 3.2f, 1f), false, new Vector3(0, 0, 25), 2.4f);

            // --- Soul Eater
            Fireball("SoulFireball", Violet, new Color(2.6f, 0.9f, 5f), new Color(0.6f, 0.2f, 1.4f), new Color(0.04f, 0.02f, 0.08f), "RibbonViolet");
            Impact("SoulFireImpact", Violet, new Color(0.08f, 0.03f, 0.14f, 0.85f), 4.2f);
            Zone("CursedFlame", Violet, new Color(0.06f, 0.03f, 0.12f, 0.7f), Violet, 0.9f);
            Slash("TailSlashArc", Violet, true, Vector3.zero, 2.6f);

            // --- Terror Bringer
            Zone("BurningGround", Fire, new Color(0.08f, 0.06f, 0.05f, 0.7f), Fire, 0.9f);
            var wing = Root_("WingTrail");
            var wt = wing.AddComponent<TrailRenderer>();
            wt.time = 0.55f; wt.minVertexDistance = 0.08f; wt.widthCurve = new AnimationCurve(new Keyframe(0, 0.7f), new Keyframe(1, 0f));
            wt.sharedMaterial = Mat("WindRibbon", "soft", new Color(1.6f, 2.2f, 3f), true, 1.3f); wt.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var wg = new Gradient();
            wg.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(0.6f, 0.85f, 1f), 1) }, new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0, 1) });
            wt.colorGradient = wg;
            Sparks(wing.transform, "Streaks", new Color(1.6f, 2.2f, 3f), 0, 1f, 0.05f, 0.5f, 0f, 40, true, ParticleSystemShapeType.Sphere, 0.2f);
            Save(wing, "WingTrail");

            FlameJet("FlameStream", 1.0f, 14f, 130);
            FlameJet("FlameCone", 1.4f, 16f, 190);

            var gale = Root_("GaleCone");
            Add(gale.transform, new P { name = "Streaks", mat = Mat("WindStreak", "soft", new Color(1.8f, 2.4f, 3.2f), true, 1.2f), size = 0.06f, sizeMax = 0.12f, life = 0.7f, lifeMax = 1.1f, burst = 110, loop = false, speed = 14f, speedMax = 26f, shape = ParticleSystemShapeType.Cone, shapeAngle = 38f, shapeRadius = 0.4f, stretch = true, stretchLength = 8f, stretchSpeed = 0.1f, over = Mono(0.05f, 0.5f), rot = Vector3.zero, randomRotate = false });
            Smoke(gale.transform, "Dust", new Color(0.55f, 0.48f, 0.38f, 0.6f), 14, 1.8f, 1.2f, 9f, 0f, radius: 0.5f);
            Ring(gale, "Pressure Ring", new Color(1.4f, 1.9f, 2.6f), true, 1.4f, 0.45f, 4f, false, 0.7f);
            Save(gale, "GaleCone");

            var col = Root_("FireColumn");
            Glow(col.transform, "Flash", Fire, 4.5f, 0.3f, burst: 1);
            Add(col.transform, new P { name = "Pillar", mat = Mat("Flame" + Key(Fire), "smoke", Fire, true, 1.6f), size = 1.4f, sizeMax = 2.2f, life = 0.7f, lifeMax = 1.1f, burst = 48, loop = false, shape = ParticleSystemShapeType.Circle, shapeRadius = 0.55f, speed = 7f, speedMax = 13f, over = G(new Color(1, 0.95f, 0.6f), new Color(1, 0.45f, 0.1f), new Color(0.2f, 0.05f, 0.02f)), sizeCurve = Shrink, noise = 0.35f, shapeAngle = 4f, rot = new Vector3(-90, 0, 0), spin = 40f });
            Sparks(col.transform, "Embers", Fire, 40, 8f, 0.08f, 1.4f, -0.3f, 0, false, ParticleSystemShapeType.Circle, 0.6f);
            Smoke(col.transform, "Smoke", new Color(0.06f, 0.05f, 0.05f, 0.8f), 8, 1.8f, 2f, 1.4f, -0.3f, radius: 0.6f);
            Quad(col, "Scorch", Mat("ScorchDark", "scorch", new Color(0.03f, 0.025f, 0.02f, 0.9f), false), 1.3f, true, 6f, 1f).GetComponent<VfxFade>().useScale = false;
            Ring(col, "Ring", Fire, true, 1.0f, 0.45f, 2.2f, true);
            AddLight(col, Fire, 6f, 11f, Vector3.up * 1f, 0.8f);
            Save(col, "FireColumn");

            Slash("SlashCrimson", Crimson, false, new Vector3(0, 0, -30), 2.8f);
            Slash("SlashGold", Gold, false, new Vector3(0, 0, 35), 2.8f);
            Shock("ShockwaveGold", Gold, true, null);
            Shock("ShockwaveViolet", Violet, true, null);
        }

        static void FlameJet(string key, float size, float speed, int rate)
        {
            var f = Root_(key);
            Add(f.transform, new P { name = "Fire", mat = Mat("Flame" + Key(Fire), "smoke", Fire, true, 1.7f), size = 0.5f * size, sizeMax = 0.9f * size, life = 0.5f, lifeMax = 0.75f, rate = rate, loop = true, shape = ParticleSystemShapeType.Cone, shapeAngle = 10f, shapeRadius = 0.18f * size, speed = speed, speedMax = speed * 1.3f, over = G(new Color(1, 0.95f, 0.65f), new Color(1, 0.5f, 0.12f), new Color(0.25f, 0.06f, 0.03f), 0.06f, 0.45f), sizeCurve = new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(1, 2.4f)), noise = 0.35f, spin = 90f });
            Add(f.transform, new P { name = "Core", mat = Mat("Flame" + Key(Gold), "soft", Gold, true, 1.5f), size = 0.4f * size, life = 0.35f, rate = rate / 2, loop = true, shape = ParticleSystemShapeType.Cone, shapeAngle = 4f, shapeRadius = 0.08f, speed = speed * 1.1f, over = Mono(0.05f, 0.4f), sizeCurve = Grow });
            Smoke(f.transform, "Smoke", new Color(0.07f, 0.06f, 0.05f, 0.6f), 0, 1.0f * size, 1.4f, 3f, -0.2f, 22, true, 0.2f);
            Sparks(f.transform, "Embers", Fire, 0, speed * 0.7f, 0.06f, 0.9f, 1.5f, 30, true, ParticleSystemShapeType.Cone, 0.2f);
            AddLight(f, Fire, 4f, 9f, Vector3.forward * 1.5f);
            Save(f, key);
        }

        static void Shared() { }

        // ================================================================== Golem boulder prop (a physical rock built from the pack's PBR_Rock)

        static void BuildBoulder()
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Mini Legion Rock Golem PBR HP Polyart/Prefabs/PBR_Rock.prefab");
            if (!src) { Debug.LogWarning("PBR_Rock prefab not found; the Golem's boulder will be missing."); return; }
            var root = new GameObject("GolemBoulder");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(src);
            model.transform.SetParent(root.transform, false);
            foreach (var a in model.GetComponentsInChildren<Animator>()) UnityEngine.Object.DestroyImmediate(a);
            EnemyBuilder.MakeUrpRenderers(model, "GolemRock");
            var bounds = new Bounds(model.transform.position, Vector3.zero); bool first = true;
            foreach (var r in model.GetComponentsInChildren<Renderer>()) { if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds); }
            float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            float fit = size > 0.0001f ? 1.35f / size : 1f;
            model.transform.localScale *= fit;
            model.transform.localPosition = -(bounds.center - model.transform.position) * fit;
            var sphere = root.AddComponent<SphereCollider>(); sphere.radius = 0.62f; sphere.enabled = false;
            var obstacle = root.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Capsule; obstacle.radius = 0.7f; obstacle.height = 1.3f; obstacle.carving = true; obstacle.enabled = false;
            Smoke(root.transform, "Dust Trail", new Color(0.5f, 0.42f, 0.32f, 0.5f), 0, 0.9f, 0.8f, 0.4f, 0f, 14, true, 0.5f);
            Save(root, "GolemBoulder");
        }
    }
}
