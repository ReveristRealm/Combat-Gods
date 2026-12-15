using System;
using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Follow the Fox: press E at the start stone and a fox wisp runs ahead along a path.
    /// Keep close: fall too far behind for too long and it fades back to the start.
    /// The wisp waits at each waypoint until you catch up a little, so it never runs off.
    /// Reaching the end finishes the run.
    /// </summary>
    public sealed class FollowTheFox : MiniGameZone
    {
        [Header("Follow the Fox")]
        [Tooltip("The path. Children of this object named Waypoint* are used if left empty.")]
        [SerializeField] private Transform[] waypoints = new Transform[0];
        [Tooltip("The wisp look, e.g. a Meadow Firefly_01 VFX prefab. A light is added either way.")]
        [SerializeField] private GameObject wispPrefab;
        [SerializeField] private Color wispColor = new Color(1f, 0.6f, 0.25f);
        [SerializeField] private float wispSpeed = 3.6f;
        [SerializeField] private float hoverHeight = 1.1f;
        [Tooltip("The wisp waits at a waypoint until the player is this close.")]
        [SerializeField] private float waitDistance = 5f;
        [SerializeField] private float leash = 11f;
        [SerializeField] private float graceSeconds = 5f;
        [SerializeField] private float rewardHeal = 20f;

        public static bool PathFound { get; private set; }
        public static event Action Found;

        GameObject wisp;
        List<Transform> path = new List<Transform>();
        int target;
        float behindFor;

        public override string IdlePrompt => "Press  E  to follow the fox";
        public override string Description => "Keep close to the fox wisp as it runs its path. Fall too far behind and it goes back to the start.";
        public override string StatusText => behindFor > 0f
            ? $"Keep up! The fox is fading...  {Mathf.CeilToInt(graceSeconds - behindFor)}"
            : $"Follow the fox   ({target} / {path.Count})";
        protected override bool LocksPlayer => false;

        protected override void Awake()
        {
            base.Awake();
            MiniGameHUD.Ensure();
        }

        protected override void OnBegin()
        {
            path = Path();
            if (path.Count == 0)
            {
                ResultText = "The fox has no path yet.";
                Finish(false);
                return;
            }
            target = 0;
            behindFor = 0f;
            wisp = wispPrefab ? Instantiate(wispPrefab) : new GameObject("Fox Wisp");
            wisp.name = "Fox Wisp";
            var light = wisp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = wispColor;
            light.range = 6f;
            light.intensity = 3f;
            wisp.transform.position = transform.position + Vector3.up * hoverHeight;
        }

        protected override void Tick()
        {
            Vector3 player = Player.transform.position;
            Vector3 goal = path[target].position + Vector3.up * hoverHeight;
            Vector3 pos = wisp.transform.position;

            // Wait at a waypoint until the player is close enough, then move on.
            bool atGoal = (pos - goal).sqrMagnitude < 0.04f;
            if (atGoal)
            {
                if (Flat(player - pos) <= waitDistance)
                {
                    target++;
                    if (target >= path.Count) { Win(); return; }
                }
            }
            else
            {
                wisp.transform.position = Vector3.MoveTowards(pos, goal, wispSpeed * Time.deltaTime);
            }
            wisp.transform.position += Vector3.up * Mathf.Sin(Time.time * 3f) * 0.004f;

            if (Flat(player - wisp.transform.position) > leash)
            {
                behindFor += Time.deltaTime;
                if (behindFor >= graceSeconds)
                {
                    ResultText = "The fox faded away. Return to the stone to try again.";
                    Finish(false);
                }
            }
            else behindFor = 0f;
        }

        protected override void OnFinish(bool success)
        {
            if (wisp) Destroy(wisp);
            if (!success && string.IsNullOrEmpty(ResultText)) ResultText = "You stopped following the fox.";
        }

        void Win()
        {
            PathFound = true;
            Health health = Player.GetComponent<Health>();
            if (health) health.Heal(rewardHeal);
            ResultText = "The fox vanishes into the water. You've found the fox's path.";
            Found?.Invoke();
            Finish(true);
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        List<Transform> Path()
        {
            var list = new List<Transform>();
            foreach (Transform t in waypoints) if (t) list.Add(t);
            if (list.Count == 0)
                foreach (Transform child in transform) if (child.name.StartsWith("Waypoint")) list.Add(child);
            return list;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.25f);
            Vector3 last = transform.position;
            foreach (Transform t in Path()) { Gizmos.DrawLine(last, t.position); Gizmos.DrawWireSphere(t.position, 0.3f); last = t.position; }
        }
    }
}
