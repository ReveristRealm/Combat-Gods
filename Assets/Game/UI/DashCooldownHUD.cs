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

        // One round icon with its key, clock sweep and countdown. The dash (F) and the spin (Q) each have one.
        sealed class Button
        {
            public GameObject panel;
            public RectTransform hand;
            public Image shade;
            public TMP_Text seconds;
            public bool cooling;
            public float readyAt = -1f;
        }

        ExplorerPlayer player;
        PlayerCombat combat;
        Button dash, spin, charge;

        public static void Create(ExplorerPlayer player)
        {
            var sprite = Resources.Load<Sprite>("DashIcon");
            if (!sprite) return;
            // A child of the player, so it goes away with them.
            var go = new GameObject("Dash HUD", typeof(RectTransform));
            go.transform.SetParent(player.transform, false);
            var hud = go.AddComponent<DashCooldownHUD>();
            hud.player = player;
            hud.combat = player.GetComponent<PlayerCombat>();
            hud.Build(sprite, Resources.Load<Sprite>("SpinIcon"), Resources.Load<Sprite>("ChargeIcon"));
        }

        void Build(Sprite dashSprite, Sprite spinSprite, Sprite chargeSprite)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;

            dash = BuildButton("Dash Button", dashSprite, "F", 0f);
            if (spinSprite && combat) spin = BuildButton("Spin Button", spinSprite, "Q", IconSize + 24f);
            if (chargeSprite && combat) charge = BuildButton("Charge Button", chargeSprite, "E", -(IconSize + 24f));
            Refresh();
        }

        Button BuildButton(string label, Sprite sprite, string keyName, float x)
        {
            var button = new Button();
            var frame = NewRect(label, transform, new Vector2(IconSize, IconSize));
            frame.anchorMin = frame.anchorMax = new Vector2(.5f, 0f);
            frame.anchoredPosition = new Vector2(x, 26f + IconSize * .5f);
            button.panel = frame.gameObject;

            NewImage("Icon", frame, new Vector2(IconSize, IconSize), Color.white).sprite = sprite;

            // The icon's own round shape, tinted dark, wipes away clockwise like a clock.
            var shade = button.shade = NewImage("Clock Sweep", frame, new Vector2(IconSize, IconSize), new Color(0f, 0f, 0f, .7f));
            shade.sprite = sprite;
            shade.type = Image.Type.Filled;
            shade.fillMethod = Image.FillMethod.Radial360;
            shade.fillOrigin = (int)Image.Origin360.Top;
            shade.fillClockwise = false;

            var handImage = NewImage("Clock Hand", frame, new Vector2(4f, IconSize * .46f), Parchment);
            var hand = button.hand = handImage.rectTransform;
            hand.pivot = new Vector2(.5f, 0f);
            hand.anchoredPosition = Vector2.zero;

            var seconds = button.seconds = NewText("Seconds Left", frame, new Vector2(IconSize, 60f), 46f);
            seconds.outlineWidth = .25f;
            seconds.outlineColor = Color.black;

            var key = NewImage("Key Badge", frame, new Vector2(36f, 36f), Wood);
            key.rectTransform.anchoredPosition = new Vector2(IconSize * .36f, -IconSize * .36f);
            var trim = key.gameObject.AddComponent<Outline>();
            trim.effectColor = Bronze;
            trim.effectDistance = new Vector2(2f, -2f);
            NewText("Key", key.rectTransform, new Vector2(36f, 36f), 24f).text = keyName;
            return button;
        }

        void LateUpdate() => Refresh();

        void Refresh()
        {
            if (dash == null) return;
            bool show = player && Time.timeScale > 0f && !PauseMenuManager.IsPaused;
            Update(dash, show, player ? player.DashCooldownRemaining : 0f, player ? player.dashCooldownSeconds : 1f);
            if (spin != null)
                Update(spin, show, combat.IsSpinning ? 0f : combat.SpinCooldownRemaining, combat.spinCooldown);
            if (charge != null)
                Update(charge, show, combat.ChargeCooldownRemaining, combat.chargeCooldown);
        }

        static void Update(Button button, bool show, float left, float total)
        {
            if (button.panel.activeSelf != show) button.panel.SetActive(show);
            if (!show) return;

            bool nowCooling = left > 0f;
            if (button.cooling && !nowCooling) button.readyAt = Time.time;
            button.cooling = nowCooling;

            button.shade.enabled = button.seconds.enabled = nowCooling;
            button.hand.gameObject.SetActive(nowCooling);
            if (nowCooling)
            {
                float done = 1f - Mathf.Clamp01(left / Mathf.Max(.01f, total));
                button.shade.fillAmount = 1f - done;
                button.hand.localRotation = Quaternion.Euler(0f, 0f, -360f * done);
                button.seconds.text = Mathf.CeilToInt(left).ToString();
            }

            // A small pop when the ability comes back.
            float pop = button.readyAt < 0f ? 1f : Mathf.Clamp01((Time.time - button.readyAt) / PopSeconds);
            button.panel.transform.localScale = Vector3.one * (1f + .15f * Mathf.Sin(pop * Mathf.PI));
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
