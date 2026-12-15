using System;
using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Stag Trial: press E at the trial post. Wooden targets rise out of the grass at the slots
    /// around it; break as many as you can with the sword before time runs out. Gold targets
    /// are worth 3. Targets use Breakable (feat/breakables-birds), which reads the sword swing
    /// itself, so PlayerCombat needs no change.
    /// </summary>
    public sealed class StagTrial : MiniGameZone
    {
        [Header("Stag Trial")]
        [Tooltip("Where targets can rise. Children of this object are used if left empty.")]
        [SerializeField] private Transform[] slots = new Transform[0];
        [SerializeField] private Breakable targetPrefab;
        [SerializeField] private Color goldColor = new Color(1f, 0.8f, 0.25f);
        [Range(0f, 1f)] [SerializeField] private float goldChance = 0.15f;
        [SerializeField] private float seconds = 45f;
        [SerializeField] private float spawnEvery = 1.1f;
        [SerializeField] private float targetLifetime = 3.2f;
        [SerializeField] private float riseHeight = 1.2f;
        [SerializeField] private int bronze = 6, silver = 12, gold = 18;

        public static int BestScore { get; private set; }
        public static event Action<int> Finished;

        sealed class Live
        {
            public Breakable target;
            public int slot, points;
            public float bornAt;
            public Vector3 down, up;
        }

        readonly List<Live> live = new List<Live>();
        float timeLeft, nextSpawn;
        int score;

        public override string IdlePrompt => "Press  E  to take the Stag Trial";
        public override string Description => "Break the wooden targets with your sword before time runs out. Gold targets are worth 3.";
        public override string StatusText => $"Score  {score}        {Mathf.CeilToInt(timeLeft)} s        (gold = 3)";
        protected override bool LocksPlayer => false;

        protected override void Awake()
        {
            base.Awake();
            MiniGameHUD.Ensure();
        }

        protected override void OnBegin()
        {
            score = 0;
            timeLeft = seconds;
            nextSpawn = 0.5f;
            if (!targetPrefab || Slots().Count == 0)
            {
                ResultText = "The trial ground isn't set up (no target or slots).";
                Finish(false);
            }
        }

        protected override void Tick()
        {
            timeLeft -= Time.deltaTime;
            nextSpawn -= Time.deltaTime;
            if (nextSpawn <= 0f && timeLeft > 1f)
            {
                nextSpawn = spawnEvery * UnityEngine.Random.Range(0.75f, 1.25f);
                Spawn();
            }

            for (int i = live.Count - 1; i >= 0; i--)
            {
                Live l = live[i];
                if (!l.target) { live.RemoveAt(i); continue; }
                if (l.target.IsBroken)
                {
                    score += l.points;
                    Destroy(l.target.gameObject, 2f);
                    live.RemoveAt(i);
                    continue;
                }
                float age = Time.time - l.bornAt;
                float rise = Mathf.Clamp01(age / 0.3f) * Mathf.Clamp01((targetLifetime - age) / 0.3f);
                l.target.transform.position = Vector3.Lerp(l.down, l.up, rise);
                if (age >= targetLifetime)
                {
                    Destroy(l.target.gameObject);
                    live.RemoveAt(i);
                }
            }

            if (timeLeft <= 0f)
            {
                bool won = score >= bronze;
                if (score > BestScore) BestScore = score;
                string tier = score >= gold ? "Gold" : score >= silver ? "Silver" : score >= bronze ? "Bronze" : "No medal";
                ResultText = $"Trial over: {score} points, {tier}.  Best {BestScore}.";
                if (won)
                {
                    Health health = Player.GetComponent<Health>();
                    if (health) health.Heal(score >= gold ? 40f : score >= silver ? 25f : 10f);
                }
                Finished?.Invoke(score);
                Finish(won);
            }
        }

        protected override void OnFinish(bool success)
        {
            foreach (Live l in live) if (l.target) Destroy(l.target.gameObject);
            live.Clear();
            if (!success && string.IsNullOrEmpty(ResultText)) ResultText = "The trial was stopped.";
        }

        void Spawn()
        {
            List<Transform> all = Slots();
            var free = new List<int>();
            for (int i = 0; i < all.Count; i++)
            {
                bool used = false;
                foreach (Live l in live) if (l.slot == i) { used = true; break; }
                if (!used) free.Add(i);
            }
            if (free.Count == 0) return;

            int slot = free[UnityEngine.Random.Range(0, free.Count)];
            Transform at = all[slot];
            Vector3 up = at.position;
            Vector3 down = up - Vector3.up * riseHeight;
            Breakable target = Instantiate(targetPrefab, down, at.rotation);
            target.respawnSeconds = 0f;
            target.dropChance = 0f;
            target.hitsToBreak = 1;
            bool isGold = UnityEngine.Random.value < goldChance;
            if (isGold) Tint(target.gameObject, goldColor);
            live.Add(new Live { target = target, slot = slot, points = isGold ? 3 : 1, bornAt = Time.time, down = down, up = up });
        }

        List<Transform> Slots()
        {
            var list = new List<Transform>();
            foreach (Transform t in slots) if (t) list.Add(t);
            if (list.Count == 0)
                foreach (Transform child in transform) if (child.name.StartsWith("Slot")) list.Add(child);
            return list;
        }

        static void Tint(GameObject go, Color color)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                foreach (Material m in r.materials)
                {
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
                    else if (m.HasProperty("_Color")) m.SetColor("_Color", color);
                    m.EnableKeyword("_EMISSION");
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * 0.6f);
                }
        }
    }
}
