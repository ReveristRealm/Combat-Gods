using System;
using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Herb Run: press E at the healing well to start. Nearby herbs glow bright for a short time;
    /// gather enough of them before the timer runs out. While the run lasts, the normal herb
    /// pickups are hidden and replaced by bright run herbs that count whether or not you are hurt.
    /// Winning fully heals the player and records a best time.
    /// </summary>
    public sealed class HerbRun : MiniGameZone
    {
        [Header("Herb Run")]
        [Tooltip("Herbs within this distance of the well take part.")]
        [SerializeField] private float searchRadius = 45f;
        [SerializeField] private int herbsToGather = 8;
        [SerializeField] private float seconds = 90f;
        [SerializeField] private float gatherRadius = 1.3f;
        [SerializeField] private Color glowColor = new Color(0.55f, 1f, 0.45f);

        /// <summary>Best finishing time this play session, or 0 if never finished.</summary>
        public static float BestTime { get; private set; }
        /// <summary>Fires when a run is won, with the time taken.</summary>
        public static event Action<float> Won;

        readonly List<GameObject> hidden = new List<GameObject>();
        readonly List<GameObject> tokens = new List<GameObject>();
        const string HerbTypeName = "HerbPickup";
        float timeLeft;
        int gathered, goal;

        public override string IdlePrompt => "Press  E  to start the Herb Run";
        public override string Description => "Gather the glowing herbs nearby before the timer runs out. Winning fully heals you.";
        public override string StatusText => $"Herbs  {gathered} / {goal}        {Mathf.CeilToInt(timeLeft)} s";
        protected override bool LocksPlayer => false;

        protected override void Awake()
        {
            base.Awake();
            MiniGameHUD.Ensure();
        }

        protected override void OnBegin()
        {
            gathered = 0;
            timeLeft = seconds;
            // Herbs come from feat/village-healing (HerbPickup). They are found by type name so this
            // branch builds on its own; with no herbs loaded the run simply doesn't start.
            foreach (MonoBehaviour herb in FindObjectsByType<MonoBehaviour>())
            {
                if (!herb || herb.GetType().Name != HerbTypeName || !herb.isActiveAndEnabled) continue;
                if ((herb.transform.position - transform.position).sqrMagnitude > searchRadius * searchRadius) continue;
                hidden.Add(herb.gameObject);
                tokens.Add(MakeToken(herb.gameObject));
                herb.gameObject.SetActive(false);
            }
            goal = Mathf.Min(herbsToGather, tokens.Count);
            if (goal == 0)
            {
                ResultText = "No herbs grow near this well.";
                Finish(false);
            }
        }

        protected override void Tick()
        {
            timeLeft -= Time.deltaTime;
            Vector3 p = Player.transform.position;
            for (int i = tokens.Count - 1; i >= 0; i--)
            {
                GameObject t = tokens[i];
                if (!t) { tokens.RemoveAt(i); continue; }
                t.transform.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
                Vector3 d = t.transform.position - p;
                d.y *= 0.5f;
                if (d.sqrMagnitude <= gatherRadius * gatherRadius)
                {
                    Destroy(t);
                    tokens.RemoveAt(i);
                    gathered++;
                }
            }

            if (gathered >= goal)
            {
                float taken = seconds - timeLeft;
                if (BestTime <= 0f || taken < BestTime) BestTime = taken;
                Health health = Player.GetComponent<Health>();
                if (health) health.Heal(health.maxHealth);
                ResultText = $"Herb Run done in {taken:0.0} s!  Best {BestTime:0.0} s.  Fully healed.";
                Won?.Invoke(taken);
                Finish(true);
            }
            else if (timeLeft <= 0f)
            {
                ResultText = $"Time's up: {gathered} of {goal} herbs. Try again at the well.";
                Finish(false);
            }
        }

        protected override void OnFinish(bool success)
        {
            foreach (GameObject t in tokens) if (t) Destroy(t);
            tokens.Clear();
            foreach (GameObject h in hidden) if (h) h.SetActive(true);
            hidden.Clear();
            if (!success && string.IsNullOrEmpty(ResultText)) ResultText = "Herb Run stopped.";
        }

        GameObject MakeToken(GameObject herb)
        {
            // A copy of the herb's own look, without its pickup or trigger, made brighter.
            GameObject token = Instantiate(herb, herb.transform.position, herb.transform.rotation);
            token.name = "Run Herb";
            foreach (MonoBehaviour p in token.GetComponentsInChildren<MonoBehaviour>(true))
                if (p.GetType().Name == HerbTypeName) Destroy(p);
            foreach (Collider c in token.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            token.SetActive(true);
            foreach (Transform child in token.GetComponentsInChildren<Transform>(true)) child.gameObject.SetActive(true);
            token.transform.localScale = herb.transform.lossyScale * 1.25f;

            var light = new GameObject("Run Glow").AddComponent<Light>();
            light.transform.SetParent(token.transform, false);
            light.transform.localPosition = Vector3.up * 0.6f;
            light.type = LightType.Point;
            light.color = glowColor;
            light.range = 4f;
            light.intensity = 3f;
            return token;
        }
    }
}
