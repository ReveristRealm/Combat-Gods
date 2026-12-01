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
        [SerializeField] private float barWidth = 480f;
        [SerializeField] private float barHeight = 38f;
        [SerializeField] private float topMargin = 18f;
        [SerializeField] private float visibleAngleRange = 150f;

        [Header("Landmarks")]
        [SerializeField] private LandmarkMarker[] landmarks =
        {
            new LandmarkMarker { label = "Shrine", worldPosition = new Vector3(0f, 4.3f, 30f), color = new Color(0.84f, 0.58f, 0.16f, 1f) },
            new LandmarkMarker { label = "Pass", worldPosition = new Vector3(0f, 5.6f, 54f), color = new Color(0.18f, 0.62f, 0.54f, 1f) },
            new LandmarkMarker { label = "Brookmill", worldPosition = new Vector3(-1.5f, 0f, 112f), color = new Color(0.22f, 0.48f, 0.78f, 1f) }
        };

        private static readonly Color WoodDark = new Color(0.28f, 0.17f, 0.10f, 0.96f);
        private static readonly Color BronzeTrim = new Color(0.76f, 0.56f, 0.25f, 0.95f);
        private static readonly Color Parchment = new Color(0.93f, 0.87f, 0.74f, 0.94f);
        private static readonly Color InkDark = new Color(0.20f, 0.12f, 0.08f, 1f);
        private static readonly Color HeroCrimson = new Color(0.72f, 0.19f, 0.14f, 1f);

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
                bool inRange = Mathf.Abs(delta) <= visibleAngleRange * 0.52f;
                if (item.rect.gameObject.activeSelf != inRange)
                    item.rect.gameObject.SetActive(inRange);
                if (inRange)
                    item.rect.anchoredPosition = new Vector2(delta * pxPerDeg, item.rect.anchoredPosition.y);
            }

            Vector3 origin = player ? player.transform.position : activeCam.transform.position;
            float halfClamp = barWidth * 0.5f - 20f;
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

            // Outer oak wood frame
            var frameRect = CreateUIObject("CompassFrame", canvasGo.GetComponent<RectTransform>(), new Vector2(barWidth + 10f, barHeight + 8f), new Vector2(0f, -topMargin));
            frameRect.anchorMin = new Vector2(0.5f, 1f);
            frameRect.anchorMax = new Vector2(0.5f, 1f);
            frameRect.pivot = new Vector2(0.5f, 1f);
            var frameImg = frameRect.gameObject.AddComponent<Image>();
            frameImg.color = WoodDark;
            frameImg.raycastTarget = false;
            var frameOutline = frameRect.gameObject.AddComponent<Outline>();
            frameOutline.effectColor = BronzeTrim;
            frameOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // Inner parchment strip
            var barRect = CreateUIObject("CompassBar", frameRect, new Vector2(barWidth, barHeight), Vector2.zero);
            var bg = barRect.gameObject.AddComponent<Image>();
            bg.color = Parchment;
            bg.raycastTarget = false;
            var innerOutline = barRect.gameObject.AddComponent<Outline>();
            innerOutline.effectColor = new Color(0.55f, 0.39f, 0.20f, 0.65f);
            innerOutline.effectDistance = new Vector2(1f, -1f);
            barRect.gameObject.AddComponent<RectMask2D>();

            // Center pointer
            var ptrRect = CreateUIObject("CenterPointer", frameRect, new Vector2(8f, 8f), new Vector2(0f, barHeight * 0.5f - 1f));
            ptrRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var ptrImg = ptrRect.gameObject.AddComponent<Image>();
            ptrImg.color = HeroCrimson;
            ptrImg.raycastTarget = false;

            // Cardinal & intercardinal labels + 15-degree ticks
            string[] cardinals = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            for (int deg = 0; deg < 360; deg += 15)
            {
                if (deg % 45 == 0)
                {
                    string label = cardinals[deg / 45];
                    bool isMajor = deg % 90 == 0;
                    var lblRect = CreateUIObject("Dir_" + label, barRect, new Vector2(36f, 26f), new Vector2(0f, -1f));
                    var txt = lblRect.gameObject.AddComponent<Text>();
                    txt.font = uiFont;
                    txt.text = label;
                    txt.alignment = TextAnchor.MiddleCenter;
                    txt.fontSize = isMajor ? 17 : 12;
                    txt.fontStyle = isMajor ? FontStyle.Bold : FontStyle.Normal;
                    txt.color = label == "N" ? HeroCrimson : (isMajor ? InkDark : new Color(0.35f, 0.24f, 0.16f, 0.85f));
                    txt.raycastTarget = false;
                    headingItems.Add((lblRect, deg));
                }
                else
                {
                    var tickRect = CreateUIObject("Tick_" + deg, barRect, new Vector2(1.5f, 7f), new Vector2(0f, 13f));
                    var tickImg = tickRect.gameObject.AddComponent<Image>();
                    tickImg.color = new Color(0.38f, 0.26f, 0.16f, 0.48f);
                    tickImg.raycastTarget = false;
                    headingItems.Add((tickRect, deg));
                }
            }

            // Landmark markers below the frame
            var markerContainer = CreateUIObject("Markers", canvasGo.GetComponent<RectTransform>(), new Vector2(barWidth, 26f), new Vector2(0f, -topMargin - barHeight + 14f));
            markerContainer.anchorMin = new Vector2(0.5f, 1f);
            markerContainer.anchorMax = new Vector2(0.5f, 1f);
            markerContainer.pivot = new Vector2(0.5f, 1f);

            for (int i = 0; i < landmarks.Length; i++)
            {
                var lm = landmarks[i];
                var mRect = CreateUIObject("Marker_" + lm.label, markerContainer, new Vector2(56f, 26f), new Vector2(0f, -26f));

                var dot = CreateUIObject("Diamond", mRect, new Vector2(9f, 9f), new Vector2(0f, 8f));
                dot.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var dotImg = dot.gameObject.AddComponent<Image>();
                dotImg.color = lm.color;
                dotImg.raycastTarget = false;
                var dotOut = dot.gameObject.AddComponent<Outline>();
                dotOut.effectColor = WoodDark;
                dotOut.effectDistance = new Vector2(1f, -1f);

                var pill = CreateUIObject("DistPill", mRect, new Vector2(44f, 15f), new Vector2(0f, -6f));
                var pillImg = pill.gameObject.AddComponent<Image>();
                pillImg.color = new Color(0.24f, 0.15f, 0.09f, 0.78f);
                pillImg.raycastTarget = false;

                var distRect = CreateUIObject("Dist", pill, new Vector2(44f, 15f), Vector2.zero);
                var distTxt = distRect.gameObject.AddComponent<Text>();
                distTxt.font = uiFont;
                distTxt.fontSize = 11;
                distTxt.fontStyle = FontStyle.Bold;
                distTxt.alignment = TextAnchor.MiddleCenter;
                distTxt.color = Parchment;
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
