using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CombatGods
{
    /// <summary>
    /// Drives a 12-minute automatic Day -> Golden Hour -> Sunset -> Dusk -> Night -> Dawn cycle:
    /// rotates the directional light (sun by day, moonlight by night), updates sky/cloud/fog/ambient
    /// colors, scales & flickers shrine/village point lights, and renders a matching top-left dial.
    /// Press T to preview the next time-of-day phase.
    /// </summary>
    public sealed class DayNightAtmosphere : MonoBehaviour
    {
        [Header("Cycle")]
        [SerializeField] private float cycleDurationSeconds = 720f;
        [Range(0f, 1f)]
        [SerializeField] private float startTimeOfDay = 0.45f; // Every run starts in daylight (10:48)
        [SerializeField] private bool autoAdvance = true;

        public bool AutoAdvance { get => autoAdvance; set => autoAdvance = value; }

        [Header("References (Auto-found if blank)")]
        [SerializeField] private Light directionalLight;
        [SerializeField] private Material skyMaterial;
        [SerializeField] private CloudDrift cloudDrift;

        [Header("UI")]
        [SerializeField] private bool showHUD = true;

        private struct KeyframePalette
        {
            public float t;
            public Color zenith, mid, horizon, ground;
            public Color sunColor, horizonGlowColor, fogColor;
            public Color ambSky, ambEq, ambGnd;
            public Color cloudLit, cloudShade, cloudRim;
            public float horizonGlow, fogDensity, sunIntensity, moonIntensity, starIntensity;
            public float pointLightScale;
        }

        private struct PointLightEntry
        {
            public Light light;
            public float baseIntensity;
            public float phase;
        }

        private static readonly Color WoodDark = new Color(0.28f, 0.17f, 0.10f, 0.96f);
        private static readonly Color BronzeTrim = new Color(0.76f, 0.56f, 0.25f, 0.95f);
        private static readonly Color Parchment = new Color(0.93f, 0.87f, 0.74f, 0.94f);
        private static readonly Color InkDark = new Color(0.20f, 0.12f, 0.08f, 1f);

        private static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        private static readonly int MidId = Shader.PropertyToID("_MidColor");
        private static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        private static readonly int GroundId = Shader.PropertyToID("_GroundColor");
        private static readonly int SunColId = Shader.PropertyToID("_SunColor");
        private static readonly int SunIntId = Shader.PropertyToID("_SunIntensity");
        private static readonly int SunDirId = Shader.PropertyToID("_SunDir");
        private static readonly int MoonDirId = Shader.PropertyToID("_MoonDir");
        private static readonly int MoonIntId = Shader.PropertyToID("_MoonIntensity");
        private static readonly int StarIntId = Shader.PropertyToID("_StarIntensity");
        private static readonly int GlowColId = Shader.PropertyToID("_HorizonGlowColor");
        private static readonly int GlowIntId = Shader.PropertyToID("_HorizonGlow");

        private static readonly int CloudBaseId = Shader.PropertyToID("_BaseColor");
        private static readonly int CloudShadeId = Shader.PropertyToID("_ShadeColor");
        private static readonly int CloudRimId = Shader.PropertyToID("_RimColor");
        private static readonly int CloudFogId = Shader.PropertyToID("_FogColor");

        private static readonly KeyframePalette[] Keyframes =
        {
            new KeyframePalette // 0.00 Midnight
            {
                t = 0.00f,
                zenith = new Color(0.05f, 0.08f, 0.19f), mid = new Color(0.09f, 0.15f, 0.30f),
                horizon = new Color(0.15f, 0.22f, 0.36f), ground = new Color(0.08f, 0.10f, 0.15f),
                sunColor = new Color(1.00f, 0.65f, 0.36f), horizonGlowColor = new Color(0.45f, 0.30f, 0.45f),
                fogColor = new Color(0.13f, 0.18f, 0.29f),
                ambSky = new Color(0.24f, 0.30f, 0.46f), ambEq = new Color(0.18f, 0.22f, 0.31f), ambGnd = new Color(0.11f, 0.13f, 0.18f),
                cloudLit = new Color(0.40f, 0.50f, 0.68f), cloudShade = new Color(0.17f, 0.22f, 0.36f), cloudRim = new Color(0.58f, 0.74f, 0.96f),
                horizonGlow = 0.05f, fogDensity = 0.0085f, sunIntensity = 0.0f, moonIntensity = 1.05f, starIntensity = 1.0f, pointLightScale = 1.65f
            },
            new KeyframePalette // 0.24 Dawn
            {
                t = 0.24f,
                zenith = new Color(0.24f, 0.35f, 0.60f), mid = new Color(0.70f, 0.54f, 0.60f),
                horizon = new Color(0.98f, 0.74f, 0.55f), ground = new Color(0.32f, 0.31f, 0.30f),
                sunColor = new Color(1.00f, 0.80f, 0.54f), horizonGlowColor = new Color(1.00f, 0.60f, 0.38f),
                fogColor = new Color(0.76f, 0.65f, 0.62f),
                ambSky = new Color(0.56f, 0.54f, 0.66f), ambEq = new Color(0.54f, 0.45f, 0.43f), ambGnd = new Color(0.27f, 0.24f, 0.22f),
                cloudLit = new Color(1.00f, 0.85f, 0.74f), cloudShade = new Color(0.54f, 0.49f, 0.66f), cloudRim = new Color(1.00f, 0.72f, 0.44f),
                horizonGlow = 0.65f, fogDensity = 0.0078f, sunIntensity = 0.85f, moonIntensity = 0.22f, starIntensity = 0.12f, pointLightScale = 0.95f
            },
            new KeyframePalette // 0.50 Day (original crisp Mossgate look)
            {
                t = 0.50f,
                zenith = new Color(0.27f, 0.56f, 0.85f), mid = new Color(0.58f, 0.80f, 0.93f),
                horizon = new Color(0.94f, 0.90f, 0.78f), ground = new Color(0.48f, 0.57f, 0.52f),
                sunColor = new Color(1.00f, 0.93f, 0.76f), horizonGlowColor = new Color(1.00f, 0.92f, 0.75f),
                fogColor = new Color(0.75f, 0.83f, 0.80f),
                ambSky = new Color(0.69f, 0.76f, 0.78f), ambEq = new Color(0.54f, 0.62f, 0.50f), ambGnd = new Color(0.33f, 0.37f, 0.32f),
                cloudLit = new Color(0.99f, 0.98f, 0.95f), cloudShade = new Color(0.70f, 0.78f, 0.88f), cloudRim = new Color(1.00f, 0.96f, 0.86f),
                horizonGlow = 0.08f, fogDensity = 0.0072f, sunIntensity = 1.25f, moonIntensity = 0.0f, starIntensity = 0.0f, pointLightScale = 0.50f
            },
            new KeyframePalette // 0.69 Golden Hour
            {
                t = 0.69f,
                zenith = new Color(0.22f, 0.42f, 0.74f), mid = new Color(0.86f, 0.66f, 0.54f),
                horizon = new Color(1.00f, 0.75f, 0.44f), ground = new Color(0.44f, 0.38f, 0.32f),
                sunColor = new Color(1.00f, 0.80f, 0.44f), horizonGlowColor = new Color(1.00f, 0.56f, 0.22f),
                fogColor = new Color(0.82f, 0.66f, 0.52f),
                ambSky = new Color(0.66f, 0.58f, 0.56f), ambEq = new Color(0.60f, 0.47f, 0.36f), ambGnd = new Color(0.32f, 0.25f, 0.20f),
                cloudLit = new Color(1.00f, 0.86f, 0.66f), cloudShade = new Color(0.56f, 0.48f, 0.64f), cloudRim = new Color(1.00f, 0.68f, 0.28f),
                horizonGlow = 0.72f, fogDensity = 0.0076f, sunIntensity = 1.25f, moonIntensity = 0.0f, starIntensity = 0.0f, pointLightScale = 1.15f
            },
            new KeyframePalette // 0.735 Sunset (sun kissing northwest peaks)
            {
                t = 0.735f,
                zenith = new Color(0.16f, 0.21f, 0.45f), mid = new Color(0.80f, 0.41f, 0.43f),
                horizon = new Color(1.00f, 0.55f, 0.26f), ground = new Color(0.30f, 0.22f, 0.22f),
                sunColor = new Color(1.00f, 0.58f, 0.24f), horizonGlowColor = new Color(1.00f, 0.42f, 0.14f),
                fogColor = new Color(0.68f, 0.45f, 0.40f),
                ambSky = new Color(0.48f, 0.36f, 0.48f), ambEq = new Color(0.50f, 0.33f, 0.30f), ambGnd = new Color(0.24f, 0.17f, 0.17f),
                cloudLit = new Color(1.00f, 0.68f, 0.44f), cloudShade = new Color(0.38f, 0.28f, 0.46f), cloudRim = new Color(1.00f, 0.50f, 0.18f),
                horizonGlow = 1.00f, fogDensity = 0.0082f, sunIntensity = 1.15f, moonIntensity = 0.35f, starIntensity = 0.15f, pointLightScale = 1.45f
            },
            new KeyframePalette // 0.81 Dusk
            {
                t = 0.81f,
                zenith = new Color(0.08f, 0.12f, 0.28f), mid = new Color(0.26f, 0.21f, 0.42f),
                horizon = new Color(0.54f, 0.32f, 0.36f), ground = new Color(0.14f, 0.13f, 0.18f),
                sunColor = new Color(1.00f, 0.45f, 0.20f), horizonGlowColor = new Color(0.82f, 0.34f, 0.22f),
                fogColor = new Color(0.26f, 0.22f, 0.33f),
                ambSky = new Color(0.30f, 0.30f, 0.46f), ambEq = new Color(0.26f, 0.23f, 0.32f), ambGnd = new Color(0.14f, 0.13f, 0.18f),
                cloudLit = new Color(0.56f, 0.46f, 0.64f), cloudShade = new Color(0.22f, 0.22f, 0.36f), cloudRim = new Color(0.84f, 0.52f, 0.48f),
                horizonGlow = 0.38f, fogDensity = 0.0085f, sunIntensity = 0.25f, moonIntensity = 0.82f, starIntensity = 0.62f, pointLightScale = 1.60f
            },
            new KeyframePalette // 1.00 Midnight (wraps seamlessly)
            {
                t = 1.00f,
                zenith = new Color(0.05f, 0.08f, 0.19f), mid = new Color(0.09f, 0.15f, 0.30f),
                horizon = new Color(0.15f, 0.22f, 0.36f), ground = new Color(0.08f, 0.10f, 0.15f),
                sunColor = new Color(1.00f, 0.65f, 0.36f), horizonGlowColor = new Color(0.45f, 0.30f, 0.45f),
                fogColor = new Color(0.13f, 0.18f, 0.29f),
                ambSky = new Color(0.24f, 0.30f, 0.46f), ambEq = new Color(0.18f, 0.22f, 0.31f), ambGnd = new Color(0.11f, 0.13f, 0.18f),
                cloudLit = new Color(0.40f, 0.50f, 0.68f), cloudShade = new Color(0.17f, 0.22f, 0.36f), cloudRim = new Color(0.58f, 0.74f, 0.96f),
                horizonGlow = 0.05f, fogDensity = 0.0085f, sunIntensity = 0.0f, moonIntensity = 1.05f, starIntensity = 1.0f, pointLightScale = 1.65f
            }
        };

        private static readonly float[] PreviewStops = { 0.69f, 0.735f, 0.81f, 0.96f, 0.24f, 0.50f };

        private readonly List<PointLightEntry> pointLights = new List<PointLightEntry>();
        // Each light's intensity from before the cycle first scaled it.
        private readonly Dictionary<Light, float> originalIntensities = new Dictionary<Light, float>();
        private Material runtimeSkyMat;
        private InputAction skipPhaseAction;
        private float timeOfDay;

        // UI references
        private Image dialBgImg;
        private RectTransform dialOrbitalArm;
        private Image sunIconImg;
        private Image moonIconImg;
        private Text phaseLabelText;
        private Text clockLabelText;
        private int shownMinute = -1;

        public float TimeOfDay => timeOfDay;

        private void Awake()
        {
            timeOfDay = Mathf.Repeat(startTimeOfDay, 1f);
            skipPhaseAction = new InputAction("NextTimePhase", InputActionType.Button);
            skipPhaseAction.AddCompositeBinding("ButtonWithOneModifier").With("Modifier", "<Keyboard>/shift").With("Button", "<Keyboard>/t");

            if (!directionalLight)
            {
                foreach (var l in FindObjectsByType<Light>())
                {
                    if (l.type == LightType.Directional && l.isActiveAndEnabled)
                    {
                        directionalLight = l;
                        break;
                    }
                }
            }

            if (!cloudDrift)
                cloudDrift = FindAnyObjectByType<CloudDrift>();

            var sourceSky = skyMaterial ? skyMaterial : RenderSettings.skybox;
            if (sourceSky)
            {
                runtimeSkyMat = new Material(sourceSky);
                RenderSettings.skybox = runtimeSkyMat;
            }

            if (showHUD)
                BuildHUD();
        }

        private void OnEnable()
        {
            skipPhaseAction.Enable();
            SceneManager.sceneLoaded += OnSceneLoaded;
            RefreshPointLights();
            ApplyAtmosphere(timeOfDay);
        }

        private void OnDisable()
        {
            skipPhaseAction.Disable();
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnDestroy()
        {
            skipPhaseAction?.Dispose();
            if (runtimeSkyMat) Destroy(runtimeSkyMat);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => RefreshPointLights();

        public void SetTimeOfDay(float normalizedTime)
        {
            timeOfDay = Mathf.Repeat(normalizedTime, 1f);
            ApplyAtmosphere(timeOfDay);
        }

        public void JumpToNextPhase()
        {
            // Find the next preview stop strictly ahead of current timeOfDay
            float best = PreviewStops[0];
            float bestDelta = 2f;
            for (int i = 0; i < PreviewStops.Length; i++)
            {
                float d = Mathf.Repeat(PreviewStops[i] - timeOfDay, 1f);
                if (d > 0.015f && d < bestDelta)
                {
                    bestDelta = d;
                    best = PreviewStops[i];
                }
            }
            SetTimeOfDay(best);
        }

        private void Update()
        {
            if (skipPhaseAction.WasPressedThisFrame() && Time.timeScale > 0f)
                JumpToNextPhase();

            if (autoAdvance && cycleDurationSeconds > 0.01f)
                timeOfDay = Mathf.Repeat(timeOfDay + Time.deltaTime / cycleDurationSeconds, 1f);

            ApplyAtmosphere(timeOfDay);
        }

        private void RefreshPointLights()
        {
            pointLights.Clear();
            int idx = 0;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            {
                if (l.type != LightType.Point) continue;
                // This runs again after every scene load. A light seen before already holds a
                // scaled value, so only a new light's intensity may be taken as its original.
                if (!originalIntensities.TryGetValue(l, out float original))
                {
                    original = l.intensity;
                    originalIntensities.Add(l, original);
                }
                pointLights.Add(new PointLightEntry
                {
                    light = l,
                    baseIntensity = original,
                    phase = idx++ * 1.37f
                });
            }
        }

        private void ApplyAtmosphere(float t)
        {
            KeyframePalette p = EvaluatePalette(t);

            // Sun arc: rises at 0.25 (East), peaks at 0.50 (South-high), sets in North-West around 0.74-0.75
            float sunAngle = (t - 0.25f) * 360f;
            float sunElevRad = Mathf.Sin(sunAngle * Mathf.Deg2Rad) * 52f * Mathf.Deg2Rad;
            float sunAzimRad = (125f + (t - 0.25f) * 360f) * Mathf.Deg2Rad;
            Vector3 sunDir = new Vector3(
                Mathf.Cos(sunElevRad) * Mathf.Sin(sunAzimRad),
                Mathf.Sin(sunElevRad),
                Mathf.Cos(sunElevRad) * Mathf.Cos(sunAzimRad)
            ).normalized;
            Vector3 moonDir = (-sunDir).normalized;

            if (directionalLight)
            {
                // By day/sunset, light shines from the sun; at night, from the moon (clamped >= 18 deg so shadows stay clean)
                float sunFactor = Mathf.InverseLerp(-0.04f, 0.14f, sunDir.y);
                Vector3 activeLightDir = sunDir.y > 0.03f
                    ? sunDir
                    : new Vector3(moonDir.x, Mathf.Max(0.32f, moonDir.y), moonDir.z).normalized;

                directionalLight.transform.rotation = Quaternion.LookRotation(-activeLightDir, Vector3.up);

                Color daySunCol = Color.Lerp(new Color(1.00f, 0.56f, 0.26f), new Color(1.00f, 0.93f, 0.79f), Mathf.InverseLerp(0.06f, 0.45f, sunDir.y));
                Color nightMoonCol = new Color(0.58f, 0.70f, 0.95f);
                directionalLight.color = Color.Lerp(nightMoonCol, daySunCol, sunFactor);

                float dayInt = Mathf.Lerp(0.88f, 1.26f, Mathf.InverseLerp(0.05f, 0.45f, sunDir.y));
                directionalLight.intensity = Mathf.Lerp(0.44f, dayInt, sunFactor);
                directionalLight.shadowStrength = Mathf.Lerp(0.55f, 0.92f, sunFactor);
            }

            if (runtimeSkyMat)
            {
                runtimeSkyMat.SetColor(ZenithId, p.zenith);
                runtimeSkyMat.SetColor(MidId, p.mid);
                runtimeSkyMat.SetColor(HorizonId, p.horizon);
                runtimeSkyMat.SetColor(GroundId, p.ground);
                runtimeSkyMat.SetColor(SunColId, p.sunColor);
                runtimeSkyMat.SetFloat(SunIntId, p.sunIntensity);
                runtimeSkyMat.SetVector(SunDirId, new Vector4(sunDir.x, sunDir.y, sunDir.z, 1f));
                runtimeSkyMat.SetVector(MoonDirId, new Vector4(moonDir.x, moonDir.y, moonDir.z, 1f));
                runtimeSkyMat.SetFloat(MoonIntId, p.moonIntensity);
                runtimeSkyMat.SetFloat(StarIntId, p.starIntensity);
                runtimeSkyMat.SetColor(GlowColId, p.horizonGlowColor);
                runtimeSkyMat.SetFloat(GlowIntId, p.horizonGlow);
            }

            if (cloudDrift && cloudDrift.CloudMaterial)
            {
                var cm = cloudDrift.CloudMaterial;
                cm.SetColor(CloudBaseId, p.cloudLit);
                cm.SetColor(CloudShadeId, p.cloudShade);
                cm.SetColor(CloudRimId, p.cloudRim);
                cm.SetColor(CloudFogId, p.fogColor);
                cm.SetVector(SunDirId, new Vector4(sunDir.x, sunDir.y, sunDir.z, 1f));
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = p.fogColor;
            RenderSettings.fogDensity = p.fogDensity;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.ambSky;
            RenderSettings.ambientEquatorColor = p.ambEq;
            RenderSettings.ambientGroundColor = p.ambGnd;

            float now = Time.time;
            for (int i = 0; i < pointLights.Count; i++)
            {
                var entry = pointLights[i];
                if (!entry.light) continue;
                float flicker = 1f + 0.08f * Mathf.Sin(now * 6.5f + entry.phase) + 0.04f * Mathf.Cos(now * 11.2f + entry.phase * 1.7f);
                entry.light.intensity = entry.baseIntensity * p.pointLightScale * flicker;
            }

            UpdateHUD(t, p);
        }

        private static KeyframePalette EvaluatePalette(float t)
        {
            for (int i = 0; i < Keyframes.Length - 1; i++)
            {
                if (t <= Keyframes[i + 1].t)
                {
                    float u = Mathf.InverseLerp(Keyframes[i].t, Keyframes[i + 1].t, t);
                    u = u * u * (3f - 2f * u); // smoothstep blend between phases
                    return LerpPalette(Keyframes[i], Keyframes[i + 1], u);
                }
            }
            return Keyframes[Keyframes.Length - 1];
        }

        private static KeyframePalette LerpPalette(KeyframePalette a, KeyframePalette b, float u)
        {
            return new KeyframePalette
            {
                t = Mathf.Lerp(a.t, b.t, u),
                zenith = Color.Lerp(a.zenith, b.zenith, u),
                mid = Color.Lerp(a.mid, b.mid, u),
                horizon = Color.Lerp(a.horizon, b.horizon, u),
                ground = Color.Lerp(a.ground, b.ground, u),
                sunColor = Color.Lerp(a.sunColor, b.sunColor, u),
                horizonGlowColor = Color.Lerp(a.horizonGlowColor, b.horizonGlowColor, u),
                fogColor = Color.Lerp(a.fogColor, b.fogColor, u),
                ambSky = Color.Lerp(a.ambSky, b.ambSky, u),
                ambEq = Color.Lerp(a.ambEq, b.ambEq, u),
                ambGnd = Color.Lerp(a.ambGnd, b.ambGnd, u),
                cloudLit = Color.Lerp(a.cloudLit, b.cloudLit, u),
                cloudShade = Color.Lerp(a.cloudShade, b.cloudShade, u),
                cloudRim = Color.Lerp(a.cloudRim, b.cloudRim, u),
                horizonGlow = Mathf.Lerp(a.horizonGlow, b.horizonGlow, u),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, u),
                sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, u),
                moonIntensity = Mathf.Lerp(a.moonIntensity, b.moonIntensity, u),
                starIntensity = Mathf.Lerp(a.starIntensity, b.starIntensity, u),
                pointLightScale = Mathf.Lerp(a.pointLightScale, b.pointLightScale, u)
            };
        }

        private void UpdateHUD(float t, KeyframePalette p)
        {
            if (!phaseLabelText) return;

            string phase;
            if (t < 0.19f || t >= 0.85f) phase = "Night";
            else if (t < 0.30f) phase = "Dawn";
            else if (t < 0.64f) phase = "Day";
            else if (t < 0.715f) phase = "Golden Hour";
            else if (t < 0.78f) phase = "Sunset";
            else phase = "Dusk";

            int totalMinutes = Mathf.FloorToInt(t * 24f * 60f) % (24 * 60);
            int hh = totalMinutes / 60;
            int mm = totalMinutes % 60;

            phaseLabelText.text = phase;
            if (totalMinutes != shownMinute) // build the clock string only when the minute changes
            {
                shownMinute = totalMinutes;
                clockLabelText.text = hh.ToString("00") + ":" + mm.ToString("00") + "   [Shift+T]";
            }

            if (dialBgImg)
                dialBgImg.color = Color.Lerp(p.zenith, p.horizon, 0.45f);

            if (dialOrbitalArm)
            {
                // Rotate dial arm so Sun sits at top at noon (t=0.5) and Moon at top at midnight (t=0)
                dialOrbitalArm.localRotation = Quaternion.Euler(0f, 0f, (t - 0.5f) * 360f);
            }
            if (sunIconImg)
                sunIconImg.color = Color.Lerp(new Color(1f, 0.55f, 0.22f), new Color(1f, 0.90f, 0.45f), Mathf.Clamp01(p.sunIntensity));
            if (moonIconImg)
                moonIconImg.color = new Color(0.86f, 0.92f, 1.0f, Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(p.moonIntensity)));
        }

        private void BuildHUD()
        {
            var uiFont = GameUIFont.Legacy;

            var canvasGo = new GameObject("TimeOfDayCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Top-left oak wood frame mirroring top-right Pause button & center Compass
            var frame = CreateRect("TimeFrame", canvasGo.GetComponent<RectTransform>(), new Vector2(198f, 52f), new Vector2(24f, -18f));
            frame.anchorMin = new Vector2(0f, 1f);
            frame.anchorMax = new Vector2(0f, 1f);
            frame.pivot = new Vector2(0f, 1f);
            var frameImg = frame.gameObject.AddComponent<Image>();
            frameImg.color = WoodDark;
            frameImg.raycastTarget = false;
            var frameOut = frame.gameObject.AddComponent<Outline>();
            frameOut.effectColor = BronzeTrim;
            frameOut.effectDistance = new Vector2(1.5f, -1.5f);

            var card = CreateRect("TimeParchment", frame, new Vector2(188f, 42f), Vector2.zero);
            var cardImg = card.gameObject.AddComponent<Image>();
            cardImg.color = Parchment;
            cardImg.raycastTarget = false;
            var cardOut = card.gameObject.AddComponent<Outline>();
            cardOut.effectColor = new Color(0.55f, 0.39f, 0.20f, 0.65f);
            cardOut.effectDistance = new Vector2(1f, -1f);

            // Mini sky dial window on left of card
            var dialMask = CreateRect("SkyDial", card, new Vector2(32f, 32f), new Vector2(-70f, 0f));
            dialBgImg = dialMask.gameObject.AddComponent<Image>();
            dialBgImg.color = new Color(0.27f, 0.56f, 0.85f, 1f);
            dialBgImg.raycastTarget = false;
            dialMask.gameObject.AddComponent<RectMask2D>();
            var dialOut = dialMask.gameObject.AddComponent<Outline>();
            dialOut.effectColor = WoodDark;
            dialOut.effectDistance = new Vector2(1f, -1f);

            // Horizon line across lower half of the dial
            var horizonBand = CreateRect("DialHorizon", dialMask, new Vector2(34f, 10f), new Vector2(0f, -11f));
            var hImg = horizonBand.gameObject.AddComponent<Image>();
            hImg.color = new Color(0.24f, 0.16f, 0.10f, 0.85f);
            hImg.raycastTarget = false;

            // Rotating Sun / Moon arm inside dial
            dialOrbitalArm = CreateRect("OrbitalArm", dialMask, new Vector2(26f, 26f), new Vector2(0f, -4f));
            var sunRect = CreateRect("SunPip", dialOrbitalArm, new Vector2(10f, 10f), new Vector2(0f, 10f));
            sunRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            sunIconImg = sunRect.gameObject.AddComponent<Image>();
            sunIconImg.color = new Color(1f, 0.86f, 0.42f, 1f);
            sunIconImg.raycastTarget = false;

            var moonRect = CreateRect("MoonPip", dialOrbitalArm, new Vector2(8f, 8f), new Vector2(0f, -10f));
            moonRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            moonIconImg = moonRect.gameObject.AddComponent<Image>();
            moonIconImg.color = new Color(0.86f, 0.92f, 1f, 1f);
            moonIconImg.raycastTarget = false;

            // Phase title & clock
            var phaseRect = CreateRect("PhaseText", card, new Vector2(130f, 22f), new Vector2(18f, 8f));
            phaseLabelText = phaseRect.gameObject.AddComponent<Text>();
            phaseLabelText.font = uiFont;
            phaseLabelText.fontSize = 15;
            phaseLabelText.fontStyle = FontStyle.Bold;
            phaseLabelText.alignment = TextAnchor.MiddleLeft;
            phaseLabelText.color = InkDark;
            phaseLabelText.raycastTarget = false;

            var clockRect = CreateRect("ClockText", card, new Vector2(130f, 16f), new Vector2(18f, -9f));
            clockLabelText = clockRect.gameObject.AddComponent<Text>();
            clockLabelText.font = uiFont;
            clockLabelText.fontSize = 11;
            clockLabelText.alignment = TextAnchor.MiddleLeft;
            clockLabelText.color = new Color(0.35f, 0.24f, 0.16f, 0.9f);
            clockLabelText.raycastTarget = false;
        }

        private static RectTransform CreateRect(string name, RectTransform parent, Vector2 size, Vector2 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }
    }
}
