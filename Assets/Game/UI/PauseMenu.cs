using System.Collections.Generic;
using UnityEngine.TextCore.LowLevel;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace CombatGods
{
    /// <summary>
    /// Warm parchment and oak-wood pause panel with an experience HUD.
    /// Esc or P toggles pause.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PauseMenu : MonoBehaviour
    {
        const string ArenaScene = "EnemyTestArena";
        const string LevelScene = "MossgateShrine";

        static readonly Color WoodDark = new Color(0.28f, 0.17f, 0.10f, 0.98f);
        static readonly Color BronzeTrim = new Color(0.76f, 0.56f, 0.25f, 0.95f);
        static readonly Color Parchment = new Color(0.93f, 0.87f, 0.74f, 0.98f);
        static readonly Color BtnNormal = new Color(0.89f, 0.81f, 0.65f, 1f);
        static readonly Color BtnHover = new Color(0.97f, 0.92f, 0.80f, 1f);
        static readonly Color BtnPress = new Color(0.78f, 0.67f, 0.48f, 1f);
        static readonly Color InkDark = new Color(0.20f, 0.12f, 0.08f, 1f);

        public bool IsPaused { get; private set; }

        static string returnScene;
        ExplorerPlayer pausedPlayer;
        bool enemyPage, audioPage, controlsPage;
        int spawnCount, enemySpawnCount;
        GameObject enemyPageObj, audioPageObj, audioButtonObj, controlsPageObj;
        TMP_Text enemyStatsText;

        TMP_FontAsset uiFont;
        GameObject experienceHud;
        TMP_Text experienceLabel;
        RectTransform experienceFill;
        TMP_Text levelUpLabel;
        float levelUpUntil;
        int shownExperience = -1;
        GameObject overlayObj;
        GameObject mainPageObj;
        TMP_Text titleText;
        RectTransform menuFrame, menuCard;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { returnScene = null; SceneManager.sceneLoaded -= OnSceneLoaded; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded += OnSceneLoaded; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void FirstScene() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<PauseMenu>()) return;
            if (!FindAnyObjectByType<PlayerSpawnPoint>() && !FindAnyObjectByType<ExplorerPlayer>()) return;
            new GameObject("Pause Menu").AddComponent<PauseMenu>();
        }

       void Awake()
{
    uiFont = GameUIFont.Tmp;

    EnsureEventSystem();
    BuildUI();
    RefreshView();

}

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>()) return;
            var es = new GameObject("EventSystem");
            DontDestroyOnLoad(es);
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

       void Update()
{
        if (MossgateStory.OpeningActive || VictoryScreen.IsOpen) return;

    if (FindAnyObjectByType<PauseMenuManager>() != null)
        return;

    var keyboard = Keyboard.current;

    if (keyboard != null &&
        (keyboard.escapeKey.wasPressedThisFrame ||
         keyboard.pKey.wasPressedThisFrame))
    {
        SetPaused(!IsPaused);
    }
}

public void OpenFromSettings()
{
    IsPaused = true;
    enemyPage = false;
    audioPage = false;
    controlsPage = false;

    RefreshView();
}

public void CloseToSettings()
{
    IsPaused = false;

    if (overlayObj)
        overlayObj.SetActive(false);

    var settings = FindAnyObjectByType<PauseMenuManager>();

    if (settings != null)
        settings.BackToSettings();
}

        public void SetPaused(bool paused)
        {
            var settings = FindAnyObjectByType<PauseMenuManager>();

if (settings != null)
{
    if (paused)
    {
        settings.PauseGame();
    }
    else
    {
        settings.ResumeGame();
    }

    return;
}
            IsPaused = paused;
            enemyPage = false;
            audioPage = false;
            controlsPage = false;
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = paused;

            if (paused)
            {
                pausedPlayer = FindAnyObjectByType<ExplorerPlayer>();
                if (pausedPlayer) pausedPlayer.enabled = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                if (pausedPlayer) pausedPlayer.enabled = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            RefreshView();
        }

        void RefreshView()
        {
            if (overlayObj) overlayObj.SetActive(IsPaused);
            if (!IsPaused) return;

            if (titleText) titleText.text = enemyPage ? "Spawn Enemy" : audioPage ? "Audio Settings" : controlsPage ? "Controls" : "Paused";
            if (mainPageObj) mainPageObj.SetActive(!enemyPage && !audioPage && !controlsPage);
            if (controlsPageObj) controlsPageObj.SetActive(controlsPage);
            if (audioPageObj) audioPageObj.SetActive(audioPage);
            if (audioButtonObj) audioButtonObj.SetActive(FindAnyObjectByType<AudioSettingsManager>());
            if (enemyPageObj) enemyPageObj.SetActive(enemyPage);

            bool expanded = audioPage || enemyPage || controlsPage;
            menuFrame.sizeDelta = new Vector2(400f, expanded ? 512f : 322f);
            menuCard.sizeDelta = new Vector2(376f, expanded ? 488f : 298f);
            titleText.rectTransform.anchoredPosition = new Vector2(0f, expanded ? 198f : 105f);

            if (enemyPage && enemyStatsText)
            {
                int alive = 0;
                foreach (var enemy in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
                    if (enemy.State != EnemyState.Dead) alive++;
                enemyStatsText.text = $"Enemies in arena: {alive}\nResume to fight";
            }

        }

        void Load(string sceneName)
        {
            SetPaused(false);
#if UNITY_EDITOR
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
            if (SceneManager.GetActiveScene().name == LevelScene)
            {
                SetPaused(false);
                var player = FindAnyObjectByType<ExplorerPlayer>();
                PlayerSpawnPoint spawn = null;
                foreach (var sp in FindObjectsByType<PlayerSpawnPoint>(FindObjectsSortMode.None))
                {
                    if (sp.gameObject.scene.name == LevelScene)
                    {
                        spawn = sp;
                        break;
                    }
                }
                if (player)
                {
                    Vector3 pos = spawn ? spawn.transform.position : new Vector3(-8f, 0.25f, -20f);
                    Quaternion rot = spawn ? spawn.transform.rotation : Quaternion.identity;
                    var cc = player.GetComponent<CharacterController>();
                    if (cc) cc.enabled = false;
                    player.transform.SetPositionAndRotation(pos, rot);
                    if (cc) cc.enabled = true;
                }
                foreach (var seal in FindObjectsByType<ShrineArenaSeal>(FindObjectsSortMode.None))
                    seal.ReopenEntrance();
                return;
            }

            returnScene = SceneManager.GetActiveScene().name;
            Load(LevelScene);
        }

        public void GoBack() => Load(string.IsNullOrEmpty(returnScene) ? LevelScene : returnScene);

        static bool InArena => SceneManager.GetActiveScene().name == ArenaScene;

        public void OpenArena()
        {
            if (InArena) return;
            returnScene = SceneManager.GetActiveScene().name;
            Load(ArenaScene);
        }

        /// <summary>Places an enemy a few steps in front of the player, facing them; repeat presses fan them out.</summary>
        public EnemyBrain SpawnEnemy(EnemyBrain prefab)
        {
            var player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player || !prefab) return null;
            var forward = player.visual.forward; forward.y = 0; forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);

            int slot = enemySpawnCount++ % 15;
            int column = slot % 5, row = slot / 5;
            float side = ((column + 1) / 2) * (column % 2 == 1 ? 2.2f : -2.2f);
            var from = player.transform.position;
            var wanted = from + forward * (7f + row * 2.5f) + right * side;
            // Facing a wall or the arena edge? Use the nearest walkable spot instead.
            if (!NavMesh.SamplePosition(wanted, out var spot, 2f, NavMesh.AllAreas)
                && !NavMesh.SamplePosition(from - forward * 7f, out spot, 2f, NavMesh.AllAreas)
                && !NavMesh.SamplePosition(wanted, out spot, 40f, NavMesh.AllAreas)) return null;

            var look = from - spot.position; look.y = 0;
            var rotation = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity;
            var enemy = Instantiate(prefab, spot.position, rotation);
            enemy.name = prefab.name;
            RefreshView();
            return enemy;
        }

        public void ClearEnemies()
        {
            foreach (var enemy in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
            {
                enemy.gameObject.SetActive(false); // gone from the count straight away
                Destroy(enemy.gameObject);
            }
            enemySpawnCount = 0;
            RefreshView();
        }

        public TrainingDummy SpawnDummy(bool playerDummy)
        {
            var player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player) return null;
            var forward = player.visual.forward; forward.y = 0; forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);

            int slot = spawnCount++ % 15;
            int column = slot % 5, row = slot / 5;
            float side = ((column + 1) / 2) * (column % 2 == 1 ? 1.5f : -1.5f);
            var spot = player.transform.position + forward * (3f + row * 1.8f) + right * side;
            if (Physics.Raycast(spot + Vector3.up * 4f, Vector3.down, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore))
                spot = hit.point;

            var d = TrainingDummy.Spawn(playerDummy, spot, Quaternion.LookRotation(-forward));
            RefreshView();
            return d;
        }

        /// <summary>Testing aid until the player can attack: damages every enemy near the player so
        /// abilities that trigger on damage or death can be seen.</summary>
        public void HitNearbyEnemies(float damage = 25f, float radius = 15f)
        {
            var player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player) return;
            foreach (var enemy in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None)) // snapshot, so new mini slimes aren't hit too
                if (Vector3.Distance(enemy.transform.position, player.transform.position) <= radius)
                    enemy.GetComponent<Health>().TakeDamage(damage, player.transform.position);
        }

        public void ClearDummies()
        {
            foreach (var dummy in TrainingDummy.All.ToArray()) Destroy(dummy.gameObject);
            spawnCount = 0;
            RefreshView();
        }

        void OnDestroy()
        {
            if (IsPaused) { Time.timeScale = 1f; AudioListener.pause = false; }
        }

        void BuildUI()
        {
            var canvasGo = new GameObject("PauseCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            canvas.pixelPerfect = true;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            var rootRect = canvasGo.GetComponent<RectTransform>();

            BuildExperienceHud(rootRect);

            // Dimmed overlay
            var dimRect = CreateRect("PauseOverlay", rootRect, Vector2.zero, Vector2.zero);
            dimRect.anchorMin = Vector2.zero;
            dimRect.anchorMax = Vector2.one;
            var dimImg = dimRect.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.08f, 0.05f, 0.03f, 0.58f);
            overlayObj = dimRect.gameObject;

            // Outer oak wood panel
            var woodFrame = CreateRect("WoodPanel", dimRect, new Vector2(400f, 512f), Vector2.zero);
            menuFrame = woodFrame;
            woodFrame.gameObject.AddComponent<Image>().color = WoodDark;
            var woodOut = woodFrame.gameObject.AddComponent<Outline>();
            woodOut.effectColor = BronzeTrim;
            woodOut.effectDistance = new Vector2(2f, -2f);

            // Inner parchment panel
            var card = CreateRect("ParchmentCard", woodFrame, new Vector2(376f, 488f), Vector2.zero);
            menuCard = card;
            card.gameObject.AddComponent<Image>().color = Parchment;
            var cardOut = card.gameObject.AddComponent<Outline>();
            cardOut.effectColor = new Color(0.55f, 0.39f, 0.20f, 0.7f);
            cardOut.effectDistance = new Vector2(1.5f, -1.5f);

            // Title
            var titleRect = CreateRect("Title", card, new Vector2(340f, 52f), new Vector2(0f, 198f));
            titleText = titleRect.gameObject.	AddComponent<TextMeshProUGUI>();
            titleText.font = uiFont;
            titleText.fontSize = 34;
            titleText.fontStyle = FontStyles.Bold;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.color = InkDark;

            // Main page
            var mainRect = CreateRect("MainPage", card, new Vector2(340f, 199f), new Vector2(0f, -29f));
            mainPageObj = mainRect.gameObject;
            var mainSize = new Vector2(280f, 50f);
            CreateStyledButton("ResumeBtn", mainRect, mainSize,
    new Vector2(0f, 64f), FindAnyObjectByType<PauseMenuManager>() ? "Back to Settings" : "Resume", 21, () =>
{
    if (FindAnyObjectByType<PauseMenuManager>() != null)
        CloseToSettings();
    else
        SetPaused(false);
});

            CreateStyledButton("ControlsBtn", mainRect, mainSize, new Vector2(0f, 0f),
                "Controls", 21, () => { controlsPage = true; RefreshView(); });

            audioButtonObj = CreateStyledButton("AudioSettingsBtn", mainRect, mainSize, new Vector2(0f, -64f),
                "Audio Settings", 21, () => { audioPage = true; RefreshView(); }).gameObject;

            BuildControlsPage(card, mainSize);

            var audioRect = CreateRect("AudioSettingsPage", card, new Vector2(340f, 350f), new Vector2(0f, -24f));
            audioPageObj = audioRect.gameObject;
            CreateVolumeSlider(audioRect, "Master", "MasterVolume", 126f, (m, v) => m.SetMasterVolume(v));
            CreateVolumeSlider(audioRect, "Music", "MusicVolume", 61f, (m, v) => m.SetMusicVolume(v));
            CreateVolumeSlider(audioRect, "Forest ambience", "AmbienceVolume", -4f, (m, v) => m.SetAmbienceVolume(v));
            CreateVolumeSlider(audioRect, "Sound effects", "SFXVolume", -69f, (m, v) => m.SetSFXVolume(v));
            CreateStyledButton("AudioBackBtn", audioRect, mainSize, new Vector2(0f, -143f), "Back", 19,
                () => { audioPage = false; RefreshView(); });

            // Enemy spawn page (arena only): one button per roster entry.
            var enemyRect = CreateRect("EnemyPage", card, new Vector2(340f, 340f), new Vector2(0f, -34f));
            enemyPageObj = enemyRect.gameObject;
            var enemySize = new Vector2(280f, 42f);
            float y = 138f;
            var roster = Resources.Load<ArenaRoster>("ArenaRoster");
            if (roster)
                foreach (var entry in roster.enemies)
                {
                    var prefab = entry.prefab;
                    CreateStyledButton("Spawn " + entry.label, enemyRect, enemySize, new Vector2(0f, y), "+ " + entry.label, 18, () => SpawnEnemy(prefab));
                    y -= 48f;
                }
            CreateStyledButton("ClearEnemiesBtn", enemyRect, enemySize, new Vector2(0f, y), "Clear Enemies", 18, ClearEnemies);
            CreateStyledButton("EnemyBackBtn", enemyRect, enemySize, new Vector2(0f, y - 48f), "Back", 18, () => { enemyPage = false; RefreshView(); });

            var enemyStatsRect = CreateRect("EnemyStats", enemyRect, new Vector2(320f, 40f), new Vector2(0f, -158f));
            enemyStatsText = enemyStatsRect.gameObject.	AddComponent<TextMeshProUGUI>();
            enemyStatsText.font = uiFont;
            enemyStatsText.fontSize = 14;
            enemyStatsText.alignment = TextAlignmentOptions.Center;
            enemyStatsText.color = InkDark;

        }

        void BuildExperienceHud(RectTransform root)
        {
            var frame = CreateRect("Experience HUD", root, new Vector2(216f, 58f), Vector2.zero);
            frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.one;
            frame.anchoredPosition = new Vector2(-24f, -18f);
            var background = frame.gameObject.AddComponent<Image>();
            background.color = WoodDark;
            background.raycastTarget = false;
            var trim = frame.gameObject.AddComponent<Outline>();
            trim.effectColor = BronzeTrim;
            trim.effectDistance = new Vector2(1.5f, -1.5f);
            experienceHud = frame.gameObject;

            experienceLabel = CreateRect("Experience Label", frame, new Vector2(194f, 26f), new Vector2(0f, 10f))
                .gameObject.AddComponent<TextMeshProUGUI>();
            experienceLabel.font = uiFont;
            experienceLabel.fontSize = 18f;
            experienceLabel.fontStyle = FontStyles.Bold;
            experienceLabel.color = Parchment;
            experienceLabel.alignment = TextAlignmentOptions.Center;
            experienceLabel.raycastTarget = false;

            var track = CreateRect("Experience Track", frame, new Vector2(194f, 10f), new Vector2(0f, -13f));
            var trackImage = track.gameObject.AddComponent<Image>();
            trackImage.color = new Color32(30, 20, 16, 255);
            trackImage.raycastTarget = false;

            experienceFill = CreateRect("Experience Progress", track, Vector2.zero, Vector2.zero);
            experienceFill.anchorMin = Vector2.zero;
            experienceFill.anchorMax = new Vector2(0f, 1f);
            var fill = experienceFill.gameObject.AddComponent<Image>();
            fill.color = BronzeTrim;
            fill.raycastTarget = false;

            levelUpLabel = CreateRect("Level Up", frame, new Vector2(216f, 28f), new Vector2(0f, -47f))
                .gameObject.AddComponent<TextMeshProUGUI>();
            levelUpLabel.font = uiFont;
            levelUpLabel.fontSize = 20f;
            levelUpLabel.fontStyle = FontStyles.Bold;
            levelUpLabel.color = Parchment;
            levelUpLabel.alignment = TextAlignmentOptions.Center;
            levelUpLabel.raycastTarget = false;
            levelUpLabel.gameObject.SetActive(false);
            UpdateExperienceHud();
        }

        void LateUpdate() => UpdateExperienceHud();

        void UpdateExperienceHud()
        {
            if (!experienceHud) return;
            bool show = Time.timeScale > 0f;
            if (experienceHud.activeSelf != show) experienceHud.SetActive(show);
            int xp = PlayerCombat.SessionExperience;
            if (xp != shownExperience)
            {
                int threshold = PlayerCombat.ExperiencePerLevel;
                int level = PlayerCombat.SessionLevel;
                if (shownExperience >= 0 && level > 1 + shownExperience / threshold)
                {
                    levelUpLabel.text = $"Level up!  Lv {level}";
                    levelUpUntil = Time.time + 3f;
                }
                else if (xp < shownExperience)
                    levelUpUntil = 0f;

                shownExperience = xp;
                int progress = xp % threshold;
                experienceLabel.text = $"Lv {level}   •   {progress} / {threshold} XP";
                experienceFill.anchorMax = new Vector2((float)progress / threshold, 1f);
            }

            bool showLevelUp = Time.time < levelUpUntil;
            if (levelUpLabel.gameObject.activeSelf != showLevelUp)
                levelUpLabel.gameObject.SetActive(showLevelUp);
        }

        // Every binding in the game, so nobody has to ask. Keep in step with the input code.
        static readonly string[,] Controls =
        {
            { "W A S D", "Move" },
            { "Mouse", "Look" },
            { "Shift", "Sprint" },
            { "Space", "Jump" },
            { "F", "Dash" },
            { "Left click", "Attack (tap for combo)" },
            { "Hold right click", "Block" },
            { "Tab / middle click", "Lock on to an enemy" },
            { "Q / E", "Switch locked target" },
            { "E", "Use, read, fish" },
            { "Q", "Stop fishing" },
            { "T", "Inventory" },
            { "Shift + T", "Skip time of day" },
            { "M", "Mute music" },
            { "Esc / P", "Pause" },
        };

        void BuildControlsPage(RectTransform card, Vector2 buttonSize)
        {
            var page = CreateRect("ControlsPage", card, new Vector2(350f, 488f), Vector2.zero);
            controlsPageObj = page.gameObject;
            for (int i = 0; i < Controls.GetLength(0); i++)
            {
                float y = 156f - i * 22f;
                CreateControlText(page, Controls[i, 0], new Vector2(-95f, y), 150f, FontStyles.Bold);
                CreateControlText(page, Controls[i, 1], new Vector2(80f, y), 190f, FontStyles.Normal);
            }
            CreateStyledButton("ControlsBackBtn", page, new Vector2(buttonSize.x, 40f), new Vector2(0f, -207f), "Back", 18,
                () => { controlsPage = false; RefreshView(); });
        }

        void CreateControlText(RectTransform parent, string value, Vector2 position, float width, FontStyles style)
        {
            var text = CreateRect(value, parent, new Vector2(width, 22f), position).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = uiFont;
            text.text = value;
            text.fontSize = 15f;
            text.fontStyle = style;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.color = InkDark;
            text.raycastTarget = false;
        }

        void CreateVolumeSlider(RectTransform parent, string label, string preference, float y, System.Action<AudioSettingsManager, float> apply)
        {
            var text = CreateRect(label + " Label", parent, new Vector2(280f, 24f), new Vector2(0f, y + 18f))
                .gameObject.AddComponent<TextMeshProUGUI>();
            text.font = uiFont;
            text.fontSize = 20f;
            text.fontStyle = FontStyles.Bold;
            text.color = InkDark;
            text.raycastTarget = false;

            var rect = CreateRect(label + " Slider", parent, new Vector2(280f, 24f), new Vector2(0f, y - 8f));
            var track = CreateRect("Track", rect, Vector2.zero, Vector2.zero);
            track.anchorMin = new Vector2(0f, 0.3f);
            track.anchorMax = new Vector2(1f, 0.7f);
            track.gameObject.AddComponent<Image>().color = WoodDark;
            var area = CreateRect("Handle Area", rect, new Vector2(-18f, 0f), Vector2.zero);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            var handle = CreateRect("Handle", area, new Vector2(18f, 22f), Vector2.zero);
            var image = handle.gameObject.AddComponent<Image>();
            image.color = BronzeTrim;

            var slider = rect.gameObject.AddComponent<Slider>();
            slider.targetGraphic = image;
            slider.handleRect = handle;
            slider.maxValue = 100f;
            slider.wholeNumbers = true;
            slider.SetValueWithoutNotify(PlayerPrefs.GetFloat(preference, 100f));
            text.text = $"{label}: {slider.value:0}%";
            slider.onValueChanged.AddListener(value =>
            {
                text.text = $"{label}: {value:0}%";
                var manager = FindAnyObjectByType<AudioSettingsManager>();
                if (manager) apply(manager, value);
            });
        }

        Button CreateStyledButton(string name, RectTransform parent, Vector2 size, Vector2 pos, string label, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            var rt = CreateRect(name, parent, size, pos);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = BtnNormal;

            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = WoodDark;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var btn = rt.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = BtnNormal;
            colors.highlightedColor = BtnHover;
            colors.pressedColor = BtnPress;
            colors.selectedColor = BtnHover;
            btn.colors = colors;
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var txtRect = CreateRect("Label", rt, size, Vector2.zero);
            var txt = txtRect.gameObject.	AddComponent<TextMeshProUGUI>();
            txt.font = uiFont;
            txt.text = label;
            txt.fontSize = fontSize + 2;
            txt.margin = new Vector4(10f, 1f, 10f, 1f);
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = InkDark;
            txt.raycastTarget = false;

            return btn;
        }

        static RectTransform CreateRect(string name, RectTransform parent, Vector2 size, Vector2 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }
    }

    internal static class GameUIFont
    {
        static Font inter;
        static Font builtIn;
        static TMP_FontAsset interSdf;
        static TMP_FontAsset originalDefault;
        static bool isReady;

        // Statics outlive Play mode when domain reload is off, but the font built at runtime doesn't.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFont() { isReady = false; interSdf = null; }

        static void EnsureFont()
        {
            if (isReady) return;
            isReady = true;
            builtIn = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            inter = Resources.Load<Font>("CombatGodsInter");
            // TMP's default may still point at the font from an earlier Play, so load the stock one if it's gone.
            originalDefault = TMP_Settings.defaultFontAsset;
            if (!originalDefault)
                originalDefault = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (!inter) return;
            interSdf = TMP_FontAsset.CreateFontAsset(inter, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
            if (interSdf)
            {
                interSdf.name = "Combat Gods Inter SDF";
                if (originalDefault)
                    interSdf.fallbackFontAssetTable = new List<TMP_FontAsset> { originalDefault };
            }
        }

        public static Font Legacy
        {
            get { EnsureFont(); return inter ? inter : builtIn; }
        }

        public static TMP_FontAsset Tmp
        {
            get { EnsureFont(); return interSdf ? interSdf : originalDefault; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            EnsureFont();
            if (interSdf) TMP_Settings.defaultFontAsset = interSdf;
            SceneManager.sceneLoaded -= ApplyAuthoredText;
            SceneManager.sceneLoaded += ApplyAuthoredText;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyFirstScene() => ApplyAuthoredText(SceneManager.GetActiveScene(), LoadSceneMode.Single);

        // Only game scenes; explicitly different/icon fonts and sample scenes retain their own typography.
        static void ApplyAuthoredText(Scene scene, LoadSceneMode mode)
        {
            if (!scene.IsValid() || !scene.isLoaded || !scene.path.StartsWith("Assets/Scenes/")) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (inter)
                {
                    foreach (var text in root.GetComponentsInChildren<Text>(true))
                        if (!text.font || text.font == builtIn) text.font = inter;

                    foreach (var text in root.GetComponentsInChildren<TextMesh>(true))
                    {
                        if (text.font && text.font != builtIn) continue;
                        text.font = inter;
                        if (text.TryGetComponent<MeshRenderer>(out var renderer))
                            renderer.sharedMaterial = inter.material;
                    }
                }

                if (interSdf)
                    foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                        if (!text.font || text.font == originalDefault) text.font = interSdf;
            }
        }
    }
}
