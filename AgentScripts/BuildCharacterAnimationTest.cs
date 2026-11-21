using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class BuildCharacterAnimationTest
{
    public static string Build()
    {
        const string path = "Assets/CharacterAnimationTest/CharacterAnimationTest.unity";
        if (System.IO.File.Exists(path)) throw new System.InvalidOperationException("Test scene already exists.");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RPG Tiny Hero Duo/Prefab/MaleCharacterPolyart.prefab");
        var hero = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        hero.transform.position = Vector3.zero;
        var animator = hero.GetComponentInChildren<Animator>();
        animator.applyRootMotion = false;
        animator.runtimeAnimatorController = null;
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        var preview = new GameObject("Animation Preview Controls").AddComponent<CharacterAnimationPreview>();
        preview.character = animator;
        preview.clips = AssetDatabase.FindAssets("t:GameObject", new[]{"Assets/RPG Tiny Hero Duo/Animation"})
            .Select(AssetDatabase.GUIDToAssetPath).SelectMany(AssetDatabase.LoadAllAssetsAtPath)
            .OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).OrderBy(c=>c.name).ToArray();
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Preview Floor";
        floor.transform.position = new Vector3(0, -0.1f, 0);
        floor.transform.localScale = new Vector3(20, 0.2f, 20);
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.color = new Color(0.22f, 0.27f, 0.32f);
        AssetDatabase.CreateAsset(material, "Assets/CharacterAnimationTest/PreviewFloor.mat");
        floor.GetComponent<Renderer>().sharedMaterial = material;
        var bounds = new Bounds(hero.transform.position, Vector3.zero);
        foreach(var r in hero.GetComponentsInChildren<Renderer>()) if(r.gameObject.activeInHierarchy) bounds.Encapsulate(r.bounds);
        var camera = new GameObject("Preview Camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.09f, 0.12f, 0.17f);
        camera.orthographic = true;
        camera.orthographicSize = Mathf.Max(2.5f, bounds.size.y * 1.1f);
        // Reserve the left side for the selector panel.
        camera.rect = new Rect(0.38f, 0, 0.62f, 1);
        var target = bounds.center + Vector3.up * 0.3f;
        camera.transform.position = target + new Vector3(3, 1.8f, 6);
        camera.transform.LookAt(target);
        camera.gameObject.AddComponent<AudioListener>();
        var light = new GameObject("Key Light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.5f;
        light.transform.rotation = Quaternion.Euler(45, -35, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.65f, 0.65f, 0.65f);
        EditorSceneManager.SaveScene(scene, path);
        return "Saved " + path + " with " + preview.clips.Length + " clips; bounds " + bounds;
    }
}
