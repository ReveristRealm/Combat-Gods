using UnityEngine;
using UnityEngine.UI;

namespace CombatGods
{
    /// <summary>
    /// Teaches how to ring a bell: while the player stands near any ShrineBell, a short hint
    /// appears at the bottom of the screen. Once the player has rung a bell
    /// <see cref="RingsToLearn"/> times, it stays away for the rest of the play session.
    /// Creates itself when the game starts, so no scene or ShrineBell changes are needed.
    /// </summary>
    public sealed class BellHint : MonoBehaviour
    {
        private const int RingsToLearn = 2;
        private const string Message = "Press  E  to ring the bell";
        private const float SearchInterval = 1f;

        private ShrineBell[] bells = new ShrineBell[0];
        private bool[] wasSwinging = new bool[0];
        private GameObject panel;
        private float nextSearch;
        private int rings;

        /// <summary>True while the hint is on screen.</summary>
        public bool IsShowing => panel && panel.activeSelf;

        // Runs on every entry into Play Mode, also when the project skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var host = new GameObject("Bell Hint");
            DontDestroyOnLoad(host);
            host.AddComponent<BellHint>();
        }

        private void Awake() => BuildPanel();

        private void Update()
        {
            // Bells arrive with scenes that load later, so look again now and then.
            if (Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + SearchInterval;
                FindBells();
            }

            bool nearQuietBell = false;
            for (int i = 0; i < bells.Length; i++)
            {
                ShrineBell bell = bells[i];
                if (!bell)
                    continue;

                bool swinging = bell.IsSwinging;
                if (swinging && !wasSwinging[i])
                    rings++;
                wasSwinging[i] = swinging;

                if (!swinging && bell.isActiveAndEnabled && bell.PlayerInRange())
                    nearQuietBell = true;
            }

            if (rings >= RingsToLearn)
            {
                // Lesson learned: remove the hint and stop checking.
                Destroy(gameObject);
                return;
            }

            // timeScale is 0 while the pause menu is open, when E does not ring.
            bool show = nearQuietBell && Time.timeScale > 0f;
            if (panel.activeSelf != show)
                panel.SetActive(show);
        }

        private void FindBells()
        {
            ShrineBell[] found = FindObjectsByType<ShrineBell>(FindObjectsSortMode.None);
            var swinging = new bool[found.Length];
            for (int i = 0; i < found.Length; i++)
            {
                // Keep what was already known, so one ring is not counted twice.
                int known = System.Array.IndexOf(bells, found[i]);
                swinging[i] = known >= 0 ? wasSwinging[known] : found[i].IsSwinging;
            }

            bells = found;
            wasSwinging = swinging;
        }

        private void BuildPanel()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Oak panel with a parchment inset, to match the other on-screen panels.
            panel = NewImage("Hint Panel", transform, new Color(0.27f, 0.17f, 0.09f, 0.95f));
            var frame = (RectTransform)panel.transform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0f);
            frame.anchoredPosition = new Vector2(0f, 170f);
            frame.sizeDelta = new Vector2(500f, 84f);

            var inset = (RectTransform)NewImage("Parchment", frame, new Color(0.93f, 0.85f, 0.66f, 0.97f)).transform;
            Stretch(inset, 6f);

            var label = new GameObject("Hint Text", typeof(RectTransform)).AddComponent<Text>();
            label.transform.SetParent(inset, false);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = Message;
            label.fontSize = 32;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.24f, 0.14f, 0.06f);
            label.raycastTarget = false;
            Stretch((RectTransform)label.transform, 0f);

            panel.SetActive(false);
        }

        private static GameObject NewImage(string objectName, Transform parent, Color color)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return go;
        }

        private static void Stretch(RectTransform rect, float margin)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(margin, margin);
            rect.offsetMax = new Vector2(-margin, -margin);
        }
    }
}
