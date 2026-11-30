using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Small code-built effects (particles, rings, slash arcs) so abilities need no extra art assets.
    /// </summary>
    public static class AbilityVfx
    {
        static Material material;
        public static Material Material => material ? material : material = new Material(Shader.Find("Sprites/Default"));

        public static GameObject MeshObject(string name, Mesh mesh, Transform parent, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        /// <summary>A see-through glow material: additive (light adds up) or ordinary blending.</summary>
        public static Material NewGlow(bool additive, float intensity, float facet = 1f)
        {
            var m = new Material(Resources.Load<Shader>("CombatGodsVfxGlow"));
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_Facet", facet);
            return m;
        }

        /// <summary>Tall four-sided crystal shard with flat facets. No vertex colours, so particle colour applies.</summary>
        public static Mesh Pyramid()
        {
            var top = new Vector3(0, 1.4f, 0); var bottom = new Vector3(0, -0.45f, 0);
            var corners = new[] { new Vector3(0.5f, 0, 0), new Vector3(0, 0, 0.5f), new Vector3(-0.5f, 0, 0), new Vector3(0, 0, -0.5f) };
            var vertices = new Vector3[24]; var triangles = new int[24];
            for (int i = 0; i < 4; i++)
            {
                var a = corners[i]; var b = corners[(i + 1) % 4];
                int v = i * 6;
                vertices[v] = a; vertices[v + 1] = top; vertices[v + 2] = b;
                vertices[v + 3] = b; vertices[v + 4] = bottom; vertices[v + 5] = a;
                for (int j = 0; j < 6; j++) triangles[v + j] = v + j;
            }
            var mesh = new Mesh { name = "Shard" };
            mesh.vertices = vertices; mesh.triangles = triangles;
            mesh.RecalculateNormals();
            return mesh;
        }

        /// <summary>A stopped mesh-particle system ready to be configured; call Play when done.</summary>
        public static ParticleSystem NewParticles(string name, Transform parent, Vector3 localPosition, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.scalingMode = ParticleSystemScalingMode.Local;
            var shape = ps.shape; shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mesh;
            renderer.sharedMaterial = mat;
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.enableGPUInstancing = false; // particle colour then arrives as vertex colour
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        static Mesh blob;
        static Material splatterMaterial;

        static Mesh Blob()
        {
            if (blob) return blob;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            blob = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(temp);
            return blob;
        }

        static Material glowAdd, glowSolid, shardGlow, dustMaterial;
        static Mesh shard, rock;

        /// <summary>Knight's cleave: a layered energy crescent, shards flung off its edge and a flash of light.</summary>
        public static void CleaveSlash(Transform owner, float reach, float arc)
        {
            if (!glowAdd) glowAdd = NewGlow(true, 1f, 0f);       // flat meshes carry their own vertex colours
            if (!glowSolid) glowSolid = NewGlow(false, 1.25f, 0f);
            if (!shardGlow) shardGlow = NewGlow(false, 1.3f);
            if (!shard) shard = Pyramid();

            var centre = owner.position + Vector3.up * 0.6f;
            var facing = owner.rotation;
            // Deep purple body for contrast on bright ground, then glowing layers on top.
            Burst(centre, facing, Arc(reach * 0.35f, reach + 0.2f, arc + 30f, new Color(0.25f, 0f, 0.48f, 1f).linear, true, 0.8f), 0.5f, 0.75f, 1.12f, 120f, glowSolid);
            Burst(centre + Vector3.up * 0.04f, facing, Arc(reach * 0.75f, reach + 0.28f, arc + 20f, new Color(0.55f, 0f, 0.85f, 1f).linear, true, 0.75f), 0.4f, 0.75f, 1.15f, 140f, glowSolid);
            Burst(centre + Vector3.up * 0.08f, facing, Arc(reach + 0.1f, reach + 0.3f, arc, new Color(1f, 0.4f, 1f, 0.85f).linear, true), 0.3f, 0.8f, 1.2f, 150f, glowAdd);

            var ps = NewParticles("Cleave Shards", null, Vector3.zero, shard, shardGlow);
            var main = ps.main;
            main.loop = false; main.duration = 0.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.7f;
            main.startRotation3D = true;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = ps.emission; emission.rateOverTime = 0f;
            FadeAndShrink(ps);
            ps.Play();
            const int count = 36;
            for (int i = 0; i < count; i++)
            {
                var dir = facing * Quaternion.Euler(0, Mathf.Lerp(-arc / 2, arc / 2, i / (count - 1f)), 0) * Vector3.forward;
                var swing = Vector3.Cross(Vector3.up, dir); // carried along with the blade
                ps.Emit(new ParticleSystem.EmitParams
                {
                    position = centre + dir * reach * Random.Range(0.8f, 1.1f),
                    velocity = dir * Random.Range(0.8f, 2.6f) + swing * Random.Range(0.5f, 2.5f) + Vector3.up * Random.Range(0.2f, 1.8f),
                    startSize = Random.Range(0.07f, 0.2f),
                    startLifetime = Random.Range(0.25f, 0.65f),
                    rotation3D = Random.insideUnitSphere * 180f,
                    startColor = Color.Lerp(new Color(0.5f, 0f, 0.85f), new Color(1f, 0.3f, 0.95f), Random.value),
                }, 1);
            }

            var flash = new GameObject("Cleave Flash").AddComponent<Light>();
            flash.transform.position = centre + owner.forward * reach * 0.6f + Vector3.up * 0.5f;
            flash.type = LightType.Point; flash.color = new Color(0.75f, 0.15f, 1f);
            flash.range = reach * 3f; flash.shadows = LightShadows.None;
            flash.gameObject.AddComponent<FadingLight>().Setup(flash, 4f, 0.35f);
        }

        /// <summary>
        /// Turtle's fortify: a shockwave and flying pebbles as it slams down, then billowing dust until the
        /// returned system is told to stop emitting. It removes itself afterwards.
        /// </summary>
        public static ParticleSystem FortifyDust(Vector3 position)
        {
            if (!dustMaterial) dustMaterial = NewGlow(false, 1f);
            if (!rock) rock = Rock();
            if (!glowSolid) glowSolid = NewGlow(false, 1.25f, 0f);

            Burst(position + Vector3.up * 0.1f, Quaternion.identity,
                Arc(0.75f, 1.15f, 360f, new Color(0.95f, 0.85f, 0.6f, 0.75f), false), 0.45f, 0.6f, 2.3f, 0f, glowSolid);

            var pebbles = NewParticles("Fortify Pebbles", null, Vector3.zero, rock, dustMaterial);
            pebbles.transform.position = position + Vector3.up * 0.15f;
            var p = pebbles.main;
            p.loop = false; p.duration = 0.2f;
            p.simulationSpace = ParticleSystemSimulationSpace.World;
            p.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            p.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4.5f);
            p.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.17f);
            p.startRotation3D = true;
            p.startRotationX = p.startRotationY = p.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            p.startColor = new ParticleSystem.MinMaxGradient(new Color(0.36f, 0.27f, 0.17f), new Color(0.62f, 0.52f, 0.36f));
            p.gravityModifier = 1.8f;
            p.stopAction = ParticleSystemStopAction.Destroy;
            var pe = pebbles.emission; pe.rateOverTime = 0f; pe.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
            var ps = pebbles.shape; ps.enabled = true; ps.shapeType = ParticleSystemShapeType.Cone; ps.angle = 55f; ps.radius = 0.8f;
            ps.rotation = new Vector3(-90f, 0f, 0f);
            pebbles.Play();

            var dust = NewParticles("Fortify Dust", null, Vector3.zero, rock, dustMaterial);
            dust.transform.position = position + Vector3.up * 0.15f;
            var m = dust.main;
            m.loop = true; m.duration = 1f;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.3f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.72f, 0.62f, 0.45f, 0.65f), new Color(0.95f, 0.88f, 0.7f, 0.55f));
            m.maxParticles = 150;
            m.stopAction = ParticleSystemStopAction.Destroy;
            var emission = dust.emission; emission.rateOverTime = 40f; emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 30) });
            var shape = dust.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1f; shape.radiusThickness = 0.15f; shape.rotation = new Vector3(90f, 0f, 0f);
            var velocity = dust.velocityOverLifetime;
            velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.15f, 0.6f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var size = dust.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.6f));
            var colour = dust.colorOverLifetime; colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            dust.Play();
            return dust;
        }

        // ---------------------------------------------------------------- Combat upgrades
        static Material sparkMaterial;

        static void SparkAssets()
        {
            if (!sparkMaterial) sparkMaterial = NewGlow(false, 1.6f);
            if (!shard) shard = Pyramid();
        }

        /// <summary>A quick spray of bright shards: impacts, bounces, parries.</summary>
        public static void Sparks(Vector3 position, Color color, int count)
        {
            SparkAssets();
            var ps = NewParticles("Sparks Burst", null, Vector3.zero, shard, sparkMaterial);
            ps.transform.position = position;
            var m = ps.main;
            m.loop = false; m.duration = 0.2f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.15f);
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.55f));
            m.gravityModifier = 1f; m.stopAction = ParticleSystemStopAction.Destroy;
            var e = ps.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var s = ps.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.15f;
            FadeAndShrink(ps);
            ps.Play();
        }

        static void Flash(Vector3 position, Color color, float intensity, float range, float life)
        {
            var flash = new GameObject("Ability Flash").AddComponent<Light>();
            flash.transform.position = position;
            flash.type = LightType.Point; flash.color = color;
            flash.range = range; flash.shadows = LightShadows.None;
            flash.gameObject.AddComponent<FadingLight>().Setup(flash, intensity, life);
        }

        public static void ShockBurst(Vector3 position)
        {
            Sparks(position + Vector3.up * 0.6f, new Color(1f, 0.65f, 0.15f), 60);
            Flash(position + Vector3.up * 1.2f, new Color(1f, 0.6f, 0.15f), 7f, 8f, 0.6f);
        }

        /// <summary>The Knight's cry: two expanding rings, a column of shards and a flash.</summary>
        public static void WarcryBlast(Vector3 position, float radius)
        {
            if (!glowSolid) glowSolid = NewGlow(false, 1.25f, 0f);
            if (!glowAdd) glowAdd = NewGlow(true, 1f, 0f);
            Burst(position + Vector3.up * 0.15f, Quaternion.identity,
                Arc(0.7f, 1f, 360f, new Color(1f, 0.2f, 0.75f, 0.9f).linear, false), 0.7f, 0.6f, radius, 0f, glowSolid);
            Burst(position + Vector3.up * 0.9f, Quaternion.identity,
                Arc(0.85f, 1f, 360f, new Color(0.75f, 0.3f, 1f, 0.8f).linear, false), 0.55f, 0.5f, radius * 0.7f, 0f, glowAdd);
            Sparks(position + Vector3.up * 1.4f, new Color(0.85f, 0.2f, 1f), 45);
            Flash(position + Vector3.up * 1.5f, new Color(0.9f, 0.2f, 1f), 7f, 7f, 0.7f);
        }

        /// <summary>Shards spiralling inward around the owner while the vortex pulls.</summary>
        public static ParticleSystem VortexSwirl(Transform owner, float radius)
        {
            SparkAssets();
            var ps = NewParticles("Vortex Swirl", owner, new Vector3(0, 0.35f, 0), shard, sparkMaterial);
            var m = ps.main;
            m.loop = true; m.duration = 1f; m.simulationSpace = ParticleSystemSimulationSpace.Local;
            m.startLifetime = 0.75f; m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0f, 0.9f), new Color(1f, 0.4f, 1f));
            m.maxParticles = 200; m.stopAction = ParticleSystemStopAction.Destroy;
            var e = ps.emission; e.rateOverTime = 110f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
            var s = ps.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Circle;
            s.radius = radius * 0.9f; s.radiusThickness = 0.3f; s.rotation = new Vector3(90f, 0f, 0f);
            var v = ps.velocityOverLifetime;
            v.enabled = true; v.space = ParticleSystemSimulationSpace.Local;
            var zero = new ParticleSystem.MinMaxCurve(0f, 0f);
            v.x = zero; v.y = new ParticleSystem.MinMaxCurve(0.2f, 0.9f); v.z = zero;
            v.orbitalX = zero; v.orbitalY = new ParticleSystem.MinMaxCurve(2f, 3f); v.orbitalZ = zero;
            v.radial = new ParticleSystem.MinMaxCurve(-radius * 1.2f, -radius * 0.9f);
            FadeAndShrink(ps);
            ps.Play();
            return ps;
        }

        /// <summary>A dark energy bolt: violet comet with a trail, for the Knight's reflected shots.</summary>
        public static void DressDarkBolt(Transform bolt)
        {
            BeamMaterials();
            Spindle("Core", bolt, 0.09f, 0.3f, 0.8f, beamCore, new Color(1f, 0.75f, 1f, 1f));
            Spindle("Body", bolt, 0.2f, 0.45f, 1.5f, beamCore, new Color(0.42f, 0f, 0.8f, 0.85f));
            Spindle("Glow", bolt, 0.34f, 0.55f, 1.2f, beamHalo, new Color(0.7f, 0.05f, 1f, 0.3f));
            var light = new GameObject("Glow Light").AddComponent<Light>();
            light.transform.SetParent(bolt, false);
            light.type = LightType.Point; light.color = new Color(0.75f, 0.15f, 1f);
            light.intensity = 3.5f; light.range = 4.5f; light.shadows = LightShadows.None;
        }

        /// <summary>A turning low-poly energy sphere with shards, shown while the Deflecting Veil is up. Destroy to end it.</summary>
        public static GameObject Veil(Transform owner)
        {
            SparkAssets();
            if (!glowSolid) glowSolid = NewGlow(false, 1.25f, 0f);
            if (!veilFill) veilFill = NewGlow(false, 1f, 1f);
            if (!veilEdge) veilEdge = NewGlow(true, 1.6f, 0f);
            var root = new GameObject("Deflecting Veil");
            root.transform.SetParent(owner, false);
            root.transform.localPosition = Vector3.up * 0.85f;
            Shell(root.transform, "Veil Faces", LowPoly.Sphere(1, 1.25f, new Color(0.35f, 0f, 0.65f, 0.28f).linear), veilFill);
            Shell(root.transform, "Veil Edges", LowPoly.Wire(1, 1.26f, 0.045f, new Color(0.8f, 0.25f, 1f, 0.95f).linear), veilEdge);
            root.AddComponent<SpinAndPulse>();
            var light = root.AddComponent<Light>();
            light.type = LightType.Point; light.color = new Color(0.65f, 0.1f, 1f);
            light.intensity = 3.5f; light.range = 4.5f; light.shadows = LightShadows.None;

            var ps = NewParticles("Veil Shards", root.transform, Vector3.zero, shard, sparkMaterial);
            var m = ps.main;
            m.loop = true; m.prewarm = true; m.duration = 1f; m.simulationSpace = ParticleSystemSimulationSpace.Local;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f); m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.1f, 0f, 0.18f), new Color(0.55f, 0.05f, 0.85f));
            var e = ps.emission; e.rateOverTime = 70f;
            var s = ps.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 1.05f; s.radiusThickness = 0.05f;
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.Local;
            var zero = new ParticleSystem.MinMaxCurve(0f, 0f);
            v.x = zero; v.y = new ParticleSystem.MinMaxCurve(0.3f, 0.8f); v.z = zero;
            v.orbitalX = zero; v.orbitalY = new ParticleSystem.MinMaxCurve(1.5f, 2.5f); v.orbitalZ = zero;
            FadeAndShrink(ps);
            ps.Play();
            return root;
        }

        static Material veilFill, veilEdge, shatterMaterial;

        static void Shell(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = MeshObject(name, mesh, parent, Vector3.zero);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<OwnedMesh>().mesh = mesh;
        }

        /// <summary>Big glowing polyhedra flung out of an energy explosion, with a bright flash.</summary>
        public static void Shatter(Vector3 position, float radius)
        {
            if (!shatterMaterial) shatterMaterial = NewGlow(false, 2.2f);
            if (!rock) rock = Rock();
            var ps = NewParticles("Energy Shatter", null, Vector3.zero, rock, shatterMaterial);
            ps.transform.position = position;
            var m = ps.main;
            m.loop = false; m.duration = 0.2f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(radius, radius * 3f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.45f);
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0f, 0.9f), new Color(1f, 0.45f, 1f));
            m.stopAction = ParticleSystemStopAction.Destroy;
            var e = ps.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 34) });
            var s = ps.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.3f;
            FadeAndShrink(ps);
            ps.Play();
            Flash(position, new Color(0.8f, 0.2f, 1f), 8f, radius * 3f, 0.45f);
        }

        static ParticleSystem Motes(string name, Transform parent, Vector3 position, Color a, Color b)
        {
            SparkAssets();
            var ps = NewParticles(name, parent, Vector3.zero, shard, sparkMaterial);
            ps.transform.position = position;
            var m = ps.main;
            m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.17f);
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(a, b);
            m.stopAction = ParticleSystemStopAction.Destroy;
            return ps;
        }

        /// <summary>Acid shards drawn into the Slime's core while it charges. Destroy the object to end it.</summary>
        public static GameObject SiphonCharge(Transform owner)
        {
            var ps = Motes("Siphon Charge", owner, owner.position + Vector3.up * 0.4f,
                new Color(0.45f, 1f, 0.1f), new Color(1f, 0.85f, 0.15f));
            var m = ps.main; m.loop = true; m.startLifetime = 0.45f;
            var e = ps.emission; e.rateOverTime = 55f;
            var s = ps.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 1.3f; s.radiusThickness = 0.1f;
            var v = ps.velocityOverLifetime; v.enabled = true;
            v.radial = new ParticleSystem.MinMaxCurve(-2.8f);
            FadeAndShrink(ps);
            var light = ps.gameObject.AddComponent<Light>();
            light.type = LightType.Point; light.color = new Color(0.65f, 1f, 0.2f);
            light.intensity = 4f; light.range = 3.5f; light.shadows = LightShadows.None;
            ps.Play();
            return ps.gameObject;
        }

        /// <summary>Stolen life: green shards streaming from the victim back to the Slime.</summary>
        public static void Siphon(Vector3 from, Vector3 to)
        {
            var ps = Motes("Siphon Stream", null, from, new Color(0.35f, 1f, 0.15f), new Color(0.95f, 1f, 0.35f));
            var m = ps.main; m.loop = false; m.duration = 0.2f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = 0.45f;
            var e = ps.emission; e.rateOverTime = 0f;
            ps.Play();
            var travel = to - from;
            for (int i = 0; i < 28; i++)
            {
                float life = Random.Range(0.28f, 0.55f);
                var start = from + Random.insideUnitSphere * 0.35f;
                ps.Emit(new ParticleSystem.EmitParams
                {
                    position = start, velocity = (to - start) / life, startLifetime = life,
                    startSize = Random.Range(0.08f, 0.18f),
                }, 1);
            }
            Flash(to, new Color(0.5f, 1f, 0.2f), 5f, 4f, 0.5f);
        }

        /// <summary>The blast of air from jaws snapping shut: pale rings and streaks racing outward.</summary>
        public static void WindBurst(Vector3 position, Quaternion facing, float radius)
        {
            if (!glowSolid) glowSolid = NewGlow(false, 1.25f, 0f);
            for (int i = 0; i < 3; i++)
                Burst(position + Vector3.up * (0.15f + i * 0.35f), facing,
                    Arc(0.82f, 1f, 190f - i * 30f, new Color(0.85f, 0.95f, 1f, 0.7f - i * 0.15f).linear, true, 0.15f),
                    0.35f + i * 0.08f, 0.6f, radius * (1f - i * 0.18f), 0f, glowSolid);
            var ps = Motes("Wind Streaks", null, position + Vector3.up * 0.55f,
                new Color(0.75f, 0.9f, 1f, 0.85f), new Color(1f, 1f, 1f, 0.7f));
            var m = ps.main; m.loop = false; m.duration = 0.2f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            var e = ps.emission; e.rateOverTime = 0f;
            ps.Play();
            for (int i = 0; i < 46; i++)
            {
                var dir = facing * Quaternion.Euler(Random.Range(-8f, 4f), Random.Range(-70f, 70f), 0) * Vector3.forward;
                ps.Emit(new ParticleSystem.EmitParams
                {
                    position = position + Vector3.up * Random.Range(0.15f, 1f) + dir * 0.5f,
                    velocity = dir * Random.Range(radius * 1.5f, radius * 2.8f), startSize = Random.Range(0.07f, 0.18f),
                }, 1);
            }
        }

        /// <summary>Embers sucked into the Turtle's mouth while it winds up.</summary>
        public static ParticleSystem GatheringEmbers(Transform parent)
        {
            var ps = Motes("Maw Embers", parent, parent.position, new Color(1f, 0.25f, 0f), new Color(1f, 0.8f, 0.2f));
            var m = ps.main; m.loop = true; m.startLifetime = 0.5f; m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            var e = ps.emission; e.rateOverTime = 60f;
            var s = ps.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 1.4f; s.radiusThickness = 0.1f;
            var v = ps.velocityOverLifetime; v.enabled = true; v.radial = new ParticleSystem.MinMaxCurve(-2.8f);
            FadeAndShrink(ps);
            ps.Play();
            return ps;
        }

        /// <summary>A system of tumbling low-poly stones; the caller emits each one.</summary>
        public static ParticleSystem RubbleSystem(string name, float gravity)
        {
            if (!dustMaterial) dustMaterial = NewGlow(false, 1f);
            if (!rock) rock = Rock();
            var ps = NewParticles(name, null, Vector3.zero, rock, dustMaterial);
            var m = ps.main;
            m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.gravityModifier = gravity; m.maxParticles = 300;
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var e = ps.emission; e.rateOverTime = 0f;
            var spin = ps.rotationOverLifetime; spin.enabled = true; spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-4f, 4f); spin.y = new ParticleSystem.MinMaxCurve(-4f, 4f); spin.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.15f, 1f), new Keyframe(0.8f, 0.9f), new Keyframe(1f, 0f)));
            ps.Play();
            return ps;
        }

        /// <summary>The weight of the bite landing: dark rolling dust, forward sparks, a ground ring and a flash.</summary>
        public static void BiteImpact(Vector3 position, Quaternion facing)
        {
            if (!dustMaterial) dustMaterial = NewGlow(false, 1f);
            if (!rock) rock = Rock();
            if (!glowSolid) glowSolid = NewGlow(false, 1.25f, 0f);
            var ground = position; ground.y -= 0.65f;

            var dust = NewParticles("Bite Dust", null, Vector3.zero, rock, dustMaterial);
            dust.transform.position = ground;
            var m = dust.main;
            m.loop = false; m.duration = 0.2f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.95f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.13f, 0.09f, 0.12f, 0.9f), new Color(0.34f, 0.24f, 0.24f, 0.75f));
            m.stopAction = ParticleSystemStopAction.Destroy;
            var e = dust.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 34) });
            var s = dust.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Circle;
            s.radius = 0.6f; s.rotation = new Vector3(90f, 0f, 0f);
            var drag = dust.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 3.5f;
            var size = dust.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.35f, 1.2f), new Keyframe(1f, 0f)));
            dust.Play();

            var sparks = Motes("Bite Sparks", null, position, new Color(1f, 0.35f, 0f), new Color(1f, 0.95f, 0.6f));
            var sm = sparks.main; sm.loop = false; sm.duration = 0.2f; sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(4f, 11f); sm.gravityModifier = 1.2f;
            var se = sparks.emission; se.rateOverTime = 0f; se.SetBursts(new[] { new ParticleSystem.Burst(0f, 60) });
            var cone = sparks.shape; cone.enabled = true; cone.shapeType = ParticleSystemShapeType.Cone; cone.angle = 50f; cone.radius = 0.25f;
            sparks.transform.rotation = facing; // thrown the way the bite was going
            FadeAndShrink(sparks);
            sparks.Play();

            Burst(ground + Vector3.up * 0.12f, facing,
                Arc(0.78f, 1f, 360f, new Color(1f, 0.55f, 0.1f, 0.85f).linear, false), 0.4f, 0.4f, 2.8f, 0f, glowSolid);
            Flash(position + Vector3.up * 0.4f, new Color(1f, 0.55f, 0.12f), 9f, 8f, 0.4f);
        }

        /// <summary>Molten chips thrown upward.</summary>
        public static void Magma(Vector3 position, int count)
        {
            var ps = Motes("Magma Chips", null, position, new Color(1f, 0.22f, 0f), new Color(1f, 0.75f, 0.15f));
            var m = ps.main; m.loop = false; m.duration = 0.2f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
            m.gravityModifier = 1.4f;
            var e = ps.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40f; shape.radius = 0.35f; shape.rotation = new Vector3(-90f, 0f, 0f);
            FadeAndShrink(ps);
            ps.Play();
        }

        /// <summary>A gleaming steel crescent held in front of the guarding Knight. Destroy to end it.</summary>
        public static GameObject GuardShield(Transform owner)
        {
            if (!glowAdd) glowAdd = NewGlow(true, 1f, 0f);
            if (!glowSolid) glowSolid = NewGlow(false, 1.25f, 0f);
            var root = new GameObject("Guard Shield");
            root.transform.SetParent(owner, false);
            for (int i = 0; i < 3; i++)
            {
                var mesh = Arc(0.78f, 0.9f, 130f - i * 20f, new Color(1f, 0.82f, 0.4f, 0.85f - i * 0.15f).linear, true, 0.7f);
                var go = MeshObject("Guard Band", mesh, root.transform, Vector3.up * (0.45f + i * 0.4f));
                go.GetComponent<MeshRenderer>().sharedMaterial = glowSolid;
                go.AddComponent<OwnedMesh>().mesh = mesh;
            }
            return root;
        }

        /// <summary>A pulsing orange crystal marking an exposed weak point. The caller destroys it.</summary>
        public static GameObject WeakPoint(Transform owner, float height)
        {
            SparkAssets();
            var root = new GameObject("Weak Point");
            root.transform.SetParent(owner, false);
            root.transform.localPosition = Vector3.up * height;
            var core = NewParticles("Weak Point Shards", root.transform, Vector3.zero, shard, sparkMaterial);
            var m = core.main;
            m.loop = true; m.startLifetime = 0.5f; m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.24f);
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.35f, 0f), new Color(1f, 0.95f, 0.4f));
            var e = core.emission; e.rateOverTime = 45f;
            var s = core.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.2f;
            FadeAndShrink(core);
            core.Play();
            var light = root.AddComponent<Light>();
            light.type = LightType.Point; light.color = new Color(1f, 0.6f, 0.1f);
            light.intensity = 4f; light.range = 4f; light.shadows = LightShadows.None;
            return root;
        }

        /// <summary>Small domes swelling out of a puddle.</summary>
        public static ParticleSystem Bubbles(Transform parent, float radius)
        {
            if (!splatterMaterial) splatterMaterial = NewGlow(false, 1f);
            var ps = NewParticles("Puddle Bubbles", parent, new Vector3(0, 0.08f, 0), Blob(), splatterMaterial);
            var m = ps.main;
            m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0f, 0.04f, 0.95f), new Color(0.95f, 0.18f, 0.12f, 0.95f));
            var e = ps.emission; e.rateOverTime = 11f;
            var s = ps.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Circle;
            s.radius = radius; s.radiusThickness = 1f; s.rotation = new Vector3(90f, 0f, 0f);
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
            ps.Play();
            return ps;
        }

        // ---------------------------------------------------------------- Beholder
        static Material beamCore, beamHalo, smokeMaterial;

        static void BeamMaterials()
        {
            if (!beamCore) beamCore = NewGlow(false, 1.7f, 0f);
            if (!beamHalo) beamHalo = NewGlow(true, 1.2f, 0f);
            if (!shardGlow) shardGlow = NewGlow(false, 1.3f);
            if (!shard) shard = Pyramid();
        }

        static GameObject Ball(string name, Transform parent, Vector3 scale, Material mat, Color color)
        {
            var go = MeshObject(name, Object.Instantiate(Blob()), parent, Vector3.zero);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            var colors = new Color[mesh.vertexCount];
            for (int i = 0; i < colors.Length; i++) colors[i] = color.linear;
            mesh.colors = colors;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<OwnedMesh>().mesh = mesh;
            return go;
        }

        /// <summary>Pointed bolt along forward: a short nose and a long tail that fades out.</summary>
        static void Spindle(string name, Transform parent, float radius, float nose, float tail, Material mat, Color color)
        {
            const int sides = 12;
            var vertices = new Vector3[sides + 2]; var colors = new Color[sides + 2]; var triangles = new int[sides * 6];
            vertices[sides] = Vector3.forward * nose; vertices[sides + 1] = Vector3.back * tail;
            colors[sides] = color.linear; colors[sides + 1] = color.linear; colors[sides + 1].a = 0f;
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                vertices[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radius;
                colors[i] = color.linear;
                int next = (i + 1) % sides, k = i * 6;
                triangles[k] = i; triangles[k + 1] = next; triangles[k + 2] = sides;
                triangles[k + 3] = next; triangles[k + 4] = i; triangles[k + 5] = sides + 1;
            }
            var mesh = new Mesh { name = name };
            mesh.vertices = vertices; mesh.colors = colors; mesh.triangles = triangles;
            var go = MeshObject(name, mesh, parent, Vector3.zero);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<OwnedMesh>().mesh = mesh;
        }

        static void AddLight(Transform parent, float intensity, float range)
        {
            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.type = LightType.Point; light.color = new Color(0.25f, 0.85f, 1f);
            light.intensity = intensity; light.range = range; light.shadows = LightShadows.None;
        }

        /// <summary>Energy gathering at the eye; the caller moves, scales and destroys it.</summary>
        public static GameObject ChargeOrb(Transform owner)
        {
            BeamMaterials();
            var root = new GameObject("Beam Charge");
            Ball("Core", root.transform, Vector3.one * 0.55f, beamCore, new Color(0.75f, 1f, 1f, 0.95f));
            Ball("Halo", root.transform, Vector3.one * 0.9f, beamHalo, new Color(0.05f, 0.55f, 1f, 0.3f));
            AddLight(root.transform, 3f, 4f);
            root.transform.position = owner.position;
            root.transform.localScale = Vector3.one * 0.1f;
            return root;
        }

        /// <summary>Gives a projectile its look: a long bright core, a halo, a light and a shard trail.</summary>
        public static void DressBolt(Transform bolt)
        {
            BeamMaterials();
            // A comet shape in three layers: white-hot centre, blue body, faint outer glow.
            Spindle("Core", bolt, 0.07f, 0.3f, 1.1f, beamCore, new Color(0.85f, 1f, 1f, 1f));
            Spindle("Body", bolt, 0.15f, 0.42f, 1.8f, beamCore, new Color(0.02f, 0.4f, 1f, 0.8f));
            Spindle("Glow", bolt, 0.27f, 0.5f, 1.5f, beamHalo, new Color(0.05f, 0.55f, 1f, 0.3f));
            AddLight(bolt, 3.5f, 4.5f);

            var trail = NewParticles("Bolt Trail", bolt, Vector3.zero, shard, shardGlow);
            var m = trail.main;
            m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.05f, 0.35f, 0.9f), new Color(0.35f, 0.95f, 1f));
            m.stopAction = ParticleSystemStopAction.Destroy;
            var e = trail.emission; e.rateOverTime = 70f;
            var s = trail.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.12f;
            FadeAndShrink(trail);
            trail.Play();
        }

        public static void BoltImpact(Vector3 position)
        {
            BeamMaterials();
            var ps = NewParticles("Bolt Impact", null, Vector3.zero, shard, shardGlow);
            ps.transform.position = position;
            var m = ps.main;
            m.loop = false; m.duration = 0.2f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.05f, 0.4f, 0.95f), new Color(0.6f, 1f, 1f));
            m.gravityModifier = 0.6f; m.stopAction = ParticleSystemStopAction.Destroy;
            var e = ps.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });
            var s = ps.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.1f;
            FadeAndShrink(ps);
            ps.Play();

            var flash = new GameObject("Bolt Flash").AddComponent<Light>();
            flash.transform.position = position;
            flash.type = LightType.Point; flash.color = new Color(0.25f, 0.85f, 1f);
            flash.range = 5f; flash.shadows = LightShadows.None;
            flash.gameObject.AddComponent<FadingLight>().Setup(flash, 5f, 0.3f);
        }

        /// <summary>Grey puffs rising off an overheated Beholder until told to stop.</summary>
        public static ParticleSystem OverheatSmoke(Transform owner, float height)
        {
            if (!smokeMaterial) smokeMaterial = NewGlow(false, 1f);
            if (!rock) rock = Rock();
            var ps = NewParticles("Overheat Smoke", owner, new Vector3(0, height, 0), rock, smokeMaterial);
            var m = ps.main;
            m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.33f, 0.38f, 0.75f), new Color(0.75f, 0.72f, 0.75f, 0.6f));
            m.stopAction = ParticleSystemStopAction.Destroy;
            var e = ps.emission; e.rateOverTime = 16f;
            var s = ps.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.3f;
            var v = ps.velocityOverLifetime;
            v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            v.y = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            FadeAndShrink(ps);
            ps.Play();
            return ps;
        }

        static void FadeAndShrink(ParticleSystem ps)
        {
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.05f));
            var colour = ps.colorOverLifetime; colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
        }

        /// <summary>Twenty-sided chunk with flat faces, used for pebbles and dust clumps.</summary>
        public static Mesh Rock()
        {
            const float t = 1.618034f;
            var points = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] faces = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var vertices = new Vector3[faces.Length]; var triangles = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++) { vertices[i] = points[faces[i]].normalized * 0.5f; triangles[i] = i; }
            var mesh = new Mesh { name = "Rock" };
            mesh.vertices = vertices; mesh.triangles = triangles;
            mesh.RecalculateNormals();
            return mesh;
        }

        /// <summary>Red droplets that burst outward and fall under gravity.</summary>
        public static void Splatter(Vector3 position)
        {
            if (!splatterMaterial) splatterMaterial = NewGlow(false, 1f);
            // The built-in sphere has no vertex colours, so the particle colour supplies the red.
            var ps = NewParticles("Slime Splatter", null, Vector3.zero, Blob(), splatterMaterial);
            ps.transform.position = position;

            var main = ps.main;
            main.loop = false; main.duration = 0.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0f, 0.02f, 1f), new Color(0.95f, 0.12f, 0.07f, 1f));
            main.gravityModifier = 1.6f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission; emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });

            var shape = ps.shape;
            shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Hemisphere; shape.radius = 0.3f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // dome pointing up

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.85f), new Keyframe(1f, 0f)));

            ps.Play();
        }

        /// <summary>
        /// Flat ring segment on the ground plane, centred on forward. With taper it narrows to points at the
        /// ends and brightens along the sweep, which reads as a slash.
        /// </summary>
        public static Mesh Arc(float inner, float outer, float degrees, Color color, bool taper, float innerAlpha = 0.35f)
        {
            const int steps = 48;
            var vertices = new Vector3[(steps + 1) * 2];
            var colors = new Color[vertices.Length];
            var triangles = new int[steps * 6];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                var dir = Quaternion.Euler(0, Mathf.Lerp(-degrees / 2, degrees / 2, t), 0) * Vector3.forward;
                float width = taper ? Mathf.Sin(t * Mathf.PI) : 1f;
                vertices[i * 2] = dir * (outer - (outer - inner) * width);
                vertices[i * 2 + 1] = dir * outer;
                var c = color; if (taper) c.a *= Mathf.Lerp(0.2f, 1f, t);
                var faded = c; faded.a *= innerAlpha;
                colors[i * 2] = faded; colors[i * 2 + 1] = c;
                if (i == steps) continue;
                int v = i * 2, k = i * 6;
                triangles[k] = v; triangles[k + 1] = v + 1; triangles[k + 2] = v + 3;
                triangles[k + 3] = v; triangles[k + 4] = v + 3; triangles[k + 5] = v + 2;
            }
            var mesh = new Mesh();
            mesh.vertices = vertices; mesh.colors = colors; mesh.triangles = triangles;
            return mesh;
        }

        /// <summary>One-shot ring that grows and fades (dust puff, splash, slash).</summary>
        public static void Burst(Vector3 position, Quaternion rotation, Mesh mesh, float life,
            float fromScale, float toScale, float spinDegrees = 0f, Material overrideMaterial = null)
        {
            var go = MeshObject("Ability Effect", mesh, null, position);
            go.transform.rotation = rotation;
            if (overrideMaterial) go.GetComponent<MeshRenderer>().sharedMaterial = overrideMaterial;
            go.AddComponent<FadingEffect>().Setup(mesh, life, fromScale, toScale, spinDegrees);
        }
    }

    /// <summary>Slowly turns and breathes (the veil sphere).</summary>
    public class SpinAndPulse : MonoBehaviour
    {
        float age;
        void Update()
        {
            age += Time.deltaTime;
            transform.Rotate(0f, 70f * Time.deltaTime, 0f, Space.World);
            float pop = Mathf.Min(1f, 0.4f + age * 5f); // snaps into place
            transform.localScale = Vector3.one * pop * (1f + 0.045f * Mathf.Sin(age * 9f));
        }
    }

    /// <summary>Frees a runtime mesh along with the object showing it.</summary>
    public class OwnedMesh : MonoBehaviour
    {
        public Mesh mesh;
        void OnDestroy() { if (mesh) Destroy(mesh); }
    }

    /// <summary>Dims a light to nothing, then removes it.</summary>
    public class FadingLight : MonoBehaviour
    {
        Light source;
        float peak, life, age;
        public void Setup(Light light, float intensity, float lifetime)
        {
            source = light; peak = intensity; life = lifetime; source.intensity = intensity;
        }
        void Update()
        {
            age += Time.deltaTime;
            if (age >= life) { Destroy(gameObject); return; }
            source.intensity = peak * (1 - age / life);
        }
    }

    public class FadingEffect : MonoBehaviour
    {
        Mesh mesh;
        Color[] start;
        float life, age, fromScale, toScale, spin;
        Quaternion baseRotation;

        public void Setup(Mesh m, float lifetime, float from, float to, float spinDegrees)
        {
            mesh = m; start = m.colors; life = lifetime; fromScale = from; toScale = to; spin = spinDegrees;
            baseRotation = transform.rotation;
            Apply(0);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= life) { Destroy(gameObject); return; }
            Apply(age / life);
        }

        void Apply(float t)
        {
            float eased = 1 - (1 - t) * (1 - t);
            transform.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, eased);
            transform.rotation = baseRotation * Quaternion.Euler(0, Mathf.Lerp(-spin / 2, spin / 2, eased), 0);
            var colors = (Color[])start.Clone();
            for (int i = 0; i < colors.Length; i++) colors[i].a *= 1 - t * t;
            mesh.colors = colors;
        }

        void OnDestroy() { if (mesh) Destroy(mesh); }
    }
}
