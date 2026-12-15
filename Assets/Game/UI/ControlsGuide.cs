using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CombatGods
{
    /// <summary>The picture guide to the controls, drawn as keys and a mouse. Used on the opening screen and in the pause menu.</summary>
    internal static class ControlsGuide
    {
        static readonly Color32 Panel = new Color32(42, 28, 23, 255);
        static readonly Color32 Trim = new Color32(192, 141, 81, 255);
        static readonly Color32 Heading = new Color32(248, 202, 134, 255);
        static readonly Color32 Body = new Color32(253, 237, 213, 255);
        static readonly Color32 KeyFace = new Color32(236, 222, 190, 255);
        static readonly Color32 KeyInk = new Color32(51, 31, 20, 255);
        static readonly Color32 Lit = new Color32(235, 140, 60, 255);

        /// <summary>A 1500 x 760 panel centred on the parent. Positions below are from its top-left corner.</summary>
        public static RectTransform Build(Transform parent)
        {
            var panel = Box("Controls Guide", parent, Panel);
            panel.sizeDelta = new Vector2(1500f, 760f);
            var trim = panel.gameObject.AddComponent<Outline>();
            trim.effectColor = Trim;
            trim.effectDistance = new Vector2(3f, -3f);

            Text(panel, "How to play", 46f, 0f, 24f, 1500f, Heading, TextAlignmentOptions.Center);

            // Move
            Text(panel, "MOVE", 30f, 70f, 110f, 400f, Heading, TextAlignmentOptions.Left);
            Key(panel, "W", 160f, 170f, 68f);
            Key(panel, "A", 86f, 244f, 68f);
            Key(panel, "S", 160f, 244f, 68f);
            Key(panel, "D", 234f, 244f, 68f);
            Text(panel, "Walk", 24f, 320f, 228f, 150f, Body, TextAlignmentOptions.Left);
            Row(panel, "Shift", 150f, "Run", 70f, 350f);
            Row(panel, "Space", 260f, "Jump", 70f, 430f);
            Row(panel, "F", 68f, "Dash out of danger", 70f, 510f);
            Mouse(panel, 70f, 596f, 0);
            Text(panel, "Move the mouse to look", 24f, 170f, 636f, 320f, Body, TextAlignmentOptions.Left);

            // Fight
            Text(panel, "FIGHT", 30f, 560f, 110f, 400f, Heading, TextAlignmentOptions.Left);
            Mouse(panel, 560f, 170f, 1);
            Text(panel, "Left click: attack\nClick again for a combo", 24f, 660f, 190f, 320f, Body, TextAlignmentOptions.Left);
            Mouse(panel, 560f, 320f, 2);
            Text(panel, "Hold right click: block\nEnemies in front cannot hurt you", 24f, 660f, 340f, 340f, Body, TextAlignmentOptions.Left);
            Row(panel, "Tab", 120f, "Lock on to an enemy", 560f, 480f);
            Key(panel, "Q", 560f, 560f, 68f);
            Key(panel, "E", 636f, 560f, 68f);
            Text(panel, "Switch target", 24f, 724f, 578f, 280f, Body, TextAlignmentOptions.Left);

            // World
            Text(panel, "WORLD", 30f, 1060f, 110f, 400f, Heading, TextAlignmentOptions.Left);
            Row(panel, "E", 68f, "Use, read, fish, take", 1060f, 170f);
            Row(panel, "Q", 68f, "Stop fishing", 1060f, 250f);
            Row(panel, "N", 68f, "Full map", 1060f, 330f);
            Row(panel, "T", 68f, "Inventory", 1060f, 410f);
            Row(panel, "Esc", 100f, "Pause and quit", 1060f, 490f);
            Row(panel, "M", 68f, "Mute music", 1060f, 570f);
            Text(panel, "Shift + T skips the time of day", 20f, 1060f, 650f, 400f, Body, TextAlignmentOptions.Left);
            return panel;
        }

        static void Row(RectTransform panel, string key, float width, string what, float x, float y)
        {
            Key(panel, key, x, y, width);
            Text(panel, what, 24f, x + width + 20f, y + 18f, 420f - width, Body, TextAlignmentOptions.Left);
        }

        static void Key(RectTransform panel, string name, float x, float y, float width)
        {
            Place(Box("Key " + name, panel, Trim), x, y + 6f, width, 68f);
            var face = Place(Box("Face", panel, KeyFace), x, y, width, 68f);
            Text(face, name, 30f, 0f, 16f, width, KeyInk, TextAlignmentOptions.Center);
        }

        // lit: 0 = the whole mouse (looking), 1 = left button, 2 = right button.
        static void Mouse(RectTransform panel, float x, float y, int lit)
        {
            Place(Box("Mouse Edge", panel, Trim), x - 4f, y - 4f, 84f, 118f);
            Place(Box("Mouse", panel, lit == 0 ? Lit : KeyFace), x, y, 76f, 110f);
            if (lit == 0) return;
            Place(Box("Button", panel, Lit), lit == 1 ? x : x + 40f, y, 36f, 46f);
            Place(Box("Split", panel, KeyInk), x + 36f, y, 4f, 46f);
            Place(Box("Seam", panel, KeyInk), x, y + 46f, 76f, 4f);
        }

        static RectTransform Box(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image.rectTransform;
        }

        static RectTransform Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static void Text(Transform parent, string value, float size, float x, float y, float width, Color color, TextAlignmentOptions alignment)
        {
            var text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            Place(text.rectTransform, x, y, width, size * 3f);
            text.font = GameUIFont.Tmp;
            text.text = value;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.color = color;
            text.alignment = alignment == TextAlignmentOptions.Center ? TextAlignmentOptions.Top : TextAlignmentOptions.TopLeft;
            text.raycastTarget = false;
        }
    }
}
