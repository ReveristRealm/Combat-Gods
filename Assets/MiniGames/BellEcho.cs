using System;
using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Bell Echo, the Bellwarden rite: press E at the echo stone. The rite bells swing and glow
    /// in a sequence; ring them back in the same order (E at each bell). Each round adds a bell.
    /// Finish the last round to learn the call. The bells are silent ShrineBells; Person 4 can
    /// give each one its own tone through the Started/Succeeded events or ShrineBell.Ring.
    /// </summary>
    public sealed class BellEcho : MiniGameZone
    {
        [Header("Bell Echo")]
        [SerializeField] private ShrineBell[] bells = new ShrineBell[0];
        [SerializeField] private Color[] bellColors =
        {
            new Color(1f, 0.75f, 0.3f), new Color(0.45f, 0.8f, 1f), new Color(0.6f, 1f, 0.5f), new Color(1f, 0.5f, 0.85f)
        };
        [SerializeField] private int firstLength = 3;
        [SerializeField] private int rounds = 4;
        [SerializeField] private float showGap = 0.9f;
        [SerializeField] private float glowSeconds = 0.7f;
        [SerializeField] private float answerSeconds = 10f;
        [SerializeField] private float rewardHeal = 30f;

        /// <summary>True once the rite has been finished this play session.</summary>
        public static bool Learned { get; private set; }
        public static event Action LearnedCall;

        enum Step { Showing, Answering, Pause }

        readonly List<int> sequence = new List<int>();
        Light[] glows = new Light[0];
        float[] glowUntil = new float[0];
        bool[] wasSwinging = new bool[0];
        Step step;
        int round, index;
        float timer;

        public override string IdlePrompt => Learned ? "Press  E  to play Bell Echo again" : "Press  E  to begin the Bell Echo rite";
        public override string Description => "Watch which bells glow, then ring them back in the same order (E at each bell). Each round adds one bell.";
        public override string StatusText => step == Step.Answering
            ? $"Round {round + 1} / {rounds}:  ring the bells back in order  ({index} / {sequence.Count})"
            : $"Round {round + 1} / {rounds}:  watch the bells...";
        protected override bool LocksPlayer => false;

        protected override void Awake()
        {
            base.Awake();
            MiniGameHUD.Ensure();
            glows = new Light[bells.Length];
            glowUntil = new float[bells.Length];
            wasSwinging = new bool[bells.Length];
            for (int i = 0; i < bells.Length; i++)
            {
                if (!bells[i]) continue;
                var light = new GameObject("Echo Glow").AddComponent<Light>();
                light.transform.SetParent(bells[i].transform, false);
                light.transform.localPosition = Vector3.up * 1.5f;
                light.type = LightType.Point;
                light.color = bellColors.Length > 0 ? bellColors[i % bellColors.Length] : Color.white;
                light.range = 5f;
                light.intensity = 4f;
                light.enabled = false;
                glows[i] = light;
            }
        }

        protected override void OnBegin()
        {
            sequence.Clear();
            for (int i = 0; i < firstLength; i++) sequence.Add(RandomBell());
            round = 0;
            StartShowing();
        }

        protected override void Tick()
        {
            for (int i = 0; i < glows.Length; i++)
                if (glows[i]) glows[i].enabled = Time.time < glowUntil[i];

            timer += Time.deltaTime;
            switch (step)
            {
                case Step.Showing:
                    if (timer >= showGap)
                    {
                        timer = 0f;
                        if (index < sequence.Count) { Flash(sequence[index], true); index++; }
                        else { step = Step.Answering; index = 0; timer = 0f; SyncSwinging(); }
                    }
                    break;

                case Step.Answering:
                    int rung = DetectRing();
                    if (rung >= 0)
                    {
                        Flash(rung, false);
                        timer = 0f;
                        if (rung != sequence[index])
                        {
                            ResultText = $"Wrong bell. The rite fades in round {round + 1}. Try again at the stone.";
                            Finish(false);
                            return;
                        }
                        index++;
                        if (index >= sequence.Count)
                        {
                            round++;
                            if (round >= rounds) { Win(); return; }
                            sequence.Add(RandomBell());
                            step = Step.Pause;
                            timer = 0f;
                        }
                    }
                    else if (timer >= answerSeconds)
                    {
                        ResultText = "Too slow. The echo faded. Try again at the stone.";
                        Finish(false);
                    }
                    break;

                case Step.Pause:
                    if (timer >= 1.5f) StartShowing();
                    break;
            }
        }

        protected override void OnFinish(bool success)
        {
            foreach (Light l in glows) if (l) l.enabled = false;
            for (int i = 0; i < glowUntil.Length; i++) glowUntil[i] = 0f;
            if (!success && string.IsNullOrEmpty(ResultText)) ResultText = "The rite was stopped.";
        }

        void Win()
        {
            Learned = true;
            Health health = Player.GetComponent<Health>();
            if (health) health.Heal(rewardHeal);
            ResultText = "The bells answer as one. You have learned the Bellwarden's call.";
            LearnedCall?.Invoke();
            Finish(true);
        }

        void StartShowing()
        {
            step = Step.Showing;
            index = 0;
            timer = 0f;
        }

        void Flash(int i, bool swing)
        {
            if (i < 0 || i >= bells.Length || !bells[i]) return;
            glowUntil[i] = Time.time + glowSeconds;
            if (swing) bells[i].Ring();
        }

        // A player ring shows up as a bell that starts swinging while we are waiting for an answer.
        int DetectRing()
        {
            int found = -1;
            for (int i = 0; i < bells.Length; i++)
            {
                if (!bells[i]) continue;
                bool s = bells[i].IsSwinging;
                if (s && !wasSwinging[i] && found < 0) found = i;
                wasSwinging[i] = s;
            }
            return found;
        }

        void SyncSwinging()
        {
            for (int i = 0; i < bells.Length; i++) wasSwinging[i] = bells[i] && bells[i].IsSwinging;
        }

        int RandomBell()
        {
            int n = 0;
            foreach (ShrineBell b in bells) if (b) n++;
            return n == 0 ? 0 : UnityEngine.Random.Range(0, bells.Length);
        }
    }
}
