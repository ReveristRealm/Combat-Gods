using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Stationary practice target. Enemy dummy (red): a target for the player's attack (to be added later).
    /// Player dummy (blue): enemies notice it and attack it, ahead of the real player.
    /// Shows its health overhead and restores itself shortly after being knocked down.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class TrainingDummy : MonoBehaviour
    {
        public static readonly List<TrainingDummy> All = new List<TrainingDummy>();

        public bool isPlayerDummy;
        public float restoreDelay = 2f;
        public Health Health { get; private set; }

        Transform body;
        Renderer[] renderers;
        Material material;
        Color baseColor;
        float hitTimer;

        public static TrainingDummy Spawn(bool playerDummy, Vector3 position, Quaternion rotation)
        {
            var root = new GameObject(playerDummy ? "Player Dummy" : "Enemy Dummy");
            root.transform.SetPositionAndRotation(position, rotation);
            var collider = root.AddComponent<CapsuleCollider>();
            collider.radius = 0.4f; collider.height = 1.6f; collider.center = new Vector3(0, 0.8f, 0);
            var health = root.AddComponent<Health>();
            health.maxHealth = 100; health.ResetHealth();
            var dummy = root.AddComponent<TrainingDummy>();
            dummy.isPlayerDummy = playerDummy;
            dummy.Build();
            return dummy;
        }

        void Awake() { Health = GetComponent<Health>(); }
        void OnEnable() { All.Add(this); Health.Damaged += OnDamaged; Health.Died += OnDied; }
        void OnDisable() { All.Remove(this); Health.Damaged -= OnDamaged; Health.Died -= OnDied; }
        void OnDestroy() { if (material) Destroy(material); }

        // Simple post-and-head figure made from primitives, so no extra assets are needed.
        void Build()
        {
            baseColor = isPlayerDummy ? new Color(0.15f, 0.45f, 0.95f) : new Color(0.85f, 0.16f, 0.12f);
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", baseColor);

            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            Part(PrimitiveType.Cylinder, new Vector3(0, 0.25f, 0), new Vector3(0.15f, 0.25f, 0.15f));
            Part(PrimitiveType.Capsule, new Vector3(0, 0.82f, 0), new Vector3(0.55f, 0.4f, 0.45f));
            Part(PrimitiveType.Cube, new Vector3(0, 0.95f, 0), new Vector3(1.05f, 0.12f, 0.12f));
            Part(PrimitiveType.Sphere, new Vector3(0, 1.42f, 0), Vector3.one * 0.4f);
            renderers = GetComponentsInChildren<Renderer>();
        }

        void Part(PrimitiveType type, Vector3 position, Vector3 scale)
        {
            var part = GameObject.CreatePrimitive(type);
            var c = part.GetComponent<Collider>(); c.enabled = false; Destroy(c); // the root capsule is the only collider
            part.transform.SetParent(body, false);
            part.transform.localPosition = position; part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        void OnDamaged(float amount, Vector3 from) { hitTimer = 0.25f; }
        void OnDied() { StartCoroutine(Restore()); }

        IEnumerator Restore()
        {
            yield return new WaitForSeconds(restoreDelay);
            Health.ResetHealth();
        }

        void Update()
        {
            if (!body) return;
            hitTimer = Mathf.Max(0, hitTimer - Time.deltaTime);
            material.SetColor("_BaseColor", hitTimer > 0 ? Color.white : baseColor); // flash when hit
            float tilt = Health.IsDead ? 80f : Mathf.Sin(hitTimer * 60f) * 12f * (hitTimer * 4f);
            body.localRotation = Quaternion.Euler(-tilt, 0, 0); // wobble, or fall over when "dead"
        }

        GUIStyle barLabel;

        void OnGUI()
        {
            var cam = Camera.main;
            if (!cam || !Health || Health.IsDead || Time.timeScale == 0f) return;
            var screen = cam.WorldToScreenPoint(transform.position + Vector3.up * 1.9f);
            if (screen.z <= 0 || screen.z > 30) return;

            float x = screen.x - 50, y = Screen.height - screen.y;
            var old = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.7f);
            GUI.DrawTexture(new Rect(x, y, 100, 10), Texture2D.whiteTexture);
            GUI.color = isPlayerDummy ? new Color(0.3f, 0.7f, 1f) : new Color(1f, 0.3f, 0.25f);
            GUI.DrawTexture(new Rect(x + 1, y + 1, 98 * Health.Normalized, 8), Texture2D.whiteTexture);
            GUI.color = Color.white;
            barLabel ??= new GUIStyle(GUI.skin.label) { font = GameUIFont.Legacy, fontStyle = FontStyle.Bold };
            GUI.Label(new Rect(x - 20, y - 20, 160, 20), $"{name}  {Mathf.CeilToInt(Health.Current)}", barLabel);
            GUI.color = old;
        }
    }
}
