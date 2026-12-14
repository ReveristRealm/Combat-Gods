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

        void LateUpdate()
        {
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
