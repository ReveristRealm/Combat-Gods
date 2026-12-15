using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// "The Bells of Mossgate": story cards shown at the moments they happen. Each shows once per
    /// play session, stops the game while it is up and closes with Space. It only watches the game;
    /// it never opens gates, spawns or changes enemies.
    /// A sprite at Resources/Story/&lt;card id&gt; is shown above that card's words.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class MossgateStory : MonoBehaviour
    {
        struct Card
        {
            public string id, title, body;
            public Card(string id, string title, string body) { this.id = id; this.title = title; this.body = body; }
        }

        static readonly Card Opening = new Card("opening", "The Bells Fall Silent",
            "Two guardians keep the valley's year turning: the Fox of night and water, the Stag of day and harvest. Their voices ride the old bells, and Ser Corwin, last of the Bellwardens, has silenced them. A year that cannot end has begun to rot." +
            "\n\nYou wake beside the spring at Mossgate, remembering nothing. The guardians have called you. Ring the bells, Bellbearer. The wheel must turn.");
        static readonly Card Bell = new Card("bell", "The First Bell",
            "The Shrine Bell speaks for the first time since the silence, and the Fox and the Stag stir." +
            "\n\nPast the shrine court the mountain pass leads down to Brookmill. Prove yourself worthy of the next bell.");
        static readonly Card Brookmill = new Card("brookmill", "Brookmill",
            "The villagers are gone, yet the wheel still turns and the well still heals: the guardians' spring reaches even here." +
            "\n\nTo the north, rot stains the road.");
        static readonly Card Rune = new Card("rune", "The Rune",
            "\"Corwin, Bellwarden, keeper of the Stone Door. Behind it lies the Winter Gate, where each year ends.\"" +
            "\n\nHe feared a winter hard enough to kill the valley. So he silenced the bells and sealed the door, to keep winter out forever.");
        static readonly Card Stag = new Card("stag", "The Stag's Blessing",
            "The bell rings out by daylight and the beacon catches. The Stag, guardian of strength and harvest, has judged you worthy.");
        static readonly Card StoneDoor = new Card("stone_door", "The Stone Door",
            "A knight stands where Ser Corwin once kept watch. Rot has hollowed him out. He holds the door, and no longer remembers why he shut it." +
            "\n\nFree him.");
        static readonly Card Corwin = new Card("corwin", "Corwin Kneels",
            "The Corrupted Knight falls to one knee, and for a moment Ser Corwin looks out again." +
            "\n\n\"The door was never meant to be held.\"\n\nThe Stone Door opens. Winter is waiting, and after it, spring.");

        const float InputDelay = .5f, VillageRange = 24f;

        static MossgateStory openingOwner;
        internal static bool OpeningActive => openingOwner != null;
        static int advanceFrame = -1;
        internal static bool ConsumedJumpThisFrame => advanceFrame == Time.frameCount;

        readonly HashSet<string> seen = new HashSet<string>();
        readonly List<(Card card, float due)> waiting = new List<(Card, float)>();
        ExplorerPlayer player;
        ShrineBell shrineBell;
        Transform well;
        ShrineArenaSeal ruinsSeal;
        bool fighting;
        float nextSearch, oldTimeScale, shownAt;
        GameObject card, panelObject;
        // The opening also asks for a difficulty, then shows the controls guide.
        bool choosing, guideShown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStory()
        {
            openingOwner = null;
            advanceFrame = -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var host = new GameObject("Mossgate Story");
            DontDestroyOnLoad(host);
            var story = host.AddComponent<MossgateStory>();
            StagcrownBlessing.BlessingGranted += () => story.Tell(Stag, 2.5f);
        }

        /// <summary>Queues a card, unless it has been told already.</summary>
        void Tell(Card next, float delay)
        {
            if (this && seen.Add(next.id))
                waiting.Add((next, Time.time + delay));
        }

        void Update()
        {
            if (openingOwner == this)
            {
                Time.timeScale = 0f;
                var keyboard = Keyboard.current;
                if (keyboard == null) return;
                // A short wait, so a jump already being pressed doesn't skip the card unread.
                bool ready = Time.unscaledTime - shownAt >= InputDelay;
                if (choosing)
                {
                    if (keyboard.digit1Key.wasPressedThisFrame) Pick(Difficulty.Level.Easy);
                    else if (keyboard.digit2Key.wasPressedThisFrame || (ready && keyboard.spaceKey.wasPressedThisFrame)) Pick(Difficulty.Level.Normal);
                    else if (keyboard.digit3Key.wasPressedThisFrame) Pick(Difficulty.Level.Hard);
                }
                else if (ready && (keyboard.spaceKey.wasPressedThisFrame || (guideShown && keyboard.enterKey.wasPressedThisFrame)))
                {
                    advanceFrame = Time.frameCount;
                    Dismiss();
                }
                return;
            }

            if (Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                Find();
            }
            Watch();

            if (waiting.Count > 0 && Time.timeScale > 0f && Time.time >= waiting[0].due)
            {
                Show(waiting[0].card);
                waiting.RemoveAt(0);
            }
        }

        // Areas load as the player goes, so keep looking for the things the story is tied to.
        void Find()
        {
            if (!player) player = FindAnyObjectByType<ExplorerPlayer>();
            if (player && SceneManager.GetActiveScene().name == "MossgateShrine") Tell(Opening, 0f);

            if (!shrineBell)
                foreach (var bell in FindObjectsByType<ShrineBell>(FindObjectsSortMode.None))
                    if (bell.name == "Shrine Bell") shrineBell = bell;
            if (!well)
            {
                var found = GameObject.Find("Village Well");
                if (found) well = found.transform;
            }
            if (!ruinsSeal)
                foreach (var seal in FindObjectsByType<ShrineArenaSeal>(FindObjectsSortMode.None))
                    if (seal.name == "Ruins Arena Entry") { ruinsSeal = seal; fighting = false; }

            var head = GameObject.Find("Old Stone Head");
            if (head && !head.GetComponent<RuneStone>()) head.AddComponent<RuneStone>().story = this;
        }

        void Watch()
        {
            if (shrineBell && shrineBell.IsSwinging) Tell(Bell, 1.5f);

            if (well && player)
            {
                var away = player.transform.position - well.position;
                away.y = 0f;
                if (away.sqrMagnitude < VillageRange * VillageRange) Tell(Brookmill, 0f);
            }

            if (!ruinsSeal) return;
            if (ruinsSeal.IsAwaitingCompletion)
            {
                fighting = true;
                Tell(StoneDoor, 0f);
            }
            else if (fighting)
            {
                fighting = false;
                // The exit gate is only gone if the knight fell; dying just reopens the entrance.
                var gate = ruinsSeal.ExitGates[0];
                if (gate && !gate.activeSelf) Tell(Corwin, 2f);
            }
        }

        void Dismiss()
        {
            if (openingOwner != this) return;
            openingOwner = null;
            Time.timeScale = oldTimeScale;
            if (guideShown)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            choosing = guideShown = false;
            if (card)
            {
                card.SetActive(false);
                Destroy(card);
            }
        }

        void OnDestroy() => Dismiss();

        void Show(Card told)
        {
            openingOwner = this;
            shownAt = Time.unscaledTime;
            oldTimeScale = Time.timeScale;
            Time.timeScale = 0f;

            card = new GameObject("Story Card", typeof(RectTransform));
            card.transform.SetParent(transform, false);
            var canvas = card.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 75;
            canvas.pixelPerfect = true;
            var scaler = card.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.65f;

            var veil = NewRect("Backdrop", card.transform);
            veil.anchorMin = Vector2.zero;
            veil.anchorMax = Vector2.one;
            veil.offsetMin = veil.offsetMax = Vector2.zero;
            var veilImage = veil.gameObject.AddComponent<Image>();
            veilImage.color = new Color32(15, 10, 8, 205);
            veilImage.raycastTarget = false;

            const float width = 880f, textWidth = 760f;
            var panel = NewRect("Panel", veil);
            var background = panel.gameObject.AddComponent<Image>();
            background.color = new Color32(42, 28, 23, 255);
            background.raycastTarget = false;
            var trim = panel.gameObject.AddComponent<Outline>();
            trim.effectColor = new Color32(192, 141, 81, 255);
            trim.effectDistance = new Vector2(3f, -3f);

            float y = 34f;
            var picture = Resources.Load<Sprite>("Story/" + told.id);
            if (picture)
            {
                var image = Place(NewRect("Picture", panel), width, y, new Vector2(textWidth, 380f)).gameObject.AddComponent<Image>();
                image.sprite = picture;
                image.preserveAspect = true;
                image.raycastTarget = false;
                y += 400f;
            }

            var title = NewLabel("Title", panel, 36f, told.title);
            title.fontStyle = FontStyles.Bold;
            title.color = new Color32(248, 202, 134, 255);
            Place(title.rectTransform, width, y, new Vector2(textWidth, 52f));
            y += 76f;

            var body = NewLabel("Words", panel, 25f, told.body);
            float height = Mathf.Ceil(body.GetPreferredValues(told.body, textWidth, 0f).y);
            Place(body.rectTransform, width, y, new Vector2(textWidth, height));
            y += height + 30f;

            panelObject = panel.gameObject;
            choosing = told.id == Opening.id;
            if (choosing)
            {
                card.AddComponent<GraphicRaycaster>();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                var ask = NewLabel("Difficulty Prompt", panel, 26f, "Choose your difficulty");
                ask.fontStyle = FontStyles.Bold;
                ask.color = new Color32(248, 202, 134, 255);
                Place(ask.rectTransform, width, y, new Vector2(textWidth, 40f));
                y += 56f;
                Choice(panel, "1  Easy", width, y, -250f, Difficulty.Level.Easy);
                Choice(panel, "2  Normal", width, y, 0f, Difficulty.Level.Normal);
                Choice(panel, "3  Hard", width, y, 250f, Difficulty.Level.Hard);
                y += 82f;
            }
            else
            {
                var prompt = NewLabel("Continue", panel, 22f, "Continue  [Space]");
                prompt.fontStyle = FontStyles.Bold;
                prompt.color = new Color32(248, 202, 134, 255);
                Place(prompt.rectTransform, width, y, new Vector2(textWidth, 32f));
            }

            panel.sizeDelta = new Vector2(width, y + 62f);
        }

        void Choice(RectTransform panel, string label, float width, float y, float x, Difficulty.Level level)
        {
            var box = Place(NewRect(label, panel), width, y, new Vector2(230f, 66f));
            box.anchoredPosition += new Vector2(x, 0f);
            var image = box.gameObject.AddComponent<Image>();
            image.color = new Color32(227, 207, 166, 255);
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => Pick(level));
            var text = NewLabel("Label", box, 28f, label);
            text.fontStyle = FontStyles.Bold;
            text.color = new Color32(51, 31, 20, 255);
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            Place(text.rectTransform, 230f, 16f, new Vector2(230f, 40f));
        }

        void Pick(Difficulty.Level level)
        {
            if (!choosing || openingOwner != this) return;
            choosing = false;
            guideShown = true;
            shownAt = Time.unscaledTime;
            Difficulty.Choose(level);
            panelObject.SetActive(false);

            var veil = (RectTransform)panelObject.transform.parent;
            ControlsGuide.Build(veil).anchoredPosition = new Vector2(0f, 40f);
            var start = NewLabel("Start Prompt", veil, 32f, level + " chosen.   Press Space to start.");
            start.fontStyle = FontStyles.Bold;
            start.color = new Color32(248, 202, 134, 255);
            var rect = start.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(900f, 50f);
            rect.anchoredPosition = new Vector2(0f, -420f);
        }

        // Stacks things from the top of the panel, centred.
        static RectTransform Place(RectTransform rect, float panelWidth, float fromTop, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2((panelWidth - size.x) * .5f, -fromTop);
            rect.sizeDelta = size;
            return rect;
        }

        static TMP_Text NewLabel(string label, Transform parent, float size, string words)
        {
            var text = NewRect(label, parent).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = GameUIFont.Tmp;
            text.fontSize = size;
            text.text = words;
            text.color = new Color32(253, 237, 213, 255);
            text.alignment = TextAlignmentOptions.Top;
            text.raycastTarget = false;
            return text;
        }

        static RectTransform NewRect(string label, Transform parent)
        {
            var rect = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>Lets the Old Stone Head be read with E.</summary>
        sealed class RuneStone : Interactable
        {
            public MossgateStory story;
            public override string Prompt => "read the rune";

            void Awake() => range = 4.5f;

            public override void Interact(ExplorerPlayer reader)
            {
                // Asked for on purpose, so it can be read again.
                story.seen.Remove(Rune.id);
                story.Tell(Rune, 0f);
            }
        }
    }
}
