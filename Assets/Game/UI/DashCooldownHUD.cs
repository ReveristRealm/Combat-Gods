using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CombatGods
{
    /// <summary>
    /// Dash icon at the bottom of the screen with its F key. While the dash recharges, a clock sweep
    /// and hand move round the icon and the seconds left are counted down.
    /// </summary>
    public sealed class DashCooldownHUD : MonoBehaviour
    {
        const float IconSize = 130f, PopSeconds = .25f;

        static readonly Color Wood = new Color(0.28f, 0.17f, 0.10f, 0.98f);
        static readonly Color Bronze = new Color(0.76f, 0.56f, 0.25f, 0.95f);
        static readonly Color Parchment = new Color(0.93f, 0.87f, 0.74f, 0.98f);

        ExplorerPlayer player;
        GameObject panel;
        RectTransform hand;
        Image shade;
        TMP_Text seconds;
        bool cooling;
        float readyAt = -1f;

        public static void Create(ExplorerPlayer player)
        {
            var sprite = Resources.Load<Sprite>("DashIcon");
            if (!sprite) return;
            // A child of the player, so it goes away with them.
            var go = new GameObject("Dash HUD", typeof(RectTransform));
            go.transform.SetParent(player.transform, false);
            var hud = go.AddComponent<DashCooldownHUD>();
            hud.player = player;
            hud.Build(sprite);
        }

        void Build(Sprite sprite)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;

            var frame = NewRect("Dash Button", transform, new Vector2(IconSize, IconSize));
            frame.anchorMin = frame.anchorMax = new Vector2(.5f, 0f);
            frame.anchoredPosition = new Vector2(0f, 26f + IconSize * .5f);
            panel = frame.gameObject;

            NewImage("Icon", frame, new Vector2(IconSize, IconSize), Color.white).sprite = sprite;

            // The icon's own round shape, tinted dark, wipes away clockwise like a clock.
            shade = NewImage("Clock Sweep", frame, new Vector2(IconSize, IconSize), new Color(0f, 0f, 0f, .7f));
            shade.sprite = sprite;
            shade.type = Image.Type.Filled;
            shade.fillMethod = Image.FillMethod.Radial360;
            shade.fillOrigin = (int)Image.Origin360.Top;
            shade.fillClockwise = false;

            var handImage = NewImage("Clock Hand", frame, new Vector2(4f, IconSize * .46f), Parchment);
            hand = handImage.rectTransform;
            hand.pivot = new Vector2(.5f, 0f);
            hand.anchoredPosition = Vector2.zero;

            seconds = NewText("Seconds Left", frame, new Vector2(IconSize, 60f), 46f);
            seconds.outlineWidth = .25f;
            seconds.outlineColor = Color.black;

            var key = NewImage("Key Badge", frame, new Vector2(36f, 36f), Wood);
            key.rectTransform.anchoredPosition = new Vector2(IconSize * .36f, -IconSize * .36f);
            var trim = key.gameObject.AddComponent<Outline>();
            trim.effectColor = Bronze;
            trim.effectDistance = new Vector2(2f, -2f);
            NewText("Key", key.rectTransform, new Vector2(36f, 36f), 24f).text = "F";

            Refresh();
        }

        void LateUpdate() => Refresh();

        void Refresh()
        {
            bool show = player && Time.timeScale > 0f && !PauseMenuManager.IsPaused;
            if (panel.activeSelf != show) panel.SetActive(show);
            if (!show) return;

            float left = player.DashCooldownRemaining;
            bool nowCooling = left > 0f;
            if (cooling && !nowCooling) readyAt = Time.time;
            cooling = nowCooling;

            shade.enabled = seconds.enabled = cooling;
            hand.gameObject.SetActive(cooling);
            if (cooling)
            {
                float done = 1f - Mathf.Clamp01(left / player.dashCooldownSeconds);
                shade.fillAmount = 1f - done;
                hand.localRotation = Quaternion.Euler(0f, 0f, -360f * done);
                seconds.text = Mathf.CeilToInt(left).ToString();
            }

            // A small pop when the dash comes back.
            float pop = readyAt < 0f ? 1f : Mathf.Clamp01((Time.time - readyAt) / PopSeconds);
            panel.transform.localScale = Vector3.one * (1f + .15f * Mathf.Sin(pop * Mathf.PI));
        }

        static RectTransform NewRect(string name, Transform parent, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            return rect;
        }

        static Image NewImage(string name, Transform parent, Vector2 size, Color color)
        {
            var image = NewRect(name, parent, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static TMP_Text NewText(string name, Transform parent, Vector2 size, float fontSize)
        {
            var text = NewRect(name, parent, size).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = GameUIFont.Tmp;
            text.fontSize = fontSize;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Parchment;
            text.raycastTarget = false;
            return text;
        }
    }
}
