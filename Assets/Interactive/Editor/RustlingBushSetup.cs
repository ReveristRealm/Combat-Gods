using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods.EditorTools
{
    /// <summary>
    /// Makes every bush in the open scenes rustle: adds RustlingBush, a small Meadow FallLeaves
    /// emitter that only fires on a rustle, and clears batching static so the bush can sway.
    /// Run with the scenes you want open (village, loops, Mossgate), then save them.
    /// </summary>
    static class RustlingBushSetup
    {
        const string LeavesPath = "Assets/ANGRY MESH/Stylized Pack - Meadow Environment/Prefabs/VFX/P_VFX_FallLeaves_BirchTree_01_Summer.prefab";

        [MenuItem("Combat Gods/Environment/Make Bushes Rustle (open scenes)")]
        static void MakeBushesRustle()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Leave Play Mode first.");
                return;
            }
            var leaves = AssetDatabase.LoadAssetAtPath<GameObject>(LeavesPath);
            if (!leaves)
                Debug.LogWarning("Meadow FallLeaves prefab not found; bushes will shake without leaves.");

            int added = 0;
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded)
                    continue;
                int before = added;
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (!IsBushRoot(t) || t.GetComponent<RustlingBush>() || !t.GetComponentInChildren<Renderer>())
                            continue;
                        Setup(t, scene, leaves);
                        added++;
                    }
                if (added > before)
                    EditorSceneManager.MarkSceneDirty(scene);
            }
            Debug.Log($"{added} bushes now rustle. Save the scenes to keep it.");
        }

        static bool IsBushRoot(Transform t)
        {
            if (!IsBush(t))
                return false;
            // Only the bush's own root, not its child meshes.
            return !t.parent || !IsBush(t.parent);
        }

        static bool IsBush(Transform t)
        {
            // "Rocks Bushes and Plants" and the like are groups, not bushes.
            if (t.name.Contains("Bushes"))
                return false;
            if (t.name.Contains("Bush"))
                return true;
            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
            return source && source.transform.parent == null && source.name.Contains("Bush") &&
                   PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject) == t.gameObject;
        }

        static void Setup(Transform bush, Scene scene, GameObject leaves)
        {
            var rustle = Undo.AddComponent<RustlingBush>(bush.gameObject);

            ParticleSystem ps = null;
            if (leaves)
            {
                var fx = (GameObject)PrefabUtility.InstantiatePrefab(leaves, scene);
                Undo.RegisterCreatedObjectUndo(fx, "Add bush leaves");
                fx.name = "Rustle Leaves";
                fx.transform.SetParent(bush, false);
                fx.transform.localPosition = new Vector3(0f, 0.8f, 0f);
                fx.transform.localScale = Vector3.one * 0.3f;
                ps = fx.GetComponentInChildren<ParticleSystem>();
                foreach (ParticleSystem each in fx.GetComponentsInChildren<ParticleSystem>(true))
                {
                    // Quiet until a rustle calls Emit.
                    var main = each.main;
                    main.playOnAwake = false;
                    main.loop = false;
                    var emission = each.emission;
                    emission.rateOverTime = 0f;
                    emission.rateOverDistance = 0f;
                }
            }

            var so = new SerializedObject(rustle);
            so.FindProperty("leaves").objectReferenceValue = ps;
            so.ApplyModifiedPropertiesWithoutUndo();

            foreach (Transform part in bush.GetComponentsInChildren<Transform>(true))
            {
                var flags = GameObjectUtility.GetStaticEditorFlags(part.gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) == 0)
                    continue;
                Undo.RecordObject(part.gameObject, "Clear batching static");
                GameObjectUtility.SetStaticEditorFlags(part.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
            }
        }
    }
}
