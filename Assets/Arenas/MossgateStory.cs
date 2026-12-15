using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace CombatGods
{
    // Story presentation on top of the existing sealed court fight. It never spawns or opens gates.
    public sealed class MossgateStory : MonoBehaviour
    {
        const string Intro = "Zogratis, King of the North, has silenced the shrine bells and seized Mossgate, and his dragons hold the ruins and the Winter Gate. Without the bells, the seasons cannot turn." +
            "\n\nYou are the Bellbearer. Defeat Zogratis, slay the Terror Bringer in the Autumn Ruins, then face the Usurper Dragon at the Winter Gate.";
        static bool openingSeen;
        static MossgateStory openingOwner;
        internal static bool OpeningActive => openingOwner != null;
        static int advanceFrame = -1;
        internal static bool ConsumedJumpThisFrame => advanceFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOpening()
        {
            openingSeen = false;
            openingOwner = null;
            advanceFrame = -1;
        }
        GameObject openingCard, storyPanel;
        bool choiceMade;
        float oldTimeScale;

        internal void Initialize(ArenaWaves arena, ShrineArenaSeal seal, EnemyBrain boss)
        {
            var kingHealth = boss.GetComponent<Health>();
            if (!kingHealth) return;
            boss.gameObject.name = "King Zogratis";
            kingHealth.maxHealth = 250f;
            kingHealth.ResetHealth();
            kingHealth.Died += () => InteractPrompt.ShowMessage(
                "Zogratis has fallen. Now slay the Terror Bringer in the Autumn Ruins, beyond Brookmill.", 9f);
            boss.attackDamage *= 1.12f;

            if (!openingSeen && !OpeningActive)
                ShowOpening();
        }

        void OnDestroy()
        {
            DismissOpening();
        }

        void Update()
        {
            if (openingOwner != this) return;

            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (!choiceMade)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) Pick(Difficulty.Level.Easy);
                else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) Pick(Difficulty.Level.Normal);
                else if (keyboard.digit3Key.wasPressedThisFrame) Pick(Difficulty.Level.Hard);
            }
            else if (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)
            {
                advanceFrame = Time.frameCount;
                DismissOpening();
            }
        }

        // First screen: the story and the difficulty. Second screen: the picture guide.
        void ShowOpening()
        {
            openingSeen = true;
            openingOwner = this;
            choiceMade = false;
            oldTimeScale = Time.timeScale;
            Time.timeScale = 0f;

            openingCard = new GameObject("Mossgate Opening Story", typeof(RectTransform));
            openingCard.transform.SetParent(transform, false);
            var storyCanvas = openingCard.AddComponent<Canvas>();
            storyCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            storyCanvas.sortingOrder = 75;
            storyCanvas.pixelPerfect = true;
            var scaler = openingCard.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.65f;
            openingCard.AddComponent<GraphicRaycaster>();

            var veil = NewRect("Opening Backdrop", openingCard.transform);
            veil.anchorMin = Vector2.zero;
            veil.anchorMax = Vector2.one;
            veil.offsetMin = veil.offsetMax = Vector2.zero;
            var veilImage = veil.gameObject.AddComponent<Image>();
            veilImage.color = new Color32(15, 10, 8, 215);

            var panel = NewRect("Opening Panel", veil);
            storyPanel = panel.gameObject;
            panel.sizeDelta = new Vector2(860f, 520f);
            var background = panel.gameObject.AddComponent<Image>();
            background.color = new Color32(42, 28, 23, 255);
            var trim = panel.gameObject.AddComponent<Outline>();
            trim.effectColor = new Color32(192, 141, 81, 255);
            trim.effectDistance = new Vector2(3f, -3f);

            var title = NewLabel("Story Title", panel, 40f, new Vector2(45f, -34f), new Vector2(770f, 56f));
            title.text = "The Bells of Mossgate";
            title.fontStyle = FontStyles.Bold;
            title.alignment = TextAlignmentOptions.Center;
            title.color = new Color32(248, 202, 134, 255);
            var body = NewLabel("Opening Story", panel, 26f, new Vector2(60f, -112f), new Vector2(740f, 220f));
            body.text = Intro;
            body.alignment = TextAlignmentOptions.Top;
            var ask = NewLabel("Difficulty Prompt", panel, 28f, new Vector2(45f, -350f), new Vector2(770f, 40f));
            ask.text = "Choose your difficulty";
            ask.alignment = TextAlignmentOptions.Center;
            ask.fontStyle = FontStyles.Bold;
            ask.color = new Color32(248, 202, 134, 255);
            Choice(panel, "1  Easy", -250f, Difficulty.Level.Easy);
            Choice(panel, "2  Normal", 0f, Difficulty.Level.Normal);
            Choice(panel, "3  Hard", 250f, Difficulty.Level.Hard);
        }

        void Choice(RectTransform panel, string label, float x, Difficulty.Level level)
        {
            var box = NewRect(label, panel);
            box.sizeDelta = new Vector2(230f, 66f);
            box.anchoredPosition = new Vector2(x, -185f);
            var image = box.gameObject.AddComponent<Image>();
            image.color = new Color32(227, 207, 166, 255);
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => Pick(level));
            var text = NewLabel("Label", box, 28f, new Vector2(0f, -16f), new Vector2(230f, 40f));
            text.text = label;
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.color = new Color32(51, 31, 20, 255);
        }

        void Pick(Difficulty.Level level)
        {
            if (choiceMade || openingOwner != this) return;
            choiceMade = true;
            Difficulty.Choose(level);
            storyPanel.SetActive(false);

            var veil = (RectTransform)storyPanel.transform.parent;
            ControlsGuide.Build(veil).anchoredPosition = new Vector2(0f, 40f);
            var start = NewRect("Start Prompt", veil);
            start.sizeDelta = new Vector2(900f, 50f);
            start.anchoredPosition = new Vector2(0f, -385f);
            var text = start.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = GameUIFont.Tmp;
            text.text = level + " chosen.   Press Space to start.";
            text.fontSize = 32f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color32(248, 202, 134, 255);
        }

        void DismissOpening()
        {
            if (openingOwner != this) return;
            openingOwner = null;
            Time.timeScale = oldTimeScale;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (openingCard)
            {
                openingCard.SetActive(false);
                Destroy(openingCard);
            }
        }

        static TMP_Text NewLabel(string label, Transform parent, float size, Vector2 position, Vector2 dimensions)
        {
            var rect = NewRect(label, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = GameUIFont.Tmp;
            text.fontSize = size;
            text.color = new Color32(253, 237, 213, 255);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.raycastTarget = false;
            return text;
        }

        static RectTransform NewRect(string label, Transform parent)
        {
            var rect = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }
    }
}
