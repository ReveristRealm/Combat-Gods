using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CombatGods
{
    public sealed class CompassBarHUD : MonoBehaviour
    {
        [System.Serializable]
        public struct LandmarkMarker
        {
            public string label;
            public Vector3 worldPosition;
            public Color color;
        }

        [Header("Layout")]
        [SerializeField] private float barWidth = 460f;
        [SerializeField] private float barHeight = 36f;
        [SerializeField] private float topMargin = 20f;
        [SerializeField] private float visibleAngleRange = 150f;

        [Header("Landmarks")]
        [SerializeField] private LandmarkMarker[] landmarks =
        {
            new LandmarkMarker { label = "Shrine", worldPosition = new Vector3(0f, 4.3f, 30f), color = new Color(0.95f, 0.80f, 0.35f, 1f) },
            new LandmarkMarker { label = "Pass", worldPosition = new Vector3(0f, 5.6f, 54f), color = new Color(0.45f, 0.88f, 0.78f, 1f) },
            new LandmarkMarker { label = "Brookmill", worldPosition = new Vector3(-1.5f, 0f, 112f), color = new Color(0.55f, 0.82f, 0.98f, 1f) }
        };

        private readonly List<(RectTransform rect, float angleDeg)> headingItems = new List<(RectTransform, float)>();
        private readonly List<(RectTransform rect, Text distText, LandmarkMarker data)> markerItems = new List<(RectTransform, Text, LandmarkMarker)>();

        private ExplorerPlayer player;
        private Camera activeCam;
        private Font uiFont;

        private void Awake()
        {
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!uiFont)
                uiFont = Font.CreateDynamicFontFromOSFont("Arial", 14);

            BuildUI();
        }

        private void LateUpdate()
        {
            if (!player)
                player = FindAnyObjectByType<ExplorerPlayer>();
            if (!activeCam || !activeCam.isActiveAndEnabled)
                activeCam = player && player.viewCamera ? player.viewCamera : Camera.main;
            if (!activeCam)
                return;

            float yaw = activeCam.transform.eulerAngles.y;
            float pxPerDeg = barWidth / visibleAngleRange;

            for (int i = 0; i < headingItems.Count; i++)
            {
                var item = headingItems[i];
                float delta = Mathf.DeltaAngle(yaw, item.angleDeg);
                bool inRange = Mathf.Abs(delta) <= visibleAngleRange * 0.55f;
                if (item.rect.gameObject.activeSelf != inRange)
                    item.rect.gameObject.SetActive(inRange);
                if (inRange)
                    item.rect.anchoredPosition = new Vector2(delta * pxPerDeg, item.rect.anchoredPosition.y);
            }

            Vector3 origin = player ? player.transform.position : activeCam.transform.position;
            float halfClamp = barWidth * 0.5f - 18f;
            for (int i = 0; i < markerItems.Count; i++)
            {
                var m = markerItems[i];
                Vector3 to = m.data.worldPosition - origin;
                to.y = 0f;
                float dist = to.magnitude;
                float targetAngle = to.sqrMagnitude > 0.01f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : yaw;
                float delta = Mathf.DeltaAngle(yaw, targetAngle);
                float x = Mathf.Clamp(delta * pxPerDeg, -halfClamp, halfClamp);
                m.rect.anchoredPosition = new Vector2(x, -26f);
                m.distText.text = dist < 1000f ? Mathf.RoundToInt(dist) + "m" : "";
            }
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("CompassCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Outer frame
            var barGo = new GameObject("CompassBar");
            barGo.transform.SetParent(canvasGo.transform, false);
            var barRect = barGo.AddComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0.5f, 1f);
            barRect.anchorMax = new Vector2(0.5f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.anchoredPosition = new Vector2(0f, -topMargin);
            barRect.sizeDelta = new Vector2(barWidth, barHeight);

            var bg = barGo.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.10f, 0.11f, 0.72f);
            bg.raycastTarget = false;

            var outline = barGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.82f, 0.72f, 0.45f, 0.55f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);

            barGo.AddComponent<RectMask2D>();

            // Center pointer tick
            var ptrGo = CreateUIObject("CenterPointer", barRect, new Vector2(2f, 10f), new Vector2(0f, 13f));
            var ptrImg = ptrGo.gameObject.AddComponent<Image>();
            ptrImg.color = new Color(0.96f, 0.84f, 0.45f, 0.95f);
            ptrImg.raycastTarget = false;

            // Cardinal & intercardinal labels + 15-degree ticks
            string[] cardinals = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            for (int deg = 0; deg < 360; deg += 15)
            {
                if (deg % 45 == 0)
                {
                    string label = cardinals[deg / 45];
                    bool isMajor = deg % 90 == 0;
                    var lblRect = CreateUIObject("Dir_" + label, barRect, new Vector2(34f, 24f), new Vector2(0f, -2f));
                    var txt = lblRect.gameObject.AddComponent<Text>();
                    txt.font = uiFont;
                    txt.text = label;
                    txt.alignment = TextAnchor.MiddleCenter;
                    txt.fontSize = isMajor ? 16 : 12;
                    txt.fontStyle = isMajor ? FontStyle.Bold : FontStyle.Normal;
                    txt.color = label == "N" ? new Color(0.96f, 0.80f, 0.36f, 1f) : new Color(0.92f, 0.94f, 0.92f, isMajor ? 0.95f : 0.70f);
                    txt.raycastTarget = false;
                    headingItems.Add((lblRect, deg));
                }
                else
                {
                    var tickRect = CreateUIObject("Tick_" + deg, barRect, new Vector2(1.5f, 6f), new Vector2(0f, 12f));
                    var tickImg = tickRect.gameObject.AddComponent<Image>();
                    tickImg.color = new Color(0.80f, 0.84f, 0.82f, 0.45f);
                    tickImg.raycastTarget = false;
                    headingItems.Add((tickRect, deg));
                }
            }

            // Landmark markers just below the bar
            var markerContainer = CreateUIObject("Markers", barRect.parent as RectTransform, new Vector2(barWidth, 24f), new Vector2(0f, -topMargin - barHeight));
            markerContainer.anchorMin = new Vector2(0.5f, 1f);
            markerContainer.anchorMax = new Vector2(0.5f, 1f);
            markerContainer.pivot = new Vector2(0.5f, 1f);
            markerContainer.anchoredPosition = new Vector2(0f, -topMargin - barHeight + 18f);

            for (int i = 0; i < landmarks.Length; i++)
            {
                var lm = landmarks[i];
                var mRect = CreateUIObject("Marker_" + lm.label, markerContainer, new Vector2(54f, 24f), new Vector2(0f, -26f));

                var dot = CreateUIObject("Diamond", mRect, new Vector2(8f, 8f), new Vector2(0f, 7f));
                dot.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var dotImg = dot.gameObject.AddComponent<Image>();
                dotImg.color = lm.color;
                dotImg.raycastTarget = false;

                var distRect = CreateUIObject("Dist", mRect, new Vector2(54f, 16f), new Vector2(0f, -6f));
                var distTxt = distRect.gameObject.AddComponent<Text>();
                distTxt.font = uiFont;
                distTxt.fontSize = 11;
                distTxt.alignment = TextAnchor.MiddleCenter;
                distTxt.color = new Color(lm.color.r, lm.color.g, lm.color.b, 0.92f);
                distTxt.raycastTarget = false;

                markerItems.Add((mRect, distTxt, lm));
            }
        }

        private static RectTransform CreateUIObject(string name, RectTransform parent, Vector2 size, Vector2 anchoredPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;
            return rt;
        }
    }
}
