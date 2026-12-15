using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CombatGods
{
    /// <summary>
    /// Corner mini map: an orthographic top-down camera follows the player into a render texture,
    /// shown bottom-right with the player arrow and icons for every enabled <see cref="MiniMapMarker"/>.
    /// The map turns with the player's view, so "up" is always where the camera looks.
    /// Builds its own canvas in code, like CompassBarHUD. It adds itself next to CompassBarHUD at
    /// runtime, so no scene has to be edited.
    /// </summary>
    public sealed class MiniMapHUD : MonoBehaviour
    {
        [Header("Layout")]
        [SerializeField] private float mapSize = 230f;
        [SerializeField] private Vector2 cornerMargin = new Vector2(24f, 24f);

        [Header("Camera")]
        [Tooltip("World metres shown across the map.")]
        [SerializeField] private float worldSpan = 70f;
        [SerializeField] private float cameraHeight = 60f;
        [SerializeField] private int textureSize = 256;
        [Tooltip("Render the map every Nth frame to save GPU time.")]
        [SerializeField, Min(1)] private int renderEveryNFrames = 4; // the map redraws the world, so this is costly

        [Header("Icons")]
        [SerializeField] private float iconSize = 12f;
        [SerializeField] private float playerArrowSize = 18f;

        private static readonly Color WoodDark = new Color(0.28f, 0.17f, 0.10f, 0.96f);
        private static readonly Color BronzeTrim = new Color(0.76f, 0.56f, 0.25f, 0.95f);
        private static readonly Color Parchment = new Color(0.93f, 0.87f, 0.74f, 1f);
        private static readonly Color HeroCrimson = new Color(0.72f, 0.19f, 0.14f, 1f);

        private ExplorerPlayer player;
        private Camera mapCam;
        private RenderTexture mapTexture;
        private RectTransform mapRect;
        private RectTransform frameRect;
        private bool fullMap;
        private const float FullMapScale = 3.6f;
        private const float FullMapSpan = 220f; // metres across when the big map is open
        private RectTransform iconLayer;
        private RectTransform playerArrow;
        private RectTransform northMarker;
        private Canvas canvas;
        private Sprite dotSprite;
        private Sprite arrowSprite;
        private Font uiFont;

        private readonly Dictionary<MiniMapMarker, Image> icons = new Dictionary<MiniMapMarker, Image>();
        private readonly List<MiniMapMarker> staleIcons = new List<MiniMapMarker>();
        private readonly List<Renderer> hiddenDuringMapRender = new List<Renderer>();
        private CloudDrift[] cloudRoots = new CloudDrift[0];
        private float nextCloudSearch;
        private bool fogWasOn;
        private float lodBiasBefore;
        private const float MapLodScale = 0.35f; // trees are a few pixels on the map: draw their cheap versions

        // ---------- Bootstrap: attach next to the compass on the playable route ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAttach();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryAttach();

        private static void TryAttach()
        {
            if (FindAnyObjectByType<MiniMapHUD>())
                return;
            var compass = FindAnyObjectByType<CompassBarHUD>();
            if (compass)
                compass.gameObject.AddComponent<MiniMapHUD>();
        }

        // ---------- Lifecycle ----------

        private void Awake()
        {
            uiFont = GameUIFont.Legacy;

            dotSprite = MakeDotSprite(32);
            arrowSprite = MakeArrowSprite(32);
            BuildCamera();
            BuildUI();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
        }

        private void OnDestroy()
        {
            if (mapCam)
                Destroy(mapCam.gameObject);
            if (mapTexture)
            {
                mapTexture.Release();
                Destroy(mapTexture);
            }
        }

        private void LateUpdate()
        {
            if (!player)
                player = FindAnyObjectByType<ExplorerPlayer>();

            // Hide while paused (timeScale is 0 while the pause menu is open).
            bool show = player && Time.timeScale > 0f;
            if (canvas.enabled != show)
                canvas.enabled = show;
            if (!show)
            {
                mapCam.enabled = false;
                return;
            }

            Camera view = player.viewCamera ? player.viewCamera : Camera.main;
            float yaw = view ? view.transform.eulerAngles.y : player.transform.eulerAngles.y;
            Vector3 center = player.transform.position;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.nKey.wasPressedThisFrame)
                SetFullMap(!fullMap);
            float span = fullMap ? FullMapSpan : worldSpan;
            if (fullMap) yaw = 0f; // the big map keeps north up

            mapCam.enabled = Time.frameCount % renderEveryNFrames == 0;
            mapCam.orthographicSize = span * 0.5f;
            mapCam.transform.SetPositionAndRotation(center + Vector3.up * cameraHeight, Quaternion.Euler(90f, yaw, 0f));

            Transform facing = player.visual ? player.visual : player.transform;
            playerArrow.localRotation = Quaternion.Euler(0f, 0f, yaw - facing.eulerAngles.y);

            float pxPerMetre = mapSize / span;
            Quaternion toMap = Quaternion.Euler(0f, -yaw, 0f);
            float half = mapSize * 0.5f;
            float rim = half - iconSize * 0.6f;

            // North tick on the rim.
            Vector3 north = toMap * Vector3.forward;
            northMarker.anchoredPosition = ClampToSquare(new Vector2(north.x, north.z) * mapSize, half - 9f);

            UpdateIcons(center, toMap, pxPerMetre, half, rim);

            // Keep markers readable instead of letting the big map blow them up with the frame.
            var markerScale = Vector3.one * (fullMap ? 0.45f : 1f);
            playerArrow.localScale = northMarker.localScale = markerScale;
            foreach (var icon in icons.Values)
                if (icon) icon.rectTransform.localScale = markerScale;
        }

        private void UpdateIcons(Vector3 center, Quaternion toMap, float pxPerMetre, float half, float rim)
        {
            var markers = MiniMapMarker.Active;
            for (int i = 0; i < markers.Count; i++)
            {
                var marker = markers[i];
                if (!icons.TryGetValue(marker, out var img))
                {
                    img = CreateIcon(marker);
                    icons.Add(marker, img);
                }

                Vector3 rel = toMap * (marker.Position - center);
                Vector2 pos = new Vector2(rel.x, rel.z) * pxPerMetre;
                bool inside = Mathf.Abs(pos.x) <= rim && Mathf.Abs(pos.y) <= rim;
                bool visible = inside || marker.PinToEdge;
                if (img.gameObject.activeSelf != visible)
                    img.gameObject.SetActive(visible);
                if (!visible)
                    continue;

                img.rectTransform.anchoredPosition = inside ? pos : ClampToSquare(pos, rim);
                var c = marker.MarkerColor;
                c.a = inside ? 1f : 0.7f;
                img.color = c;
            }

            // Remove icons whose markers were disabled or destroyed (e.g. collected herbs).
            staleIcons.Clear();
            foreach (var pair in icons)
                if (!pair.Key || !pair.Key.isActiveAndEnabled)
                    staleIcons.Add(pair.Key);
            for (int i = 0; i < staleIcons.Count; i++)
            {
                if (icons[staleIcons[i]])
                    Destroy(icons[staleIcons[i]].gameObject);
                icons.Remove(staleIcons[i]);
            }
        }

        private static Vector2 ClampToSquare(Vector2 p, float limit)
        {
            float m = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
            return m <= limit || m < 0.0001f ? p : p * (limit / m);
        }

        // ---------- Map camera: no fog, no clouds ----------

        // Same map, moved to the middle of the screen, zoomed out and drawn at a higher resolution.
        private void SetFullMap(bool full)
        {
            fullMap = full;
            var corner = full ? new Vector2(0.5f, 0.5f) : new Vector2(1f, 0f);
            frameRect.anchorMin = frameRect.anchorMax = frameRect.pivot = corner;
            frameRect.anchoredPosition = full ? Vector2.zero : new Vector2(-cornerMargin.x, cornerMargin.y);
            frameRect.localScale = Vector3.one * (full ? FullMapScale : 1f);
            canvas.sortingOrder = full ? 45 : 19; // the big map covers the HUD but not the pause menu

            mapTexture.Release();
            mapTexture.width = mapTexture.height = full ? textureSize * 3 : textureSize;
            mapTexture.Create();
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam != mapCam)
                return;

            lodBiasBefore = QualitySettings.lodBias;
            QualitySettings.lodBias = lodBiasBefore * MapLodScale;
            fogWasOn = RenderSettings.fog;
            RenderSettings.fog = false;

            hiddenDuringMapRender.Clear();
            // Clouds are spawned at runtime, so look for them now and then, not every render.
            if (Time.unscaledTime >= nextCloudSearch)
            {
                cloudRoots = FindObjectsByType<CloudDrift>(FindObjectsSortMode.None);
                nextCloudSearch = Time.unscaledTime + 3f;
            }
            foreach (var clouds in cloudRoots)
                if (clouds)
                    foreach (var r in clouds.GetComponentsInChildren<Renderer>())
                        if (r.enabled)
                        {
                            r.enabled = false;
                            hiddenDuringMapRender.Add(r);
                        }
        }

        private void OnEndCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam != mapCam)
                return;

            RenderSettings.fog = fogWasOn;
            QualitySettings.lodBias = lodBiasBefore;
            for (int i = 0; i < hiddenDuringMapRender.Count; i++)
                if (hiddenDuringMapRender[i])
                    hiddenDuringMapRender[i].enabled = true;
            hiddenDuringMapRender.Clear();
        }

        private void BuildCamera()
        {
            mapTexture = new RenderTexture(textureSize, textureSize, 16, RenderTextureFormat.ARGB32)
            {
                name = "MiniMapTexture",
                antiAliasing = 1
            };
            mapTexture.Create();

            var camGo = new GameObject("MiniMapCamera");
            mapCam = camGo.AddComponent<Camera>();
            mapCam.orthographic = true;
            mapCam.orthographicSize = worldSpan * 0.5f;
            mapCam.nearClipPlane = 0.3f;
            mapCam.farClipPlane = cameraHeight + 60f;
            mapCam.clearFlags = CameraClearFlags.SolidColor;
            mapCam.backgroundColor = Parchment;
            mapCam.targetTexture = mapTexture;
            mapCam.cullingMask = ~(1 << LayerMask.NameToLayer("UI"));
            mapCam.depth = -10f;
            mapCam.allowHDR = false;
            mapCam.allowMSAA = false;
            mapCam.useOcclusionCulling = false;

            var urp = mapCam.GetUniversalAdditionalCameraData();
            urp.renderShadows = false;
            urp.renderPostProcessing = false;
            urp.antialiasing = AntialiasingMode.None;
            urp.requiresDepthTexture = false;
            urp.requiresColorTexture = false;
        }

        // ---------- UI ----------

        private void BuildUI()
        {
            var canvasGo = new GameObject("MiniMapCanvas");
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 19; // under the compass (20) and pause menu (50)

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.GetComponent<RectTransform>();

            // Wood frame, bottom-right.
            var frame = CreateUIObject("MiniMapFrame", root, new Vector2(mapSize + 12f, mapSize + 12f), new Vector2(-cornerMargin.x, cornerMargin.y));
            frame.anchorMin = frame.anchorMax = new Vector2(1f, 0f);
            frame.pivot = new Vector2(1f, 0f);
            frameRect = frame;
            var frameImg = frame.gameObject.AddComponent<Image>();
            frameImg.color = WoodDark;
            frameImg.raycastTarget = false;
            var frameOutline = frame.gameObject.AddComponent<Outline>();
            frameOutline.effectColor = BronzeTrim;
            frameOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // Map image (render texture) with a mask so icons stay inside.
            mapRect = CreateUIObject("MiniMap", frame, new Vector2(mapSize, mapSize), Vector2.zero);
            mapRect.gameObject.AddComponent<RectMask2D>();
            var raw = mapRect.gameObject.AddComponent<RawImage>();
            raw.texture = mapTexture;
            raw.raycastTarget = false;

            iconLayer = CreateUIObject("Icons", mapRect, new Vector2(mapSize, mapSize), Vector2.zero);

            // North label riding the rim.
            northMarker = CreateUIObject("North", mapRect, new Vector2(18f, 18f), Vector2.zero);
            var nBg = northMarker.gameObject.AddComponent<Image>();
            nBg.sprite = dotSprite;
            nBg.color = WoodDark;
            nBg.raycastTarget = false;
            var nTxtRect = CreateUIObject("N", northMarker, new Vector2(18f, 18f), Vector2.zero);
            var nTxt = nTxtRect.gameObject.AddComponent<Text>();
            nTxt.font = uiFont;
            nTxt.text = "N";
            nTxt.fontSize = 12;
            nTxt.fontStyle = FontStyle.Bold;
            nTxt.alignment = TextAnchor.MiddleCenter;
            nTxt.color = Parchment;
            nTxt.raycastTarget = false;

            // Player arrow, always centered, drawn above the marker icons.
            playerArrow = CreateUIObject("PlayerArrow", mapRect, new Vector2(playerArrowSize, playerArrowSize), Vector2.zero);
            var arrowImg = playerArrow.gameObject.AddComponent<Image>();
            arrowImg.sprite = arrowSprite;
            arrowImg.color = HeroCrimson;
            arrowImg.raycastTarget = false;
            var arrowOutline = playerArrow.gameObject.AddComponent<Outline>();
            arrowOutline.effectColor = Parchment;
            arrowOutline.effectDistance = new Vector2(1f, -1f);
        }

        private Image CreateIcon(MiniMapMarker marker)
        {
            bool diamond = marker.MarkerKind == MiniMapMarker.Kind.Bell;
            float size = marker.MarkerKind == MiniMapMarker.Kind.Well ? iconSize * 1.25f
                       : marker.MarkerKind == MiniMapMarker.Kind.Herb ? iconSize * 0.8f
                       : iconSize;

            var rect = CreateUIObject("Icon_" + marker.name, iconLayer, new Vector2(size, size), Vector2.zero);
            if (diamond)
                rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = diamond ? null : dotSprite;
            img.color = marker.MarkerColor;
            img.raycastTarget = false;
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = WoodDark;
            outline.effectDistance = new Vector2(1f, -1f);
            return img;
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

        // ---------- Procedural sprites (no texture assets needed) ----------

        private static Sprite MakeDotSprite(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float r = n * 0.5f;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    byte a = (byte)(Mathf.Clamp01(r - d) * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        private static Sprite MakeArrowSprite(int n)
        {
            // Arrowhead pointing up: tip at top-center, notch at the bottom.
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Vector2 tip = new Vector2(n * 0.5f, n - 1f);
            Vector2 left = new Vector2(2f, 1f);
            Vector2 right = new Vector2(n - 2f, 1f);
            Vector2 notch = new Vector2(n * 0.5f, n * 0.3f);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    bool inside = InTriangle(p, tip, left, notch) || InTriangle(p, tip, notch, right);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(inside ? 255 : 0));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0;
            bool pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        private static float Cross(Vector2 p, Vector2 a, Vector2 b) => (a.x - p.x) * (b.y - p.y) - (b.x - p.x) * (a.y - p.y);
    }
}
