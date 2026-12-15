using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CombatGods
{
    public class HealthBarUI : MonoBehaviour
    {
        public Health target;
        public Slider healthSlider;
        public Image fillImage;
        public bool billboard = true;

        Canvas worldCanvas;
        bool hidCanvas;
        Health labelTarget;
        TextMeshProUGUI hpLabel;
        int shownCurrent = -1, shownMax = -1;

        // The player's own bar sits fixed on screen: a bar floating over their head swells
        // across the whole view whenever the camera gets close.
        GameObject screenHud;
        RectTransform screenFill;
        Image screenFillImage;
        TextMeshProUGUI screenLabel;

        public bool IsWorldBarFor(Health health)
            => isActiveAndEnabled && worldCanvas && healthSlider && fillImage &&
               (target == health || (!target && GetComponentInParent<Health>() == health));

        void Awake()
        {
            var canvas = GetComponentInParent<Canvas>(true);
            if (canvas && canvas.renderMode == RenderMode.WorldSpace)
                worldCanvas = canvas;
        }

        void OnDisable()
        {
            SetWorldVisible(true);
        }

        void SetWorldVisible(bool visible)
        {
            if (!worldCanvas) return;
            if (!visible && worldCanvas.enabled)
            {
                worldCanvas.enabled = false;
                hidCanvas = true;
            }
            else if (visible && hidCanvas)
            {
                worldCanvas.enabled = true;
                hidCanvas = false;
            }
        }

        void UpdateHealthLabel()
        {
            if (!worldCanvas) return;
            if (labelTarget != target)
            {
                labelTarget = target;
                bool showNumbers = !target.GetComponent<TrainingDummy>() &&
                    (target.GetComponent<ExplorerPlayer>() || target.GetComponent<PlayerCombat>() || target.GetComponent<EnemyBrain>());
                if (showNumbers && !hpLabel)
                {
                    var label = new GameObject("Current / Max HP", typeof(RectTransform));
                    var rect = (RectTransform)label.transform;
                    rect.SetParent(healthSlider.transform, false);
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                    rect.sizeDelta = new Vector2(136f, 28f);
                    rect.anchoredPosition = new Vector2(0f, 16f);
                    hpLabel = label.AddComponent<TextMeshProUGUI>();
                    hpLabel.font = GameUIFont.Tmp;
                    hpLabel.fontSize = 23f;
                    hpLabel.fontStyle = FontStyles.Bold;
                    hpLabel.color = new Color32(255, 234, 188, 255);
                    hpLabel.alignment = TextAlignmentOptions.Center;
                    hpLabel.outlineColor = new Color32(25, 16, 10, 255);
                    hpLabel.outlineWidth = 0.2f;
                    hpLabel.raycastTarget = false;
                }
                if (hpLabel) hpLabel.gameObject.SetActive(showNumbers);
            }
            if (!hpLabel || !hpLabel.gameObject.activeSelf) return;

            int current = Mathf.CeilToInt(target.Current);
            int max = Mathf.CeilToInt(target.maxHealth);
            if (current == shownCurrent && max == shownMax) return;
            shownCurrent = current;
            shownMax = max;
            hpLabel.SetText("{0:0} / {1:0}", (float)current, (float)max);
        }

        static Color32 HealthColor(float percent)
        {
            if (percent > 0.75f) return new Color32(86, 217, 114, 255);
            if (percent > 0.50f) return new Color32(247, 214, 96, 255);
            if (percent > 0.25f) return new Color32(255, 153, 70, 255);
            return new Color32(245, 79, 88, 255);
        }

        void UpdateScreenHud()
        {
            if (worldCanvas) worldCanvas.enabled = false;
            if (!screenHud) BuildScreenHud();
            bool show = target.isActiveAndEnabled && Time.timeScale != 0f;
            if (screenHud.activeSelf != show) screenHud.SetActive(show);
            screenFill.anchorMax = new Vector2(Mathf.Clamp01(target.Normalized), 1f);
            screenFillImage.color = HealthColor(target.Normalized);
            screenLabel.SetText("HP  {0:0} / {1:0}", Mathf.Ceil(target.Current), Mathf.Ceil(target.maxHealth));
        }

        void BuildScreenHud()
        {
            screenHud = new GameObject("Player Health HUD", typeof(RectTransform));
            screenHud.transform.SetParent(target.transform, false);
            var canvas = screenHud.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 18;
            var scaler = screenHud.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var frame = Panel("Frame", screenHud.transform, new Color32(71, 43, 26, 245));
            frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.zero;
            frame.anchoredPosition = new Vector2(262f, 34f); // right of the Inventory button; its hint and list open above, clear of this bar
            frame.sizeDelta = new Vector2(340f, 40f);

            var track = Panel("Track", frame, new Color32(30, 18, 14, 255));
            track.anchorMin = Vector2.zero;
            track.anchorMax = Vector2.one;
            track.offsetMin = new Vector2(5f, 5f);
            track.offsetMax = new Vector2(-5f, -5f);

            screenFill = Panel("Fill", track, Color.green);
            screenFill.anchorMin = Vector2.zero;
            screenFill.anchorMax = Vector2.one;
            screenFill.offsetMin = screenFill.offsetMax = Vector2.zero;
            screenFillImage = screenFill.GetComponent<Image>();

            screenLabel = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            screenLabel.transform.SetParent(frame, false);
            screenLabel.rectTransform.anchorMin = Vector2.zero;
            screenLabel.rectTransform.anchorMax = Vector2.one;
            screenLabel.rectTransform.offsetMin = screenLabel.rectTransform.offsetMax = Vector2.zero;
            screenLabel.font = GameUIFont.Tmp;
            screenLabel.fontSize = 22f;
            screenLabel.fontStyle = FontStyles.Bold;
            screenLabel.alignment = TextAlignmentOptions.Center;
            screenLabel.color = Color.white;
            screenLabel.outlineColor = new Color32(25, 16, 10, 255);
            screenLabel.outlineWidth = 0.25f;
            screenLabel.raycastTarget = false;
        }

        static RectTransform Panel(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image.rectTransform;
        }

        void LateUpdate()
        {
            if (target && target.GetComponent<ExplorerPlayer>())
            {
                UpdateScreenHud();
                return;
            }

            bool alive = target && target.isActiveAndEnabled && !target.IsDead;
            SetWorldVisible(alive && Time.timeScale != 0f);
            if (!alive || !healthSlider || !fillImage)
                return;

            UpdateHealthLabel();

            // Update health bar length
            healthSlider.maxValue = target.maxHealth;
            healthSlider.value = target.Current;

            // Update health bar color
            float percent = target.Normalized;

            if (percent > 0.75f)
                fillImage.color = new Color32(86, 217, 114, 255);
            else if (percent > 0.50f)
                fillImage.color = new Color32(247, 214, 96, 255);
            else if (percent > 0.25f)
                fillImage.color = new Color32(255, 153, 70, 255);
            else
                fillImage.color = new Color32(245, 79, 88, 255);

            // Always face the camera
            if (billboard && Camera.main != null)
            {
                transform.rotation =
                    Camera.main.transform.rotation;
            }
        }
    }
}
