using UnityEngine;
using UnityEngine.UI;

namespace CombatGods
{
    /// <summary>
    /// Placeholder fishing UI in the same oak-and-parchment style as the bell hint:
    /// a prompt line, plus tension and reel bars while a fish is on the line.
    /// Person 4 can replace it; turn it off with FishingSpot's showPlaceholderUI.
    /// </summary>
    public sealed class FishingHUD : MonoBehaviour
    {
        static FishingHUD instance;

        GameObject panel, bars;
        Text label;
        RectTransform tensionFill, progressFill;
        Image tensionImage;
        FishingSpot[] spots = new FishingSpot[0];
        float nextSearch, messageUntil;
        string lastMessage = "";

        public static void Ensure()
        {
            if (instance) return;
            var host = new GameObject("Fishing HUD");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<FishingHUD>();
        }

        void Awake() => Build();

        void Update()
        {
            if (Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                spots = FindObjectsByType<FishingSpot>();
            }

            string text = null;
            bool showBars = false;
            FishingSpot active = MiniGameZone.Active as FishingSpot;

            if (active)
            {
                text = active.Message;
                showBars = active.CurrentPhase == FishingSpot.Phase.Reeling;
                if (showBars)
                {
                    SetFill(tensionFill, active.Tension);
                    SetFill(progressFill, active.Progress);
                    tensionImage.color = Color.Lerp(new Color(0.35f, 0.55f, 0.25f), new Color(0.75f, 0.15f, 0.1f), active.Tension);
                }
                if (active.CurrentPhase == FishingSpot.Phase.Waiting && string.IsNullOrEmpty(text))
                    text = "Wait for a bite...";
                if (active.CurrentPhase != FishingSpot.Phase.Showing && !string.IsNullOrEmpty(text))
                    text += "      (Q to stop)";
                lastMessage = active.Message;
                messageUntil = Time.unscaledTime + 2.5f;
            }
            else
            {
                // Keep the last result ("Snap! The line broke.") up for a moment after the run ends.
                if (Time.unscaledTime < messageUntil && !string.IsNullOrEmpty(lastMessage))
                    text = lastMessage;
                else
                    foreach (FishingSpot s in spots)
                        if (s && s.isActiveAndEnabled && s.PlayerInRange()) { text = s.IdlePrompt; break; }
            }

            bool show = !string.IsNullOrEmpty(text) && Time.timeScale > 0f;
            if (panel.activeSelf != show) panel.SetActive(show);
            if (show) label.text = text;
            if (bars.activeSelf != (show && showBars)) bars.SetActive(show && showBars);
        }

        static void SetFill(RectTransform fill, float value) => fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            panel = NewImage("Fishing Panel", transform, new Color(0.27f, 0.17f, 0.09f, 0.95f));
            var frame = (RectTransform)panel.transform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0f);
            frame.anchoredPosition = new Vector2(0f, 170f);
            frame.sizeDelta = new Vector2(980f, 84f);
            var inset = (RectTransform)NewImage("Parchment", frame, new Color(0.93f, 0.85f, 0.66f, 0.97f)).transform;
            Stretch(inset, 6f);

            label = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            label.transform.SetParent(inset, false);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 30;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.24f, 0.14f, 0.06f);
            label.raycastTarget = false;
            Stretch((RectTransform)label.transform, 0f);

            bars = new GameObject("Bars", typeof(RectTransform));
            var barsRect = (RectTransform)bars.transform;
            barsRect.SetParent(frame, false);
            barsRect.anchorMin = new Vector2(0f, 1f);
            barsRect.anchorMax = new Vector2(1f, 1f);
            barsRect.pivot = new Vector2(0.5f, 0f);
            barsRect.anchoredPosition = new Vector2(0f, 10f);
            barsRect.sizeDelta = new Vector2(0f, 64f);
            tensionFill = Bar("Line Tension", barsRect, 34f, out tensionImage);
            progressFill = Bar("Reel", barsRect, 0f, out Image reelImage);
            reelImage.color = new Color(0.25f, 0.5f, 0.75f);

            bars.SetActive(false);
            panel.SetActive(false);
        }

        static RectTransform Bar(string title, RectTransform parent, float y, out Image fillImage)
        {
            var back = (RectTransform)NewImage(title, parent, new Color(0.27f, 0.17f, 0.09f, 0.95f)).transform;
            back.anchorMin = new Vector2(0f, 0f);
            back.anchorMax = new Vector2(1f, 0f);
            back.pivot = new Vector2(0.5f, 0f);
            back.anchoredPosition = new Vector2(0f, y);
            back.sizeDelta = new Vector2(0f, 26f);

            var fillGo = NewImage("Fill", back, Color.white);
            fillImage = fillGo.GetComponent<Image>();
            var fill = (RectTransform)fillGo.transform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = new Vector2(4f, 4f);
            fill.offsetMax = new Vector2(-4f, -4f);

            var text = new GameObject("Label", typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(back, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 18;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.95f, 0.9f, 0.78f);
            text.text = title;
            text.raycastTarget = false;
            Stretch((RectTransform)text.transform, 0f);
            return fill;
        }

        static GameObject NewImage(string objectName, Transform parent, Color color)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return go;
        }

        static void Stretch(RectTransform rect, float margin)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(margin, margin);
            rect.offsetMax = new Vector2(-margin, -margin);
        }
    }
}
