using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods.EditorTools
{
    /// <summary>
    /// Puts guide stones (a Meadow pack rock with Meadow fireflies over it) beside landmarks in the
    /// open scenes. Open MossgateShrine and BrookmillVillage together, run the menu, nudge the stones
    /// where they look right, and save both scenes. Stones already placed are left alone.
    /// </summary>
    static class GuideStoneSetup
    {
        const string Meadow = "Assets/ANGRY MESH/Stylized Pack - Meadow Environment/Prefabs/";
        const string RockPath = Meadow + "Rocks/Rocks - Summer/P_Rock_05_Summer.prefab";
        const string GlowPath = Meadow + "VFX/P_VFX_Firefly_01.prefab";

        struct Spot
        {
            public string name, anchor, tip;
            public Vector3 offset;
        }

        static readonly Spot[] Spots =
        {
            new Spot
            {
                name = "Guide Stone Start", anchor = "PlayerSpawnPoint", offset = new Vector3(2.5f, 0f, 2.5f),
                tip = "Move with W A S D and look with the mouse.\nHold Shift to sprint and press Space to jump.\nEsc opens the pause menu.",
            },
            new Spot
            {
                name = "Guide Stone Shrine", anchor = "ShrineBell", offset = new Vector3(3.5f, 0f, -2.5f),
                tip = "Left click swings your sword. Right click raises your shield.\nPress E to use things that glow or move: bells, levers, boxes.",
            },
            new Spot
            {
                name = "Guide Stone Well", anchor = "Village Well", offset = new Vector3(3.5f, 0f, 0f),
                tip = "Stand by the well to heal.\nGlowing herbs around the valley heal you too.\nAt a fishing spot, press E to cast and Q to stop.",
            },
            new Spot
            {
                name = "Guide Stone Ruins Road", anchor = "Ruins Road", offset = new Vector3(2.5f, 0f, -3f),
                tip = "The ruins ahead are guarded.\nIf you fall, you wake at the last checkpoint you touched.",
            },
        };

        [MenuItem("Combat Gods/Interactive/Place Guide Stones (open scenes)")]
        static void PlaceGuideStones()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Leave Play Mode first.");
                return;
            }

            var rock = AssetDatabase.LoadAssetAtPath<GameObject>(RockPath);
            var glow = AssetDatabase.LoadAssetAtPath<GameObject>(GlowPath);
            if (!rock)
            {
                Debug.LogError("Meadow rock not found at " + RockPath);
                return;
            }

            int placed = 0;
            foreach (Spot spot in Spots)
            {
                if (FindNamed(spot.name))
                    continue;
                Transform anchor = FindAnchor(spot.anchor);
                if (!anchor)
                {
                    Debug.Log($"{spot.name}: no '{spot.anchor}' in the open scenes, skipped.");
                    continue;
                }
                Build(spot, anchor, rock, glow);
                placed++;
            }
            Debug.Log($"Placed {placed} guide stones. Nudge them into place, then save the scenes.");
        }

        [MenuItem("Combat Gods/Interactive/Add Guide Stone At Selection")]
        static void AddAtSelection()
        {
            var rock = AssetDatabase.LoadAssetAtPath<GameObject>(RockPath);
            var glow = AssetDatabase.LoadAssetAtPath<GameObject>(GlowPath);
            Transform sel = Selection.activeTransform;
            if (!rock || !sel)
            {
                Debug.LogWarning("Select an object to place the stone beside.");
                return;
            }
            Build(new Spot { name = "Guide Stone", offset = Vector3.zero, tip = "Write a tip here." }, sel, rock, glow);
        }

        static void Build(Spot spot, Transform anchor, GameObject rock, GameObject glow)
        {
            Scene scene = anchor.gameObject.scene;
            var root = new GameObject(spot.name);
            Undo.RegisterCreatedObjectUndo(root, "Add Guide Stone");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = Ground(anchor.position + spot.offset);

            var body = (GameObject)PrefabUtility.InstantiatePrefab(rock, scene);
            body.name = "Stone";
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = Vector3.one * 0.6f;

            GameObject unread = null;
            if (glow)
            {
                unread = (GameObject)PrefabUtility.InstantiatePrefab(glow, scene);
                unread.name = "Unread Glow";
                unread.transform.SetParent(root.transform, false);
                unread.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                unread.transform.localScale = Vector3.one * 0.25f;
            }

            var stone = root.AddComponent<GuideStone>();
            var so = new SerializedObject(stone);
            so.FindProperty("tip").stringValue = spot.tip;
            so.FindProperty("unreadGlow").objectReferenceValue = unread;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
        }

        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point;
            return p;
        }

        static Transform FindAnchor(string anchor)
        {
            // A component type name first (PlayerSpawnPoint, ShrineBell), then an object name.
            foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (mb && mb.GetType().Name == anchor)
                    return mb.transform;
            return FindNamed(anchor);
        }

        static Transform FindNamed(string objectName)
        {
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded)
                    continue;
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                        if (t.name == objectName)
                            return t;
            }
            return null;
        }
    }
}
