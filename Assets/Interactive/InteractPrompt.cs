using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CombatGods
{
    /// <summary>
    /// The one "Press E to ..." prompt for every <see cref="Interactable"/>. It shows for the nearest
    /// one in reach, and E uses it. It can also show a short message panel (guide stone tips,
    /// "Supply box: +25 health"). Creates itself when the game starts, so scenes need no changes.
    /// Built in the same oak-and-parchment style as BellHint. Person 4 can restyle it.
    /// </summary>
    public sealed class InteractPrompt : MonoBehaviour
    {
        private const float PlayerSearchInterval = 1f;
        private const float MaxHeightGap = 2.5f;

        private static InteractPrompt instance;

        private InputAction use;
        private ExplorerPlayer player;
        private float nextPlayerSearch;
        private Interactable current;

        private GameObject promptPanel;
        private Text promptText;
        private GameObject messagePanel;
        private Text messageText;
        private float messageUntil;
        private Vector3 messageAnchor;
        private bool messageHasAnchor;

        /// <summary>The interactable whose prompt is on screen, or null.</summary>
        public static Interactable Current => instance ? instance.current : null;

        /// <summary>True while a message panel is showing (E closes it).</summary>
        public static bool MessageOpen => instance && instance.messagePanel && instance.messagePanel.activeSelf;

        // Runs on every entry into Play Mode, also when the project skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance)
                return;
            var host = new GameObject("Interact Prompt");
            DontDestroyOnLoad(host);
            host.AddComponent<InteractPrompt>();
        }

        /// <summary>
        /// Shows a message panel for a few seconds. With an anchor, it also closes once the player
        /// walks more than a few metres away from it. E closes it early.
        /// </summary>
        public static void ShowMessage(string text, float seconds, Vector3? anchor = null)
        {
            if (!instance)
                Create();
            instance.messageText.text = text;
            instance.messageUntil = Time.unscaledTime + Mathf.Max(0.5f, seconds);
            instance.messageHasAnchor = anchor.HasValue;
            instance.messageAnchor = anchor ?? Vector3.zero;
            instance.messagePanel.SetActive(true);
        }

        public static void HideMessage()
        {
            if (instance && instance.messagePanel)
                instance.messagePanel.SetActive(false);
        }

        private void Awake()
        {
            instance = this;
            use = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            BuildPanels();
        }

        private void OnEnable() => use.Enable();
        private void OnDisable() => use.Disable();

        private void OnDestroy()
        {
            use?.Dispose();
            if (instance == this)
                instance = null;
        }

        private void Update()
        {
            if (!player && Time.unscaledTime >= nextPlayerSearch)
            {
                nextPlayerSearch = Time.unscaledTime + PlayerSearchInterval;
                player = FindAnyObjectByType<ExplorerPlayer>();
            }

            // timeScale is 0 while the pause menu is open. The player script is switched off while
            // a mini game (fishing) drives the camera, and then E belongs to that game.
            // While locked on to an enemy, R and Z switch targets and E is the shield charge, so E does not interact then.
            bool canAct = player && player.isActiveAndEnabled && Time.timeScale > 0f && !IsLockedOn(player);
            bool messageOpen = messagePanel.activeSelf;

            if (messageOpen && (!canAct || MessageExpired()))
            {
                messagePanel.SetActive(false);
                messageOpen = false;
            }

            current = canAct ? FindNearest() : null;
            bool pressed = canAct && !FishingHUD.CapturesUse && use.WasPressedThisFrame();

            if (messageOpen)
            {
                if (pressed)
                    messagePanel.SetActive(false);
                SetPrompt(null);
                return;
            }

            SetPrompt(current);
            if (pressed && current)
                current.Interact(player);
        }

        private static System.Reflection.PropertyInfo lockedTargetProperty;
        private static bool lockedTargetLooked;

        // ExplorerPlayer.LockedTarget only exists once the team's lock-on (team main) is merged,
        // so it is read by name here and this file compiles with or without it.
        private static bool IsLockedOn(ExplorerPlayer p)
        {
            if (!lockedTargetLooked)
            {
                lockedTargetLooked = true;
                lockedTargetProperty = typeof(ExplorerPlayer).GetProperty("LockedTarget");
            }
            if (lockedTargetProperty == null)
                return false;
            return lockedTargetProperty.GetValue(p) is Object target && target;
        }

        private bool MessageExpired()
        {
            if (Time.unscaledTime >= messageUntil)
                return true;
            if (!messageHasAnchor)
                return false;
            Vector3 d = player.transform.position - messageAnchor;
            d.y = 0f;
            return d.sqrMagnitude > 5f * 5f;
        }

        private Interactable FindNearest()
        {
            Vector3 p = player.transform.position;
            Interactable best = null;
            float bestSqr = float.MaxValue;
            foreach (Interactable it in Interactable.All)
            {
                if (!it || !it.CanInteract)
                    continue;
                Vector3 d = it.FocusPoint - p;
                if (Mathf.Abs(d.y) > MaxHeightGap)
                    continue;
                d.y = 0f;
                float sqr = d.sqrMagnitude;
                if (sqr <= it.Range * it.Range && sqr < bestSqr)
                {
                    best = it;
                    bestSqr = sqr;
                }
            }
            return best;
        }

        private void SetPrompt(Interactable target)
        {
            bool show = target;
            if (show)
            {
                string text = "Press  E  to " + target.Prompt;
                if (promptText.text != text)
                    promptText.text = text;
            }
            if (promptPanel.activeSelf != show)
                promptPanel.SetActive(show);
        }

        private void BuildPanels()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Same place and look as BellHint, so every "Press E" reads the same.
            promptPanel = NewPanel("Prompt Panel", new Vector2(0f, 170f), new Vector2(560f, 84f), out promptText);
            promptText.fontSize = 32;

            messagePanel = NewPanel("Message Panel", new Vector2(0f, 270f), new Vector2(760f, 190f), out messageText);
            messageText.fontSize = 28;
            messageText.fontStyle = FontStyle.Normal;
            messageText.horizontalOverflow = HorizontalWrapMode.Wrap;
            messageText.verticalOverflow = VerticalWrapMode.Overflow;
            ((RectTransform)messageText.transform).offsetMin = new Vector2(24f, 16f);
            ((RectTransform)messageText.transform).offsetMax = new Vector2(-24f, -16f);
        }

        private GameObject NewPanel(string objectName, Vector2 position, Vector2 size, out Text label)
        {
            GameObject panel = NewImage(objectName, transform, new Color(0.27f, 0.17f, 0.09f, 0.95f));
            var frame = (RectTransform)panel.transform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0f);
            frame.anchoredPosition = position;
            frame.sizeDelta = size;

            var inset = (RectTransform)NewImage("Parchment", frame, new Color(0.93f, 0.85f, 0.66f, 0.97f)).transform;
            Stretch(inset, 6f);

            label = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            label.transform.SetParent(inset, false);
            label.font = GameUIFont.Legacy;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.24f, 0.14f, 0.06f);
            label.raycastTarget = false;
            Stretch((RectTransform)label.transform, 0f);

            panel.SetActive(false);
            return panel;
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
