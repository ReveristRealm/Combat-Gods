using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods.EditorTools
{
    /// <summary>
    /// Builds the mill lever from Meadow pack pieces (a log for the base, a plank for the handle)
    /// at the selected object, or at the Scene view centre. Move it beside the watermill and save.
    /// </summary>
    static class MillLeverSetup
    {
        const string Props = "Assets/ANGRY MESH/Stylized Pack - Meadow Environment/Prefabs/Props/Props - Summer/";

        [MenuItem("Combat Gods/Interactive/Add Mill Lever At Selection")]
        static void AddMillLever()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Leave Play Mode first.");
                return;
            }

            var log = AssetDatabase.LoadAssetAtPath<GameObject>(Props + "P_Log_01_Summer.prefab");
            var plank = AssetDatabase.LoadAssetAtPath<GameObject>(Props + "P_Plank_01_Summer.prefab");
            if (!log || !plank)
            {
                Debug.LogError("Meadow P_Log_01_Summer or P_Plank_01_Summer not found under " + Props);
                return;
            }

            var root = new GameObject("Mill Lever");
            Undo.RegisterCreatedObjectUndo(root, "Add Mill Lever");
            Transform sel = Selection.activeTransform;
            if (sel)
            {
                SceneManager.MoveGameObjectToScene(root, sel.gameObject.scene);
                root.transform.position = sel.position;
            }
            else if (SceneView.lastActiveSceneView)
                root.transform.position = SceneView.lastActiveSceneView.pivot;

            var baseLog = (GameObject)PrefabUtility.InstantiatePrefab(log, root.scene);
            baseLog.name = "Lever Base";
            baseLog.transform.SetParent(root.transform, false);
            baseLog.transform.localScale = Vector3.one * 0.35f;

            var pivot = new GameObject("Lever Handle Pivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, 0.45f, 0f);

            var stick = (GameObject)PrefabUtility.InstantiatePrefab(plank, root.scene);
            stick.name = "Lever Handle";
            stick.transform.SetParent(pivot, false);
            stick.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            stick.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            stick.transform.localScale = Vector3.one * 0.3f;

            var lever = root.AddComponent<MillLever>();
            var so = new SerializedObject(lever);
            so.FindProperty("handle").objectReferenceValue = pivot;
            so.ApplyModifiedPropertiesWithoutUndo();

            Selection.activeGameObject = root;
            Debug.Log("Mill lever added. Check the log and plank sizes, place it by the watermill, then save the scene.");
        }
    }
}
