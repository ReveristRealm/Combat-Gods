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
    /// Warm parchment and oak-wood Pause Menu (top-right Pause button + centered panel).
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
        bool dummyPage;
        bool enemyPage;
        int spawnCount, enemySpawnCount;
        GameObject enemyPageObj;
        TMP_Text enemyStatsText;
        TMP_Text arenaBtnLabel;

        TMP_FontAsset uiFont;
        GameObject pauseBtnObj;
        GameObject overlayObj;
        GameObject mainPageObj;
        GameObject dummyPageObj;
        TMP_Text titleText;
        TMP_Text dummyStatsText;
        TMP_Text spawnBtnLabel;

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
    uiFont = Resources.Load<TMP_FontAsset>(
    "Fonts & Materials/LiberationSans SDF"
);

if (!uiFont)
    uiFont = TMP_Settings.defaultFontAsset;

    EnsureEventSystem();
    BuildUI();
    RefreshView();

    if (FindAnyObjectByType<PauseMenuManager>() != null)
    {
        pauseBtnObj.SetActive(false);
    }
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
    dummyPage = false;
    enemyPage = false;

    RefreshView();
}

public void CloseToSettings()
{
    IsPaused = false;

    if (overlayObj)
        overlayObj.SetActive(false);

    if (pauseBtnObj)
        pauseBtnObj.SetActive(false);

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
            dummyPage = false;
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
            if (pauseBtnObj)
{
    bool hasSettingsMenu =
        FindAnyObjectByType<PauseMenuManager>() != null;

    pauseBtnObj.SetActive(!IsPaused && !hasSettingsMenu);
}
            if (overlayObj) overlayObj.SetActive(IsPaused);
            if (!IsPaused) return;

            if (titleText) titleText.text = dummyPage ? "Spawn Dummies" : enemyPage ? "Spawn Enemy" : "Paused";
            if (mainPageObj) mainPageObj.SetActive(!dummyPage && !enemyPage);
            if (dummyPageObj) dummyPageObj.SetActive(dummyPage);
            if (enemyPageObj) enemyPageObj.SetActive(enemyPage);

            bool inArena = InArena;
            if (spawnBtnLabel) spawnBtnLabel.text = inArena ? "Back to Level" : "Back to Spawn";
            if (arenaBtnLabel) arenaBtnLabel.text = inArena ? "Spawn Enemy" : "Arena";

            if (enemyPage && enemyStatsText)
            {
                int alive = 0;
                foreach (var enemy in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
                    if (enemy.State != EnemyState.Dead) alive++;
                enemyStatsText.text = $"Enemies in arena: {alive}\nResume to fight";
            }

            if (dummyPage && dummyStatsText)
            {
                int enemies = 0, players = 0;
                foreach (var dummy in TrainingDummy.All)
                {
                    if (dummy.isPlayerDummy) players++;
                    else enemies++;
                }
                dummyStatsText.text = $"Enemy: {enemies}   Player: {players}\nResume to watch";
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

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            var rootRect = canvasGo.GetComponent<RectTransform>();

            // Top-right Pause button
            var pauseBtn = CreateStyledButton("PauseButton", rootRect, new Vector2(148f, 48f), new Vector2(-24f, -18f), "II  Pause", 19, () => SetPaused(true));
            var pRect = pauseBtn.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(1f, 1f);
            pRect.anchorMax = new Vector2(1f, 1f);
            pRect.pivot = new Vector2(1f, 1f);
            pauseBtnObj = pauseBtn.gameObject;

            // Dimmed overlay
            var dimRect = CreateRect("PauseOverlay", rootRect, Vector2.zero, Vector2.zero);
            dimRect.anchorMin = Vector2.zero;
            dimRect.anchorMax = Vector2.one;
            var dimImg = dimRect.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.08f, 0.05f, 0.03f, 0.58f);
            overlayObj = dimRect.gameObject;

            // Outer oak wood panel
            var woodFrame = CreateRect("WoodPanel", dimRect, new Vector2(400f, 460f), Vector2.zero);
            woodFrame.gameObject.AddComponent<Image>().color = WoodDark;
            var woodOut = woodFrame.gameObject.AddComponent<Outline>();
            woodOut.effectColor = BronzeTrim;
            woodOut.effectDistance = new Vector2(2f, -2f);

            // Inner parchment panel
            var card = CreateRect("ParchmentCard", woodFrame, new Vector2(376f, 436f), Vector2.zero);
            card.gameObject.AddComponent<Image>().color = Parchment;
            var cardOut = card.gameObject.AddComponent<Outline>();
            cardOut.effectColor = new Color(0.55f, 0.39f, 0.20f, 0.7f);
            cardOut.effectDistance = new Vector2(1.5f, -1.5f);

            // Title
            var titleRect = CreateRect("Title", card, new Vector2(340f, 52f), new Vector2(0f, 165f));
            titleText = titleRect.gameObject.	AddComponent<TextMeshProUGUI>();
            titleText.font = uiFont;
            titleText.fontSize = 32;
            titleText.fontStyle = FontStyles.Bold;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.color = InkDark;

            // Main page
            var mainRect = CreateRect("MainPage", card, new Vector2(340f, 300f), new Vector2(0f, -24f));
            mainPageObj = mainRect.gameObject;
            var mainSize = new Vector2(280f, 50f);
            CreateStyledButton("ResumeBtn", mainRect, mainSize,
    new Vector2(0f, 112f), "Back to Settings", 21, () =>
{
    if (FindAnyObjectByType<PauseMenuManager>() != null)
        CloseToSettings();
    else
        SetPaused(false);
});
            var arenaBtn = CreateStyledButton("ArenaBtn", mainRect, mainSize, new Vector2(0f, 52f), "Arena", 21, () =>
            {
                if (InArena) { enemyPage = true; RefreshView(); }
                else OpenArena();
            });
            arenaBtnLabel = arenaBtn.GetComponentInChildren<TextMeshProUGUI>();
            CreateStyledButton("DummiesBtn", mainRect, mainSize, new Vector2(0f, -8f), "Spawn Dummies", 21, () => { dummyPage = true; RefreshView(); });
            var spawnBtn = CreateStyledButton("SpawnBtn", mainRect, mainSize, new Vector2(0f, -68f), "Back to Spawn", 21, () =>
            {
                if (InArena) GoBack();
                else GoToArena();
            });
            spawnBtnLabel = spawnBtn.GetComponentInChildren<TextMeshProUGUI>();
            CreateStyledButton("HitEnemiesBtn", mainRect, mainSize, new Vector2(0f, -128f), "Test: Hit Enemies", 21, () => HitNearbyEnemies());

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

            // Dummies page
            var dummyRect = CreateRect("DummyPage", card, new Vector2(340f, 340f), new Vector2(0f, -34f));
            dummyPageObj = dummyRect.gameObject;
            CreateStyledButton("EnemyDummyBtn", dummyRect, new Vector2(280f, 52f), new Vector2(0f, 108f), "+ Enemy Dummy", 19, () => SpawnDummy(false));
            CreateStyledButton("PlayerDummyBtn", dummyRect, new Vector2(280f, 52f), new Vector2(0f, 44f), "+ Player Dummy", 19, () => SpawnDummy(true));
            CreateStyledButton("ClearDummiesBtn", dummyRect, new Vector2(280f, 52f), new Vector2(0f, -20f), "Clear Dummies", 19, ClearDummies);
            CreateStyledButton("BackBtn", dummyRect, new Vector2(280f, 52f), new Vector2(0f, -84f), "Back", 19, () => { dummyPage = false; RefreshView(); });

            var statsRect = CreateRect("DummyStats", dummyRect, new Vector2(320f, 48f), new Vector2(0f, -142f));
            dummyStatsText = statsRect.gameObject.	AddComponent<TextMeshProUGUI>();
            dummyStatsText.font = uiFont;
            dummyStatsText.fontSize = 15;
            dummyStatsText.alignment = TextAlignmentOptions.Center;
            dummyStatsText.color = InkDark;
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
            txt.fontSize = fontSize;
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
}
