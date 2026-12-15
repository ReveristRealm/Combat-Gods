using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CombatGods
{
    /// <summary>The "You died" message shown while <see cref="PlayerRespawn"/> waits to bring the player back.</summary>
    internal static class DeathScreen
    {
        public static GameObject Show(Transform owner, bool atCheckpoint)
        {
            var root = new GameObject("Death Screen", typeof(RectTransform));
            root.transform.SetParent(owner, false);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40; // under the pause menu
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var veil = new GameObject("Veil", typeof(RectTransform)).AddComponent<Image>();
            veil.transform.SetParent(root.transform, false);
            veil.rectTransform.anchorMin = Vector2.zero;
            veil.rectTransform.anchorMax = Vector2.one;
            veil.rectTransform.offsetMin = veil.rectTransform.offsetMax = Vector2.zero;
            veil.color = new Color32(20, 6, 4, 170);
            veil.raycastTarget = false;

            AddLine(veil.transform, "You died", 84f, 30f, new Color32(226, 92, 70, 255));
            AddLine(veil.transform, atCheckpoint ? "Returning to your last checkpoint..." : "Returning to the start...",
                30f, -60f, new Color32(253, 237, 213, 255));
            return root;
        }

        static void AddLine(Transform parent, string value, float size, float y, Color color)
        {
            var text = new GameObject(value, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            text.rectTransform.sizeDelta = new Vector2(1200f, size * 1.4f);
            text.rectTransform.anchoredPosition = new Vector2(0f, y);
            text.font = GameUIFont.Tmp;
            text.text = value;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.raycastTarget = false;
        }
    }
}
