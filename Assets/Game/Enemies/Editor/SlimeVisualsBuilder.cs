using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CombatGods.EditorTools
{
    /// <summary>
    /// Turns the pack's slime into faceted jelly: a lower-poly copy of its mesh (still animated), a see-through
    /// shell, the original eye, and a glowing core inside. Safe to re-run.
    /// </summary>
    public static class SlimeVisualsBuilder
    {
        const string Art = "Assets/Game/Enemies/Slime";
        const string SlimePrefab = "Assets/Game/Enemies/SlimeEnemy.prefab";
        const float ChunkSize = 0.13f; // bigger = fewer, larger facets

        [MenuItem("Combat Gods/Enemies/Apply Slime Visuals")]
        static void Menu()
        {
            EnemyBuilder.ApplyAbilities(); // rebuilds the mini slime too, which calls Apply
        }

        public static void Apply(string prefabPath)
        {
            Directory.CreateDirectory(Art);
            AssetDatabase.Refresh();
            var shell = Material($"{Art}/SlimeJelly.mat", "CombatGods/Jelly", m =>
            {
                m.SetColor("_BaseColor", new Color(0.82f, 0.05f, 0.07f));
                m.SetFloat("_Opacity", 0.3f); m.SetFloat("_Refraction", 0.07f); m.SetFloat("_Smoothness", 0.86f);
                m.SetColor("_RimColor", new Color(1.5f, 0.22f, 0.16f)); m.SetFloat("_RimPower", 2.6f);
            });
            var coreMaterial = Material($"{Art}/SlimeCore.mat", "Universal Render Pipeline/Unlit",
                m => m.SetColor("_BaseColor", new Color(5f, 1.9f, 0.15f)));

            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var skin = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (!skin.sharedMesh.name.StartsWith("Jelly"))
                {
                    var eyeMaterial = skin.sharedMaterials[0];
                    skin.sharedMesh = Faceted(skin);
                    skin.sharedMaterials = new[] { shell, eyeMaterial };
                }
                else skin.sharedMaterials = new[] { shell, skin.sharedMaterials[1] };

                Transform spine = null;
                foreach (var bone in skin.bones) if (bone.name == "Spine01") spine = bone;
                var old = spine.Find("Slime Core");
                if (old) Object.DestroyImmediate(old.gameObject);
                var corePath = $"{Art}/SlimeCoreMesh.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(corePath);
                if (!mesh) { mesh = LowPoly.Sphere(0, 0.5f); AssetDatabase.CreateAsset(mesh, corePath); }
                var core = new GameObject("Slime Core");
                core.transform.SetParent(spine, true);
                core.transform.position = root.transform.position + new Vector3(0, 0.2f, 0.05f) * root.transform.lossyScale.y;
                core.transform.rotation = Quaternion.Euler(15, 25, 0);
                var s = spine.lossyScale; var w = 0.27f * root.transform.lossyScale.y;
                core.transform.localScale = new Vector3(w / s.x, w / s.y, w / s.z);
                core.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = core.AddComponent<MeshRenderer>();
                r.sharedMaterial = coreMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        static Material Material(string path, string shader, System.Action<Material> set)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find(shader);
            set(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Merges nearby body vertices into one so the triangles become big flat chunks. Triangles that follow
        /// the eye bones are left alone in a second submesh, so the face keeps its detail.
        /// </summary>
        static Mesh Faceted(SkinnedMeshRenderer skin)
        {
            var source = skin.sharedMesh;
            var path = $"{Art}/Jelly_{source.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;

            var mesh = Object.Instantiate(source);
            mesh.name = "Jelly_" + source.name;
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var eyeBones = new HashSet<int>();
            for (int i = 0; i < skin.bones.Length; i++) if (skin.bones[i].name.Contains("Eye")) eyeBones.Add(i);
            float EyeWeight(BoneWeight w) =>
                (eyeBones.Contains(w.boneIndex0) ? w.weight0 : 0) + (eyeBones.Contains(w.boneIndex1) ? w.weight1 : 0)
                + (eyeBones.Contains(w.boneIndex2) ? w.weight2 : 0) + (eyeBones.Contains(w.boneIndex3) ? w.weight3 : 0);

            var triangles = mesh.triangles;
            var body = new List<int>(); var eye = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int votes = 0;
                for (int k = 0; k < 3; k++) if (EyeWeight(weights[triangles[i + k]]) > 0.5f) votes++;
                var list = votes >= 2 ? eye : body;
                list.Add(triangles[i]); list.Add(triangles[i + 1]); list.Add(triangles[i + 2]);
            }
            var keep = new HashSet<Vector3>(); // seam with the eye stays put, so no gaps open
            foreach (var i in eye) keep.Add(vertices[i]);

            var cells = new Dictionary<Vector3Int, int>();
            int Merge(int i)
            {
                if (keep.Contains(vertices[i])) return i;
                var key = Vector3Int.RoundToInt(vertices[i] / ChunkSize);
                if (!cells.TryGetValue(key, out var first)) cells[key] = first = i;
                return first;
            }
            var chunky = new List<int>();
            for (int i = 0; i < body.Count; i += 3)
            {
                int a = Merge(body[i]), b = Merge(body[i + 1]), c = Merge(body[i + 2]);
                if (a == b || b == c || a == c) continue;
                chunky.Add(a); chunky.Add(b); chunky.Add(c);
            }
            mesh.subMeshCount = 2;
            mesh.SetTriangles(chunky, 0);
            mesh.SetTriangles(eye, 1);
            AssetDatabase.CreateAsset(mesh, path);
            Debug.Log($"Slime mesh: body {body.Count / 3} -> {chunky.Count / 3} triangles, eye {eye.Count / 3}.");
            return mesh;
        }
    }
}
