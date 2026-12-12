using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods.EditorTools
{
    /// <summary>
    /// Builds a supply box at the selection: KayKit big crate (closed) and KayKit open crate, with
    /// Meadow fireflies over it. If the HealingHerb prefab exists (feat/village-healing), it is the drop.
    /// Planned spots: West loop north rim, East loop north tip, and the two ruins flanks.
    /// </summary>
    static class SupplyBoxSetup
    {
        const string ClosedPath = "Assets/BrookmillVillage/KayKit/crate_A_big.fbx";
        const string OpenPath = "Assets/BrookmillVillage/KayKit/crate_open.fbx";
        const string GlowPath = "Assets/ANGRY MESH/Stylized Pack - Meadow Environment/Prefabs/VFX/P_VFX_Firefly_01.prefab";
        const string HerbPath = "Assets/Healing/Prefabs/HealingHerb.prefab";

        [MenuItem("Combat Gods/Interactive/Add Supply Box At Selection")]
        static void AddSupplyBox()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Leave Play Mode first.");
                return;
            }

            var closed = AssetDatabase.LoadAssetAtPath<GameObject>(ClosedPath);
            var open = AssetDatabase.LoadAssetAtPath<GameObject>(OpenPath);
            var glow = AssetDatabase.LoadAssetAtPath<GameObject>(GlowPath);
            var herb = AssetDatabase.LoadAssetAtPath<GameObject>(HerbPath);
            if (!closed || !open)
            {
                Debug.LogError("KayKit crate_A_big or crate_open not found in Assets/BrookmillVillage/KayKit.");
                return;
            }

            Transform sel = Selection.activeTransform;
            Scene scene = sel ? sel.gameObject.scene : SceneManager.GetActiveScene();
            Vector3 at = sel ? sel.position : SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView.pivot : Vector3.zero;

            var root = new GameObject("Supply Box");
            Undo.RegisterCreatedObjectUndo(root, "Add Supply Box");
            SceneManager.MoveGameObjectToScene(root, scene);
            if (Physics.Raycast(at + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore))
                at = hit.point;
            root.transform.position = at;

            GameObject closedGo = Instance(closed, root.transform, scene, "Closed");
            GameObject openGo = Instance(open, root.transform, scene, "Open");
            GameObject glowGo = null;
            if (glow)
            {
                glowGo = Instance(glow, root.transform, scene, "Unopened Glow");
                glowGo.transform.localPosition = new Vector3(0f, 1.1f, 0f);
                glowGo.transform.localScale = Vector3.one * 0.25f;
            }

            // One solid box so the player bumps into it, sized from the closed crate.
            var renderers = closedGo.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (Renderer r in renderers)
                    b.Encapsulate(r.bounds);
                var box = root.AddComponent<BoxCollider>();
                box.center = root.transform.InverseTransformPoint(b.center);
                box.size = b.size;
            }

            var supply = root.AddComponent<SupplyBox>();
            var so = new SerializedObject(supply);
            so.FindProperty("closedVisual").objectReferenceValue = closedGo;
            so.FindProperty("openVisual").objectReferenceValue = openGo;
            so.FindProperty("unopenedGlow").objectReferenceValue = glowGo;
            so.FindProperty("dropPrefab").objectReferenceValue = herb;
            so.ApplyModifiedPropertiesWithoutUndo();
            openGo.SetActive(false);

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            Debug.Log(herb ? "Supply box added; it drops a healing herb." : "Supply box added; no HealingHerb prefab on this branch, so it only heals.");
        }

        static GameObject Instance(GameObject prefab, Transform parent, Scene scene, string name)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.name = name;
            go.transform.SetParent(parent, false);
            return go;
        }
    }
}
