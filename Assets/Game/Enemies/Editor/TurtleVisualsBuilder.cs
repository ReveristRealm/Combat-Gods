using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CombatGods.EditorTools
{
    /// <summary>
    /// Gives the TurtleShell its obsidian-and-magma look: the cracked-armor shader on a copy of the mesh (still
    /// animated) and keeps the original eye. Safe to re-run.
    /// </summary>
    public static class TurtleVisualsBuilder
    {
        const string Art = "Assets/Game/Enemies/Turtle";

        [MenuItem("Combat Gods/Enemies/Apply Turtle Visuals")]
        static void Menu() => Apply("Assets/Game/Enemies/TurtleShellEnemy.prefab");

        public static void Apply(string prefabPath)
        {
            Directory.CreateDirectory(Art);
            AssetDatabase.Refresh();
            var magma = new Color(1f, 0.27f, 0.015f);
            var obsidian = Cracked($"{Art}/TurtleObsidian.mat", new Color(0.2f, 0.17f, 0.22f), 0.35f, 0.24f, magma, 2.4f, 0.055f, 0.38f, 6.5f);

            // Stone for the spectral jaws of the Dreadnought Snap (loaded by name at runtime).
            Directory.CreateDirectory("Assets/Game/Enemies/Abilities/Resources");
            Cracked("Assets/Game/Enemies/Abilities/Resources/TurtleJaw.mat", new Color(0.24f, 0.17f, 0.2f), 0.3f, 0.25f,
                magma, 3.4f, 0.12f, 0.75f, 2.6f);

            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var skin = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (!skin.sharedMesh.name.StartsWith("Obsidian"))
                {
                    var eyeMaterial = skin.sharedMaterials[0];
                    skin.sharedMesh = Split(skin);
                    skin.sharedMaterials = new[] { obsidian, eyeMaterial };
                }
                else skin.sharedMaterials = new[] { obsidian, skin.sharedMaterials[1] };
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        static Material Cracked(string path, Color rock, float metallic, float smooth, Color glow, float intensity,
            float width, float coverage, float cells)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("CombatGods/CrackedArmor")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("CombatGods/CrackedArmor");
            m.SetColor("_BaseColor", rock); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth);
            m.SetColor("_CrackColor", glow); m.SetFloat("_CrackIntensity", intensity);
            m.SetFloat("_CrackWidth", width); m.SetFloat("_Coverage", coverage); m.SetFloat("_CellScale", cells);
            m.SetFloat("_Bevel", 0.4f); m.SetFloat("_Variation", 0.65f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Copies the mesh with rest positions for the shader, keeping eye triangles in a second submesh.</summary>
        static Mesh Split(SkinnedMeshRenderer skin)
        {
            var source = skin.sharedMesh;
            var path = $"{Art}/Obsidian_{source.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            var mesh = Object.Instantiate(source);
            mesh.name = "Obsidian_" + source.name;
            mesh.SetUVs(2, new List<Vector3>(mesh.vertices));

            var eyeBones = new HashSet<int>();
            for (int i = 0; i < skin.bones.Length; i++)
                if (skin.bones[i].name.Contains("Eye") || skin.bones[i].name.Contains("Cover")) eyeBones.Add(i);
            var weights = mesh.boneWeights;
            var triangles = mesh.triangles;
            var body = new List<int>(); var eye = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int votes = 0;
                for (int k = 0; k < 3; k++)
                {
                    var w = weights[triangles[i + k]];
                    if (eyeBones.Contains(w.boneIndex0) && w.weight0 > 0.5f) votes++;
                }
                var list = votes >= 2 ? eye : body;
                list.Add(triangles[i]); list.Add(triangles[i + 1]); list.Add(triangles[i + 2]);
            }
            mesh.subMeshCount = 2;
            mesh.SetTriangles(body, 0);
            mesh.SetTriangles(eye, 1);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
