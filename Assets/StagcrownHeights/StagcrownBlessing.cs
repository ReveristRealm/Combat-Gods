using System;
using UnityEngine;
using UnityEngine.UI;

namespace CombatGods
{
    /// <summary>
    /// The Stag's blessing at Stagcrown Heights. The Stag is the guardian of day, so its bell only
    /// answers while the sun is up: ring it by day and the beacon on the old watchtower lights,
    /// the stag statue glows, and <see cref="Granted"/> turns true for the rest of the play
    /// session. Rung at night, the bell swings but nothing answers.
    ///
    /// Objectives, sound and the cutscene belong to Person 4: hook them to <see cref="BlessingGranted"/>.
    /// The short caption shown here is a stand-in until then.
    /// </summary>
    public sealed class StagcrownBlessing : MonoBehaviour
    {
        [SerializeField] private ShrineBell bell;

        [Header("Lit by the blessing")]
        [Tooltip("Flame meshes and fire effects, hidden until the beacon is lit.")]
        [SerializeField] private Renderer[] beaconFlames;
        [SerializeField] private Light[] beaconLights;
        [SerializeField] private Light[] statueLights;

        [Header("Day, as DayNightAtmosphere counts it (0 midnight, 0.5 noon)")]
        [SerializeField] private float dayFrom = 0.23f;
        [SerializeField] private float dayUntil = 0.77f;

        [Header("Stand-in captions")]
        [SerializeField] private string grantedMessage = "The Stag hears the bell. The beacon burns over the valley.";
        [SerializeField] private string nightMessage = "The Stag sleeps. Ring again by day.";
        [SerializeField] private float captionSeconds = 4f;

        /// <summary>True once the Stag's bell has been rung by day in this play session.</summary>
        public static bool Granted { get; private set; }

        /// <summary>Fires once, when the blessing is first granted.</summary>
        public static event Action BlessingGranted;

        /// <summary>Forgets the blessing for a new run (Play Again). Leaves listeners subscribed.</summary>
        internal static void ResetRun() => Granted = false;

        private DayNightAtmosphere sky;
        private float nextSkySearch;
        private bool wasSwinging;
        private GameObject captionPanel;
        private Text captionText;
        private float captionUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            Granted = false;
            BlessingGranted = null;
        }

        private void Awake()
        {
            SetLit(Granted);
        }

        private void Update()
        {
            if (!sky && Time.unscaledTime >= nextSkySearch)
            {
                nextSkySearch = Time.unscaledTime + 2f;
                sky = FindAnyObjectByType<DayNightAtmosphere>();
            }

            bool swinging = bell && bell.IsSwinging;
            if (swinging && !wasSwinging)
                OnRung();
            wasSwinging = swinging;

            if (captionPanel && captionPanel.activeSelf && Time.unscaledTime >= captionUntil)
                captionPanel.SetActive(false);
        }

        /// <summary>True while the sun is up. With no day-night cycle in play it is always day.</summary>
        public bool IsDay()
        {
            if (!sky)
                return true;

            float t = sky.TimeOfDay;
            return t >= dayFrom && t < dayUntil;
        }

        private void OnRung()
        {
            if (Granted)
                return;

            if (!IsDay())
            {
                ShowCaption(nightMessage);
                return;
            }

            Granted = true;
            SetLit(true);
            ShowCaption(grantedMessage);
            BlessingGranted?.Invoke();
        }

        private void SetLit(bool lit)
        {
            if (beaconFlames != null)
            {
                foreach (Renderer flame in beaconFlames)
                {
                    if (flame)
                        flame.enabled = lit;
                }
            }

            // The objects stay active so DayNightAtmosphere keeps track of the lights, and
            // flickers them like every other fire.
            if (beaconLights != null)
            {
                foreach (Light glow in beaconLights)
                {
                    if (glow)
                        glow.enabled = lit;
                }
            }

            if (statueLights != null)
            {
                foreach (Light glow in statueLights)
                {
                    if (glow)
                        glow.enabled = lit;
                }
            }
        }

        private void ShowCaption(string message)
        {
            if (string.IsNullOrEmpty(message))
                return;

            if (!captionPanel)
                BuildCaption();

            captionText.text = message;
            captionPanel.SetActive(true);
            captionUntil = Time.unscaledTime + captionSeconds;
        }

        // Same oak and parchment look as the bell hint, a little higher so both can show at once.
        private void BuildCaption()
        {
            var host = new GameObject("Stagcrown Caption");
            host.transform.SetParent(transform, false);
            var canvas = host.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6;

            var scaler = host.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            captionPanel = NewImage("Caption Panel", host.transform, new Color(0.27f, 0.17f, 0.09f, 0.95f));
            var frame = (RectTransform)captionPanel.transform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0f);
            frame.anchoredPosition = new Vector2(0f, 270f);
            frame.sizeDelta = new Vector2(860f, 84f);

            var inset = (RectTransform)NewImage("Parchment", frame, new Color(0.93f, 0.85f, 0.66f, 0.97f)).transform;
            Stretch(inset, 6f);

            captionText = new GameObject("Caption Text", typeof(RectTransform)).AddComponent<Text>();
            captionText.transform.SetParent(inset, false);
            captionText.font = GameUIFont.Legacy;
            captionText.fontSize = 28;
            captionText.fontStyle = FontStyle.Bold;
            captionText.alignment = TextAnchor.MiddleCenter;
            captionText.color = new Color(0.24f, 0.14f, 0.06f);
            captionText.raycastTarget = false;
            Stretch((RectTransform)captionText.transform, 8f);

            captionPanel.SetActive(false);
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
