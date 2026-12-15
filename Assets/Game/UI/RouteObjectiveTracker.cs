using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CombatGods
{
    /// <summary>Read-only HUD for the authored route: Mossgate, the Autumn Ruins, then Frostveil Pass and the
    /// Winter Bell. A second, smaller line lists the optional blessings (Fox at Stillmere, Stag at Stagcrown).</summary>
    public sealed class RouteObjectiveTracker : MonoBehaviour
    {
        const string ShrineScene = "MossgateShrine";
        const string RuinsScene = "AutumnRuins";
        static RouteObjectiveTracker current;

        readonly Health[] targets = new Health[2];
        readonly bool[] defeated = new bool[2];
        readonly Action[] deathHandlers = new Action[2];
        const int King = 0, Usurper = 1; // Usurper: the ruins dragon (now the Terror Bringer)

        internal enum Stage { EnterShrine, ClearWaves, DefeatKing, ReachRuins, DefeatUsurper, ReachFrostveil, WinArena, DefeatWarden, Victory }
        Stage stage = Stage.EnterShrine;
        ArenaWaves shrineWaves;
        ShrineArenaSeal shrineEntry;
        ShrineArenaSeal ruinsEntry;
        Terrain ruinsTerrain;
        ExplorerPlayer player;
        Canvas canvas;
        TMP_Text goal;
        TMP_Text sideGoal;
        Terrain frostveilTerrain;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            current = null;
            SceneManager.sceneLoaded -= InstallOnSingleLoad;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= InstallOnSingleLoad;
            SceneManager.sceneLoaded += InstallOnSingleLoad;
            InstallOnSingleLoad(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void InstallOnSingleLoad(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || !scene.IsValid() || !scene.isLoaded ||
                scene.name != ShrineScene ||
                (current && current.gameObject.scene == scene))
                return;

            var root = new GameObject("Route Objective Tracker", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(root, scene);
            current = root.AddComponent<RouteObjectiveTracker>();
            current.BuildHud();
            current.BindScene(scene);
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var loaded = SceneManager.GetSceneAt(i);
                if (loaded != scene) current.BindScene(loaded);
            }
        }

        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] != null) targets[i].Died -= deathHandlers[i];
            if (current == this) current = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) BindScene(scene);
        }

        void BindScene(Scene scene)
        {
            if (!scene.isLoaded) return;
            switch (scene.name)
            {
                case ShrineScene:
                    shrineWaves = FindNamed<ArenaWaves>(scene, "Shrine Court Waves");
                    shrineEntry = FindNamed<ShrineArenaSeal>(scene, "Arena Entry");
                    break;
                case RuinsScene:
                    ruinsEntry = FindNamed<ShrineArenaSeal>(scene, "Ruins Arena Entry");
                    ruinsTerrain = FindNamed<Terrain>(scene, "Ruins Terrain");
                    Watch(Usurper, FindNamed<Health>(scene, "Ruins Terror Bringer"));
                    break;
            }
        }

        static T FindNamed<T>(Scene scene, string objectName) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var component in root.GetComponentsInChildren<T>(true))
                    if (component.gameObject.name == objectName) return component;
            return null;
        }

        void Watch(int slot, Health health)
        {
            if (!health || targets[slot] == health || defeated[slot]) return;
            if (targets[slot]) targets[slot].Died -= deathHandlers[slot];
            targets[slot] = health;
            if (health.IsDead)
            {
                defeated[slot] = true;
                return;
            }

            deathHandlers[slot] = () => defeated[slot] = true;
            health.Died += deathHandlers[slot];
        }

        void LateUpdate()
        {
            if (!canvas) return;
            bool visible = !MossgateStory.OpeningActive && Time.timeScale > 0f;
            canvas.enabled = visible;
            if (!visible) return;

            // The shrine arena's own boss, whatever it is called.
            if (!targets[King] && !defeated[King] && shrineWaves)
            {
                var field = typeof(ArenaWaves).GetField("boss", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var boss = field?.GetValue(shrineWaves) as EnemyBrain;
                if (boss) Watch(King, boss.GetComponent<Health>());
            }

            bool atRuins = false;
            if (stage == Stage.ReachRuins)
            {
                if (!player) player = FindAnyObjectByType<ExplorerPlayer>();
                atRuins = (ruinsEntry && ruinsEntry.IsAwaitingCompletion) ||
                    (player && IsOnRuinsTerrain(player.transform.position));
            }

            bool atFrostveil = false;
            if (stage == Stage.ReachFrostveil)
            {
                if (!player) player = FindAnyObjectByType<ExplorerPlayer>();
                if (!frostveilTerrain)
                    foreach (var t in Terrain.activeTerrains)
                        if (t && t.name == "Frostveil Terrain") frostveilTerrain = t;
                atFrostveil = player && IsOnTerrain(frostveilTerrain, player.transform.position);
            }

            bool inShrine = shrineEntry && shrineEntry.IsAwaitingCompletion;
            bool wavesCleared = shrineWaves && shrineWaves.WaveCount > 0 &&
                                shrineWaves.CurrentWave >= shrineWaves.WaveCount;
            stage = Advance(stage, inShrine, wavesCleared, defeated[King], atRuins, defeated[Usurper]);
            stage = AdvanceWinter(stage, Application.CanStreamedLevelBeLoaded("FrostveilPass"), atFrostveil, FrostveilArena.Current);
            string next = GoalText(stage);
            if (goal.text != next) goal.text = next;
            string side = SideText(stage, FoxBlessing.IsGranted, StagcrownBlessing.Granted);
            if (sideGoal.text != side) sideGoal.text = side;
        }

        bool IsOnRuinsTerrain(Vector3 world) => IsOnTerrain(ruinsTerrain, world);

        static bool IsOnTerrain(Terrain terrain, Vector3 world)
        {
            if (!terrain || !terrain.terrainData) return false;
            Vector3 local = terrain.transform.InverseTransformPoint(world);
            Vector3 size = terrain.terrainData.size;
            if (local.x < 0 || local.z < 0 || local.x > size.x || local.z > size.z) return false;
            // The map is loaded additively in advance. Check the player's actual position,
            // including height so passing under an overlapping map doesn't count as arrival.
            float surface = terrain.terrainData.GetInterpolatedHeight(local.x / size.x, local.z / size.z);
            return local.y >= surface - 2f && local.y <= surface + 8f;
        }

        internal static Stage Advance(Stage currentStage, bool inShrine, bool wavesCleared,
                                      bool kingDefeated, bool atRuins, bool usurperDefeated)
        {
            // Observe each milestone in order. Preloading an arena or seeing a later state
            // cannot skip the earlier objectives. A failed shrine attempt starts over at its gate.
            switch (currentStage)
            {
                case Stage.EnterShrine:
                    return inShrine ? Stage.ClearWaves : currentStage;
                case Stage.ClearWaves:
                    if (!inShrine) return Stage.EnterShrine;
                    return wavesCleared ? Stage.DefeatKing : currentStage;
                case Stage.DefeatKing:
                    if (kingDefeated) return Stage.ReachRuins;
                    return inShrine ? currentStage : Stage.EnterShrine;
                case Stage.ReachRuins:
                    return atRuins ? Stage.DefeatUsurper : currentStage;
                case Stage.DefeatUsurper:
                    if (!usurperDefeated) return currentStage;
                    return Application.CanStreamedLevelBeLoaded("FrostveilPass") ? Stage.ReachFrostveil : Stage.Victory;
                default:
                    return currentStage;
            }
        }

        /// <summary>After the dragon: up Frostveil Pass to the arena at the Winter Gate, then its warden.
        /// Without Frostveil in the build, the dragon stays the ending.</summary>
        internal static Stage AdvanceWinter(Stage currentStage, bool frostveilInGame, bool atFrostveil, FrostveilArena.Phase arena)
        {
            switch (currentStage)
            {
                case Stage.Victory:
                    return frostveilInGame && arena != FrostveilArena.Phase.Won ? Stage.ReachFrostveil : currentStage;
                case Stage.ReachFrostveil:
                    if (arena == FrostveilArena.Phase.Won) return Stage.Victory;
                    if (arena == FrostveilArena.Phase.Boss) return Stage.DefeatWarden;
                    return atFrostveil || arena == FrostveilArena.Phase.Waves ? Stage.WinArena : currentStage;
                case Stage.WinArena:
                case Stage.DefeatWarden:
                    if (arena == FrostveilArena.Phase.Won) return Stage.Victory;
                    return arena == FrostveilArena.Phase.Boss ? Stage.DefeatWarden : Stage.WinArena;
                default:
                    return currentStage;
            }
        }

        static string SideText(Stage currentStage, bool fox, bool stag)
        {
            if (currentStage == Stage.Victory || (fox && stag)) return "";
            if (!fox && !stag) return "Optional: Fox and Stag blessings";
            return fox ? "Optional: Stag blessing" : "Optional: Fox blessing";
        }

        static string GoalText(Stage currentStage)
        {
            switch (currentStage)
            {
                case Stage.ClearWaves: return "Clear the shrine waves";
                case Stage.DefeatKing: return "Defeat the Corrupted Knight";
                case Stage.ReachRuins: return "Go to the Autumn Ruins";
                case Stage.DefeatUsurper: return "Slay the Terror Bringer";
                case Stage.ReachFrostveil: return "Climb Frostveil Pass to save Lira";
                case Stage.WinArena: return "Hold the Winter Gate";
                case Stage.DefeatWarden: return "Defeat the Usurper and free Lira";
                case Stage.Victory: return "Victory!";
                default: return "Enter the shrine";
            }
        }

        void BuildHud()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 21;
            canvas.pixelPerfect = true;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            // Match the built-in clock: top-left (24, -18), height 52, then a 10 px gap.
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            goal = MakeLine("Current Objective", 80, 25, new Color32(255, 235, 189, 255), FontStyles.Bold);
            goal.text = GoalText(Stage.EnterShrine);
            sideGoal = MakeLine("Optional Objectives", 112, 17, new Color32(226, 205, 160, 255), FontStyles.Normal);
            sideGoal.rectTransform.sizeDelta = new Vector2(820, 26);
            sideGoal.text = SideText(Stage.EnterShrine, false, false);
        }

        TMP_Text MakeLine(string label, float top, float size, Color32 color, FontStyles weight)
        {
            var node = new GameObject(label, typeof(RectTransform));
            var rect = (RectTransform)node.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(24, -top);
            rect.sizeDelta = new Vector2(470, 32);
            var line = node.AddComponent<TextMeshProUGUI>();
            line.font = GameUIFont.Tmp;
            line.fontSize = size;
            line.fontStyle = weight;
            line.alignment = TextAlignmentOptions.MidlineLeft;
            line.color = color;
            line.outlineColor = new Color32(25, 15, 9, 255);
            line.outlineWidth = 0.25f;
            line.raycastTarget = false;
            return line;
        }
    }
}
