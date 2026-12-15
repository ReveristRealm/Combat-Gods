using UnityEngine;
using UnityEngine.UI;

namespace CombatGods
{
    /// <summary>
    /// Placeholder text panel for the walk-around mini games (Herb Run, Bell Echo, Stag Trial,
    /// Follow the Fox): the start prompt in range, the live status while running and the result after.
    /// Fishing has its own panel. Person 4 can replace this; it only reads MiniGameZone's text.
    /// </summary>
    public sealed class MiniGameHUD : MonoBehaviour
    {
        static MiniGameHUD instance;

        GameObject panel;
        Text label;
        MiniGameZone[] zones = new MiniGameZone[0];
        MiniGameZone lastActive;
        float nextSearch, resultUntil;

        public static void Ensure()
        {
            if (instance) return;
            var host = new GameObject("Mini Game HUD");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<MiniGameHUD>();
        }

        void Awake() => Build();

        void Update()
        {
            if (Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                zones = FindObjectsByType<MiniGameZone>();
            }

            string text = null;
            MiniGameZone active = MiniGameZone.Active;
            if (active && !(active is FishingSpot))
            {
                text = active.StatusText + "      (Q to stop)";
                lastActive = active;
            }
            else if (lastActive && !lastActive.Running)
            {
                if (resultUntil <= 0f) resultUntil = Time.unscaledTime + 3f;
                if (Time.unscaledTime < resultUntil && !string.IsNullOrEmpty(lastActive.ResultText))
                    text = lastActive.ResultText;
                else { lastActive = null; resultUntil = 0f; }
            }

            if (text == null && !active)
                foreach (MiniGameZone z in zones)
                    if (z && !(z is FishingSpot) && z.isActiveAndEnabled && z.PlayerInRange()) { text = string.IsNullOrEmpty(z.Description) ? z.IdlePrompt : z.IdlePrompt + "\n<size=22>" + z.Description + "</size>"; break; }

            bool show = !string.IsNullOrEmpty(text) && Time.timeScale > 0f;
            if (panel.activeSelf != show) panel.SetActive(show);
            if (show) label.text = text;
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            panel = NewImage("Mini Game Panel", transform, new Color(0.27f, 0.17f, 0.09f, 0.95f));
            var frame = (RectTransform)panel.transform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0f);
            frame.anchoredPosition = new Vector2(0f, 170f);
            frame.sizeDelta = new Vector2(1100f, 104f);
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
            panel.SetActive(false);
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
