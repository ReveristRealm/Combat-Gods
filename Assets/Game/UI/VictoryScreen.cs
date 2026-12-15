using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CombatGods
{
    /// <summary>The ending: shown a few seconds after the final boss dies.</summary>
    public sealed class VictoryScreen : MonoBehaviour
    {
        const string FirstScene = "MossgateShrine";
        const float Delay = 4f; // let the boss's death play out

        static VictoryScreen current;
        ExplorerPlayer player;
        bool open;

        /// <summary>True while the ending is on screen, so the pause menu stays out of the way.</summary>
        public static bool IsOpen => current && current.open;

        const string DefaultTitle = "Victory";
        const string DefaultBody = "The Usurper Dragon has fallen.\nPeace returns to Mossgate.";
        string title = DefaultTitle, body = DefaultBody;

        public static void Show() => Show(DefaultTitle, DefaultBody);

        /// <summary>Shows the card with its own heading and line, e.g. a chapter end or the real ending.</summary>
        public static void Show(string title, string body)
        {
            if (current) return;
            current = new GameObject("Victory Screen", typeof(RectTransform)).AddComponent<VictoryScreen>();
            current.title = title;
            current.body = body;
        }

        /// <summary>
        /// The dragon's death. With Frostveil Pass in the game, the story goes on through the Stone Door,
        /// so this is a chapter card; without it, it is the ending as before.
        /// </summary>
        public static void ShowDragonFallen()
        {
            if (Application.CanStreamedLevelBeLoaded("FrostveilPass"))
                Show("The Dragon Falls", "The Usurper Dragon is slain and the Stone Door stands open.\nClimb Frostveil Pass and ring the Winter Bell.");
            else
                Show();
        }

        /// <summary>The real ending: the Winter Bell rings at the top of Frostveil Pass.</summary>
        public static void ShowWinterBell()
        {
            Show("Victory", "The Winter Bell rings and the seasons turn again.\nPeace returns to Mossgate.");
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(Delay);
            open = true;
            Time.timeScale = 0f;
            player = FindAnyObjectByType<ExplorerPlayer>();
            if (player) player.enabled = false;
            Build();
        }

        void LateUpdate()
        {
            if (!open) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void KeepExploring()
        {
            Close();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void PlayAgain()
        {
            Close();
            PlayerCombat.ResetExperience();
            PlayerWeapons.Reset();
            SceneManager.LoadScene(FirstScene, LoadSceneMode.Single);
        }

        void Close()
        {
            open = false;
            Time.timeScale = 1f;
            if (player) player.enabled = true;
            current = null;
            Destroy(gameObject);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            var veil = Box("Veil", transform, Vector2.zero, Vector2.zero, new Color32(15, 10, 8, 225));
            veil.anchorMin = Vector2.zero;
            veil.anchorMax = Vector2.one;

            int xp = PlayerCombat.SessionExperience;
            Label(veil, title, 96f, 210f, new Color32(248, 202, 134, 255));
            Label(veil, body, 34f, 75f, new Color32(253, 237, 213, 255));
            Label(veil, $"Level {PlayerCombat.SessionLevel}   •   {xp} XP earned", 26f, -20f, new Color32(192, 141, 81, 255));

            Choice(veil, "Play Again", -110f, PlayAgain);
            Choice(veil, "Keep Exploring", -184f, KeepExploring);
            Choice(veil, "Quit Game", -258f, Quit);
        }

        static RectTransform Box(string name, Transform parent, Vector2 size, Vector2 position, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            image.color = color;
            return image.rectTransform;
        }

        static TMP_Text Label(Transform parent, string value, float size, float y, Color color)
        {
            var text = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            text.rectTransform.sizeDelta = new Vector2(1200f, size * 2.8f);
            text.rectTransform.anchoredPosition = new Vector2(0f, y);
            text.font = GameUIFont.Tmp;
            text.text = value;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        static void Choice(Transform parent, string value, float y, UnityEngine.Events.UnityAction action)
        {
            var box = Box(value, parent, new Vector2(360f, 60f), new Vector2(0f, y), new Color32(227, 207, 166, 255));
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box.GetComponent<Image>();
            button.onClick.AddListener(action);
            Label(box, value, 28f, 0f, new Color32(51, 31, 20, 255));
        }
    }
}
