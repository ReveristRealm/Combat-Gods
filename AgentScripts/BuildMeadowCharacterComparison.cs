using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Animations;

public static class BuildMeadowCharacterComparison
{
    public static string Build()
    {
        const string folder = "Assets/MeadowCharacterComparison";
        const string path = folder + "/MeadowCharacterComparison.unity";
        if (System.IO.File.Exists(path)) throw new System.InvalidOperationException("Comparison scene already exists.");
        var source = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (source.isDirty) throw new System.InvalidOperationException("Source scene has unsaved changes.");
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "MeadowCharacterComparison");
        EditorSceneManager.SaveScene(source, path, true);
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var cam = Object.FindFirstObjectByType<Camera>();
        var terrain = Object.FindFirstObjectByType<Terrain>();
        Vector3 forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        Vector3 position = cam.transform.position + forward * 4;
        position.y = terrain.SampleHeight(position) + terrain.transform.position.y;
        var hero = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RPG Tiny Hero Duo/Prefab/MaleCharacterPBR.prefab"), scene);
        hero.name = "Tiny Hero PBR - Visual Comparison";
        hero.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-forward));
        var animator = hero.GetComponentInChildren<Animator>();
        var idle = AssetDatabase.LoadAllAssetsAtPath("Assets/RPG Tiny Hero Duo/Animation/SwordAndShield/Idle_Battle_SwordAndShiled.fbx").OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
        var controller = AnimatorController.CreateAnimatorControllerAtPath(folder + "/ComparisonIdle.controller");
        var state = controller.layers[0].stateMachine.AddState("Battle Idle");
        state.motion = idle;
        controller.layers[0].stateMachine.defaultState = state;
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        var materials = new System.Collections.Generic.Dictionary<Material, Material>();
        foreach (var renderer in hero.GetComponentsInChildren<Renderer>(true))
        {
            var slots = renderer.sharedMaterials;
            for(int i=0;i<slots.Length;i++)
            {
                var original = slots[i];
                if (!original) continue;
                if (!materials.TryGetValue(original, out var material))
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    material.name = original.name + "_ComparisonURP";
                    if(original.HasProperty("_MainTex")) {material.SetTexture("_BaseMap", original.GetTexture("_MainTex"));material.SetTextureScale("_BaseMap", original.GetTextureScale("_MainTex"));material.SetTextureOffset("_BaseMap", original.GetTextureOffset("_MainTex"));}
                    if(original.HasProperty("_Color")) material.SetColor("_BaseColor", original.GetColor("_Color"));
                    foreach(var property in new[]{"_Metallic", "_BumpScale", "_OcclusionStrength"}) if(original.HasProperty(property)) material.SetFloat(property, original.GetFloat(property));
                    if(original.HasProperty("_Glossiness")) material.SetFloat("_Smoothness", original.GetFloat("_Glossiness"));
                    foreach(var property in new[]{"_BumpMap", "_MetallicGlossMap", "_OcclusionMap"}) if(original.HasProperty(property)) material.SetTexture(property, original.GetTexture(property));
                    if(material.GetTexture("_BumpMap")) material.EnableKeyword("_NORMALMAP");
                    if(material.GetTexture("_MetallicGlossMap")) material.EnableKeyword("_METALLICSPECGLOSSMAP");
                    if(material.GetTexture("_OcclusionMap")) material.EnableKeyword("_OCCLUSIONMAP");
                    AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + material.name + ".mat"));
                    materials.Add(original, material);
                }
                slots[i] = material;
            }
            renderer.sharedMaterials = slots;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        cam.tag = "MainCamera";
        cam.transform.position = position - forward * 4 + Vector3.up * 1.8f;
        cam.transform.LookAt(position + Vector3.up * 0.9f);
        cam.fieldOfView = 50;
        // Keep the package free-camera component available but stationary for comparison.
        foreach(var behaviour in cam.GetComponents<MonoBehaviour>()) if(behaviour.GetType().Name == "FreeCamera") behaviour.enabled = false;
        Selection.activeGameObject = hero;
        EditorSceneManager.SaveScene(scene, path);
        AssetDatabase.SaveAssets();
        return "Saved " + path + "; hero at " + position + "; material copies: " + materials.Count;
    }
}
