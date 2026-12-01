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

        void LateUpdate()
        {
            if (target == null)
                return;

            // Update health bar length
            healthSlider.maxValue = target.maxHealth;
            healthSlider.value = target.Current;

            // Update health bar color
            float percent = target.Normalized;

            if (percent > 0.75f)
                fillImage.color = Color.green;
            else if (percent > 0.50f)
                fillImage.color = Color.yellow;
            else if (percent > 0.25f)
                fillImage.color = new Color(1f, 0.5f, 0f);
            else
                fillImage.color = Color.red;

            // Always face the camera
            if (billboard && Camera.main != null)
            {
                transform.rotation =
                    Camera.main.transform.rotation;
            }
        }
    }
}