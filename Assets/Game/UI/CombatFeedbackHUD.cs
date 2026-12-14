using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Floating enemy HP bars and damage numbers. Creates itself at startup (no scene setup needed),
    /// finds every Health in the scene, and listens to its Damaged event.
    /// Yellow numbers = damage you deal. Red numbers = damage you take.
    /// </summary>
    public class CombatFeedbackHUD : MonoBehaviour
    {
        [Header("HP bars")]
        public bool showHealthBars = true;
        public float barMaxDistance = 40f;
        public Vector2 barSize = new Vector2(90f, 9f);

        [Header("Damage numbers")]
        public bool showDamageNumbers = true;
        public float numberLifetime = 1.1f;
        public float numberRiseHeight = 1.4f;

        class Tracked
        {
            public Health health;
            public bool isPlayer;
            public bool hasOwnDummyBar;
            public HealthBarUI worldBar;
            public float height;
            public System.Action<float, Vector3> onDamaged;
        }

        struct Number
        {
            public Vector3 world;
            public float spawn;
            public int amount;
            public bool onPlayer;
            public float drift;
        }

        readonly Dictionary<Health, Tracked> tracked = new Dictionary<Health, Tracked>();
        readonly List<Number> numbers = new List<Number>();
        readonly List<Health> stale = new List<Health>();
        float nextScan;
        GUIStyle label;
        Camera cam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<CombatFeedbackHUD>()) return;
            var go = new GameObject("Combat Feedback HUD");
            DontDestroyOnLoad(go);
            go.AddComponent<CombatFeedbackHUD>();
        }

        void Update()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.5f;
            foreach (var h in FindObjectsByType<Health>())
                if (!tracked.ContainsKey(h)) Track(h);

            stale.Clear();
            foreach (var kv in tracked) if (!kv.Key) stale.Add(kv.Key);
            foreach (var h in stale) tracked.Remove(h);
        }

        void Track(Health h)
        {
            var t = new Tracked
            {
                health = h,
                isPlayer = h.GetComponent<PlayerCombat>() || h.GetComponent<ExplorerPlayer>(),
                hasOwnDummyBar = h.GetComponent<TrainingDummy>()
            };
            t.height = MeasureHeight(h.transform);
            t.onDamaged = (amount, from) => Spawn(t, amount);
            h.Damaged += t.onDamaged;
            tracked[h] = t;
        }

        static float MeasureHeight(Transform root)
        {
            bool any = false; var b = new Bounds();
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            float h = any ? b.max.y - root.position.y : 2f;
            return Mathf.Clamp(h, 0.8f, 8f) + 0.35f;
        }

        void Spawn(Tracked t, float amount)
        {
            if (!showDamageNumbers || !t.health) return;
            int shown = Mathf.Max(1, Mathf.CeilToInt(amount));
            numbers.Add(new Number
            {
                world = t.health.transform.position + Vector3.up * (t.height - 0.2f),
                spawn = Time.unscaledTime,
                amount = shown,
                onPlayer = t.isPlayer,
                drift = Random.Range(-0.6f, 0.6f),
            });
        }

        void OnDisable()
        {
            foreach (var kv in tracked) if (kv.Key) kv.Key.Damaged -= kv.Value.onDamaged;
            tracked.Clear();
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            cam = Camera.main;
            if (!cam) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { font = GameUIFont.Legacy, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, richText = false };
            }

            if (showHealthBars && Time.timeScale != 0f) DrawBars();
            if (showDamageNumbers) DrawNumbers();
        }

        void DrawBars()
        {
            foreach (var kv in tracked)
            {
                var t = kv.Value; var h = kv.Key;
                if (!h || !h.isActiveAndEnabled || t.isPlayer || t.hasOwnDummyBar || h.IsDead) continue;
                if (!t.worldBar) t.worldBar = h.GetComponentInChildren<HealthBarUI>();
                if (t.worldBar && t.worldBar.IsWorldBarFor(h)) continue;
                var world = h.transform.position + Vector3.up * t.height;
                if (!ToScreen(world, out var p)) continue;
                if ((world - cam.transform.position).sqrMagnitude > barMaxDistance * barMaxDistance) continue;

                var r = new Rect(p.x - barSize.x * 0.5f, p.y - barSize.y * 0.5f, barSize.x, barSize.y);
                Fill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0, 0, 0, 0.75f));
                Fill(r, new Color(0.25f, 0.05f, 0.05f, 0.95f));
                float n = Mathf.Clamp01(h.Normalized);
                Fill(new Rect(r.x, r.y, r.width * n, r.height), Color.Lerp(new Color(0.9f, 0.1f, 0.1f), new Color(0.2f, 0.9f, 0.25f), n));

                label.fontSize = 11;
                Outlined(new Rect(r.x, r.y - 16, r.width, 14), $"{Mathf.CeilToInt(h.Current)} / {Mathf.CeilToInt(h.maxHealth)}", Color.white);
            }
        }

        void DrawNumbers()
        {
            for (int i = numbers.Count - 1; i >= 0; i--)
            {
                var n = numbers[i];
                float age = (Time.unscaledTime - n.spawn) / numberLifetime;
                if (age >= 1f) { numbers.RemoveAt(i); continue; }

                var world = n.world + Vector3.up * (age * numberRiseHeight) + cam.transform.right * (n.drift * age);
                if (!ToScreen(world, out var p)) continue;

                var baseColor = n.onPlayer ? new Color(1f, 0.2f, 0.2f) : new Color(1f, 0.9f, 0.25f);
                baseColor.a = 1f - Mathf.Clamp01((age - 0.6f) / 0.4f);
                float pop = 1f + 0.5f * Mathf.Clamp01(1f - age * 6f);                 // quick "pop" on spawn
                label.fontSize = Mathf.RoundToInt(Mathf.Clamp(18f + n.amount * 0.5f, 18f, 34f) * pop);
                Outlined(new Rect(p.x - 60, p.y - 20, 120, 40), n.amount.ToString(), baseColor);
            }
        }

        bool ToScreen(Vector3 world, out Vector2 gui)
        {
            var s = cam.WorldToScreenPoint(world);
            gui = new Vector2(s.x, Screen.height - s.y);
            return s.z > 0.1f;
        }

        static void Fill(Rect r, Color c)
        {
            var prev = GUI.color; GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        void Outlined(Rect r, string text, Color color)
        {
            var prev = GUI.color;
            GUI.color = new Color(0, 0, 0, color.a);
            label.normal.textColor = Color.black;
            foreach (var o in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                GUI.Label(new Rect(r.x + o.x, r.y + o.y, r.width, r.height), text, label);
            label.normal.textColor = color;
            GUI.color = Color.white;
            GUI.Label(r, text, label);
            GUI.color = prev;
        }
    }
}
