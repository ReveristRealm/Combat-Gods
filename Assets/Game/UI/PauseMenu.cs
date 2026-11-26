using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Pause button (top right) plus a pause panel with Resume and a jump to the enemy test arena.
    /// Creates itself in any scene that has a player or a player spawn point, so no scene needs editing.
    /// Esc or P also toggles pause (the mouse is captured during play).
    /// </summary>
    [DefaultExecutionOrder(-100)] // run before ExplorerPlayer so a click on Pause isn't taken as "capture mouse"
    public class PauseMenu : MonoBehaviour
    {
        const string ArenaScene = "EnemyTestArena";
        const string LevelScene = "A_BalancedAutumn_Enemies";

        public bool IsPaused { get; private set; }

        static string returnScene; // where "Back" goes after visiting the arena
        ExplorerPlayer pausedPlayer;
        bool dummyPage;
        int spawnCount;
        GUIStyle buttonStyle, titleStyle, noteStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { returnScene = null; SceneManager.sceneLoaded -= OnSceneLoaded; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded += OnSceneLoaded; }

        // This project skips scene reload on Play, so sceneLoaded may not fire for the scene already open.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void FirstScene() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<PauseMenu>()) return;
            if (!FindAnyObjectByType<PlayerSpawnPoint>() && !FindAnyObjectByType<ExplorerPlayer>()) return;
            new GameObject("Pause Menu").AddComponent<PauseMenu>();
        }

        // Sizes are designed for a 720-pixel-tall screen and scaled to the real one.
        static float UiScale => Mathf.Max(0.5f, Screen.height / 720f);
        static float UiWidth => Screen.width / UiScale;
        static Rect PauseButtonRect => new Rect(UiWidth - 126, 16, 110, 40);

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.pKey.wasPressedThisFrame))
            {
                SetPaused(!IsPaused);
                return;
            }

            var mouse = Mouse.current;
            if (!IsPaused && mouse != null && Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame)
            {
                var p = mouse.position.ReadValue();
                var guiPoint = new Vector2(p.x, Screen.height - p.y) / UiScale;
                if (PauseButtonRect.Contains(guiPoint)) SetPaused(true);
            }
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            dummyPage = false;
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = paused;

            if (paused)
            {
                pausedPlayer = FindAnyObjectByType<ExplorerPlayer>();
                if (pausedPlayer) pausedPlayer.enabled = false; // also releases the mouse
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                if (pausedPlayer) pausedPlayer.enabled = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void Load(string sceneName)
        {
            SetPaused(false);
#if UNITY_EDITOR
            // In the editor this works even if the scene is missing from Build Settings.
            var guids = UnityEditor.AssetDatabase.FindAssets(sceneName + " t:Scene");
            foreach (var guid in guids)
            {
                var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) != sceneName) continue;
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(sceneName);
        }

        public void GoToArena()
        {
            returnScene = SceneManager.GetActiveScene().name;
            Load(ArenaScene);
        }

        public void GoBack() => Load(string.IsNullOrEmpty(returnScene) ? LevelScene : returnScene);

        /// <summary>Places a dummy a few steps in front of the player; repeat presses fan them out.</summary>
        public TrainingDummy SpawnDummy(bool playerDummy)
        {
            var player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player) return null;
            var forward = player.visual.forward; forward.y = 0; forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);

            int slot = spawnCount++ % 15;
            int column = slot % 5, row = slot / 5;
            float side = ((column + 1) / 2) * (column % 2 == 1 ? 1.5f : -1.5f); // 0, +1.5, -1.5, +3, -3
            var spot = player.transform.position + forward * (3f + row * 1.8f) + right * side;
            if (Physics.Raycast(spot + Vector3.up * 4f, Vector3.down, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore))
                spot = hit.point;

            return TrainingDummy.Spawn(playerDummy, spot, Quaternion.LookRotation(-forward));
        }

        public void ClearDummies()
        {
            foreach (var dummy in TrainingDummy.All.ToArray()) Destroy(dummy.gameObject);
            spawnCount = 0;
        }

        void OnDestroy()
        {
            if (IsPaused) { Time.timeScale = 1f; AudioListener.pause = false; }
        }

        void OnGUI()
        {
            if (buttonStyle == null)
            {
                buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold };
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                titleStyle.normal.textColor = Color.white;
                noteStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
                noteStyle.normal.textColor = Color.white;
            }
            GUI.matrix = Matrix4x4.Scale(new Vector3(UiScale, UiScale, 1));

            if (!IsPaused)
            {
                if (GUI.Button(PauseButtonRect, "II  Pause", buttonStyle)) SetPaused(true);
                return;
            }

            // Dim the game, then draw the panel in the middle.
            var old = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.DrawTexture(new Rect(0, 0, UiWidth, 720), Texture2D.whiteTexture);
            GUI.color = old;

            float x = UiWidth / 2 - 160, y = 160;
            GUI.Box(new Rect(x, y, 320, 400), GUIContent.none);
            GUI.Label(new Rect(x, y + 16, 320, 44), dummyPage ? "Spawn Dummies" : "Paused", titleStyle);
            Rect Row(int i) => new Rect(x + 40, y + 76 + i * 62, 240, 48);

            if (dummyPage)
            {
                if (GUI.Button(Row(0), "+ Enemy Dummy", buttonStyle)) SpawnDummy(false);
                if (GUI.Button(Row(1), "+ Player Dummy", buttonStyle)) SpawnDummy(true);
                if (GUI.Button(Row(2), "Clear Dummies", buttonStyle)) ClearDummies();
                if (GUI.Button(Row(3), "Back", buttonStyle)) dummyPage = false;
                int enemies = 0, players = 0;
                foreach (var dummy in TrainingDummy.All) { if (dummy.isPlayerDummy) players++; else enemies++; }
                GUI.Label(new Rect(x, y + 330, 320, 50), $"Enemy: {enemies}   Player: {players}\nResume to watch", noteStyle);
                return;
            }

            if (GUI.Button(Row(0), "Resume", buttonStyle)) SetPaused(false);
            if (GUI.Button(Row(1), "Spawn Dummies", buttonStyle)) dummyPage = true;
            bool inArena = SceneManager.GetActiveScene().name == ArenaScene;
            if (GUI.Button(Row(2), inArena ? "Back to Level" : "Arena", buttonStyle))
            {
                if (inArena) GoBack(); else GoToArena();
            }
        }
    }
}
