using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods.EditorTools
{
    /// <summary>
    /// Menu helpers for Person 3's environment interactions. Everything they add uses the asset packs
    /// already in the project: Meadow pack planks for debris and Meadow pack birds.
    /// </summary>
    static class EnvironmentInteractiveSetup
    {
        const string Meadow = "Assets/ANGRY MESH/Stylized Pack - Meadow Environment/Prefabs/";
        const string BirdPath = Meadow + "VFX/P_VFX_Bird_01.prefab";
        static readonly string[] PlankPaths =
        {
            Meadow + "Props/Props - Summer/P_Plank_01_Summer.prefab",
            Meadow + "Props/Props - Summer/P_Plank_02_Summer.prefab",
            Meadow + "Props/Props - Summer/P_Plank_03_Summer.prefab",
            Meadow + "Props/Props - Summer/P_Plank_04_Summer.prefab",
        };

        [MenuItem("Combat Gods/Environment/Make Crates And Barrels Breakable (open scenes)")]
        static void MakePropsBreakable()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Leave Play Mode first.");
                return;
            }
            var planks = PlankPaths.Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p).ToArray();
            if (planks.Length == 0)
                Debug.LogWarning("Meadow plank prefabs not found; breakables will have no debris.");

            int added = 0;
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name;
                    bool crate = n.Contains("Crate");
                    bool barrel = n.Contains("Barrel");
                    if (!crate && !barrel) continue;
                    // Only the prop's own root: skip child meshes of an already matched prop.
                    if (t.parent && (t.parent.name.Contains("Crate") || t.parent.name.Contains("Barrel"))) continue;
                    if (t.GetComponent<Breakable>() || !t.GetComponentInChildren<Renderer>()) continue;

                    var b = Undo.AddComponent<Breakable>(t.gameObject);
                    b.hitsToBreak = barrel || n.Contains("Stacked") ? 2 : 1;
                    b.debrisPrefabs = planks;
                    b.debrisCount = n.Contains("Stacked") ? 8 : 5;
                    EnsureCollider(t.gameObject);
                    // Static-batched meshes can't wobble, so take batching off the prop and its parts.
                    foreach (var part in t.GetComponentsInChildren<Transform>(true))
                    {
                        var flags = GameObjectUtility.GetStaticEditorFlags(part.gameObject);
                        if ((flags & StaticEditorFlags.BatchingStatic) == 0) continue;
                        Undo.RecordObject(part.gameObject, "Clear batching static");
                        GameObjectUtility.SetStaticEditorFlags(part.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
                    }
                    added++;
                }
                if (added > 0) EditorSceneManager.MarkSceneDirty(scene);
            }
            Debug.Log($"Made {added} crate/barrel props breakable. Save the scene to keep it.");
        }

        static void EnsureCollider(GameObject go)
        {
            if (go.GetComponentsInChildren<Collider>(true).Any(c => !c.isTrigger)) return;
            var renderers = go.GetComponentsInChildren<Renderer>();
            Bounds world = renderers[0].bounds;
            foreach (var r in renderers) world.Encapsulate(r.bounds);
            var box = Undo.AddComponent<BoxCollider>(go);
            box.center = go.transform.InverseTransformPoint(world.center);
            Vector3 ls = go.transform.lossyScale;
            box.size = new Vector3(world.size.x / Mathf.Max(ls.x, 1e-4f), world.size.y / Mathf.Max(ls.y, 1e-4f), world.size.z / Mathf.Max(ls.z, 1e-4f));
        }

        [MenuItem("Combat Gods/Environment/Add Bird Scatter Spot At Selection")]
        static void AddBirdSpot()
        {
            var bird = AssetDatabase.LoadAssetAtPath<GameObject>(BirdPath);
            if (!bird) { Debug.LogError("Meadow P_VFX_Bird_01 not found at " + BirdPath); return; }
            var go = new GameObject("Bird Scatter Spot");
            Undo.RegisterCreatedObjectUndo(go, "Add Bird Scatter Spot");
            var sel = Selection.activeTransform;
            if (sel)
            {
                SceneManager.MoveGameObjectToScene(go, sel.gameObject.scene);
                go.transform.position = sel.position;
            }
            else if (SceneView.lastActiveSceneView)
                go.transform.position = SceneView.lastActiveSceneView.pivot;
            go.AddComponent<BirdScatter>().birdPrefab = bird.GetComponent<ParticleSystem>();
            Selection.activeGameObject = go;
        }
    }
}
