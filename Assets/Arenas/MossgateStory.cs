using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace CombatGods
{
    // Story presentation on top of the existing sealed court fight. It never spawns or opens gates.
    public sealed class MossgateStory : MonoBehaviour
    {
        const string Intro = "Zogratis, the King of the North, has seized Mossgate Shrine with help from the Usurper Dragon. His soldiers mean to force the villagers into chains." +
            "\n\nDefeat Zogratis, then slay the dragon in the Autumn Ruins, beyond Brookmill, to restore peace.";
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
        GameObject openingCard;
        float oldTimeScale;

        internal void Initialize(ArenaWaves arena, ShrineArenaSeal seal, EnemyBrain boss)
        {
            var kingHealth = boss.GetComponent<Health>();
            if (!kingHealth) return;
            boss.gameObject.name = "King Zogratis";
            kingHealth.maxHealth = Mathf.Ceil(kingHealth.maxHealth * 1.25f);
            kingHealth.ResetHealth();
            kingHealth.Died += () => InteractPrompt.ShowMessage(
                "Zogratis has fallen. Now slay the Usurper Dragon in the Autumn Ruins, beyond Brookmill.", 9f);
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
            if (openingOwner == this)
            {
                var keyboard = Keyboard.current;
                if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                {
                    advanceFrame = Time.frameCount;
                    DismissOpening();
                }
                else
                    Time.timeScale = 0f;
                return;
            }

        }

        void ShowOpening()
        {
            openingSeen = true;
            openingOwner = this;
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

            var veil = NewRect("Opening Backdrop", openingCard.transform);
            veil.anchorMin = Vector2.zero;
            veil.anchorMax = Vector2.one;
            veil.offsetMin = veil.offsetMax = Vector2.zero;
            var veilImage = veil.gameObject.AddComponent<Image>();
            veilImage.color = new Color32(15, 10, 8, 205);
            veilImage.raycastTarget = false;

            var panel = NewRect("Opening Panel", veil);
            panel.sizeDelta = new Vector2(780f, 430f);
            var background = panel.gameObject.AddComponent<Image>();
            background.color = new Color32(42, 28, 23, 255);
            background.raycastTarget = false;
            var trim = panel.gameObject.AddComponent<Outline>();
            trim.effectColor = new Color32(192, 141, 81, 255);
            trim.effectDistance = new Vector2(3f, -3f);

            var title = NewLabel("Story Title", panel, 36f, new Vector2(45f, -34f), new Vector2(690f, 52f));
            title.text = "The Chains of Mossgate";
            title.fontStyle = FontStyles.Bold;
            title.alignment = TextAlignmentOptions.Center;
            title.color = new Color32(248, 202, 134, 255);
            var body = NewLabel("Opening Story", panel, 25f, new Vector2(60f, -112f), new Vector2(660f, 170f));
            body.text = Intro;
            body.alignment = TextAlignmentOptions.Top;
            var keys = NewLabel("Controls Hint", panel, 20f, new Vector2(45f, -302f), new Vector2(690f, 56f));
            keys.text = "F dash   •   Tab lock on   •   T inventory\nPress Esc at any time to see all controls.";
            keys.alignment = TextAlignmentOptions.Top;

            var advance = NewLabel("Continue Prompt", panel, 22f, new Vector2(45f, -374f), new Vector2(690f, 32f));
            advance.text = "Continue  [Space]";
            advance.alignment = TextAlignmentOptions.Center;
            advance.fontStyle = FontStyles.Bold;
            advance.color = new Color32(248, 202, 134, 255);
        }

        void DismissOpening()
        {
            if (openingOwner != this) return;
            openingOwner = null;
            Time.timeScale = oldTimeScale;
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
