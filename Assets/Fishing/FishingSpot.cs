using System;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// A place to fish. Press E to cast, wait for the bobber to dip, press E in time to hook,
    /// then hold E to reel and let go when the line strains. Q puts the rod away.
    /// Catches are stored for healing and are recorded in <see cref="FishingLog"/>.
    /// </summary>
    public sealed class FishingSpot : MiniGameZone
    {
        [Serializable]
        public sealed class FishType
        {
            public string displayName = "Brook Minnow";
            public GameObject model;
            [Min(0f)] public float weight = 1f;
            [Tooltip("Only bites at night (uses DayNightAtmosphere).")]
            public bool nightOnly;
            [Tooltip("How hard it pulls while reeling. 1 = easy.")]
            [Range(0.5f, 3f)] public float pull = 1f;
            public float heal = 5f;
            [Tooltip("Glow colour for rare fish. Black = no glow.")]
            public Color glow = Color.black;
        }

        public enum Phase { Idle, Casting, Waiting, Bite, Reeling, Showing }

        [Header("Water")]
        [Tooltip("Where the bobber lands. Put it on the water surface.")]
        [SerializeField] private Transform castTarget;

        [Header("Models")]
        [SerializeField] private GameObject rodModel;
        [SerializeField] private GameObject bobberModel;
        [Tooltip("Grip position on the player's visual. Default sits at the left hand; the right holds the sword.")]
        [SerializeField] private Vector3 rodLocalPosition = new Vector3(-0.28f, 0.5f, 0.2f);
        [Tooltip("The FishingRod model's tip points along -Z, so Y 180 turns it to face the water and X 35 tilts it up.")]
        [SerializeField] private Vector3 rodLocalEuler = new Vector3(35f, 180f, 0f);
        [Tooltip("Used only by the placeholder rod; the tip of a real model is found from its mesh.")]
        [SerializeField] private float rodLength = 1.75f;

        [Header("Fish")]
        [SerializeField] private FishType[] fish =
        {
            new FishType { displayName = "Brook Minnow", weight = 6f, pull = 0.8f, heal = 5f },
            new FishType { displayName = "Mill Trout", weight = 3f, pull = 1.4f, heal = 10f },
            new FishType { displayName = "Moonfin", weight = 1.5f, nightOnly = true, pull = 2f, heal = 25f, glow = new Color(0.3f, 0.8f, 1f) },
        };

        [Header("Timing")]
        [SerializeField] private Vector2 waitSeconds = new Vector2(2f, 6f);
        [SerializeField] private float biteWindow = 0.6f;
        [SerializeField] private float reelSpeed = 0.22f;
        [SerializeField] private float slipSpeed = 0.08f;
        [SerializeField] private float tensionRise = 0.55f;
        [SerializeField] private float tensionFall = 0.9f;
        [SerializeField] private float reelTimeout = 25f;

        [Header("Camera")]
        [Tooltip("While fishing, the camera eases to a view over the shoulder that shows the rod and the bobber.")]
        [SerializeField] private bool aimCamera = true;
        [SerializeField] private float cameraBack = 2.6f;
        [SerializeField] private float cameraUp = 1.9f;
        [SerializeField] private float cameraSide = 1.1f;
        [SerializeField] private float cameraEaseSeconds = 0.45f;

        [Header("Placeholder UI (Person 4 can replace)")]
        [SerializeField] private bool showPlaceholderUI = true;

        // Read by the placeholder HUD, and by Person 4's UI if they want it.
        public Phase CurrentPhase { get; private set; }
        public float Tension { get; private set; }
        public float Progress { get; private set; }
        public FishType Hooked { get; private set; }
        public string Message { get; private set; } = "";
        public bool CanChooseCatch => CurrentPhase == Phase.Showing && !catchChoiceMade;
        public bool Nibbling => CurrentPhase == Phase.Waiting && nibbleTimer > 0f;

        /// <summary>Fires on every catch with the fish's name (for sounds, objectives, story flags).</summary>
        public static event Action<string> FishCaught;

        public override string IdlePrompt => "Press  E  to fish";

        GameObject rod, bobber, shownFish;
        Transform rodTip;
        LineRenderer line;
        bool eatReady, catchChoiceMade;
        float timer, nibbleTimer, nextNibble, reelTime, surgeTimer;
        bool surging;
        Vector3 castStart;
        Camera cam;
        Vector3 camVelocity;
        Quaternion camRotation;

        protected override void Awake()
        {
            base.Awake();
            if (showPlaceholderUI)
                FishingHUD.Ensure();
        }

        protected override void OnBegin()
        {
            FaceWater();
            BuildRod();
            cam = Player.viewCamera ? Player.viewCamera : Camera.main;
            camVelocity = Vector3.zero;
            if (cam) camRotation = cam.transform.rotation;
            castStart = rodTip.position;
            bobber.transform.position = castStart;
            bobber.SetActive(true);
            line.enabled = true;
            timer = 0f;
            Message = "";
            SetPhase(Phase.Casting);
        }

        protected override void Tick()
        {
            timer += Time.deltaTime;
            switch (CurrentPhase)
            {
                case Phase.Casting: TickCasting(); break;
                case Phase.Waiting: TickWaiting(); break;
                case Phase.Bite: TickBite(); break;
                case Phase.Reeling: TickReeling(); break;
                case Phase.Showing: TickShowing(); break;
            }
            UpdateLine();
        }

        protected override void OnFinish(bool success)
        {
            if (rod) rod.SetActive(false);
            if (bobber) bobber.SetActive(false);
            if (line) line.enabled = false;
            if (shownFish) Destroy(shownFish);
            Hooked = null;
            Tension = Progress = 0f;
            SetPhase(Phase.Idle);
        }

        // ---------- phases ----------

        void TickCasting()
        {
            const float castSeconds = 0.7f;
            float t = Mathf.Clamp01(timer / castSeconds);
            Vector3 end = WaterPoint();
            Vector3 p = Vector3.Lerp(castStart, end, t);
            p.y += Mathf.Sin(t * Mathf.PI) * 1.2f;
            bobber.transform.position = p;
            if (t >= 1f)
            {
                StartWaiting();
                Message = "Wait for a bite...";
            }
        }

        void StartWaiting()
        {
            SetPhase(Phase.Waiting);
            timer = 0f;
            Hooked = PickFish();
            nextNibble = UnityEngine.Random.Range(0.6f, 1.5f);
            nibbleTimer = 0f;
            float wait = UnityEngine.Random.Range(waitSeconds.x, waitSeconds.y);
            nextBiteAt = wait;
        }

        float nextBiteAt;

        void TickWaiting()
        {
            // Small fake twitches keep the player watching; only the big dip counts.
            nibbleTimer -= Time.deltaTime;
            if (timer >= nextNibble && timer < nextBiteAt - 0.5f)
            {
                nibbleTimer = 0.2f;
                nextNibble = timer + UnityEngine.Random.Range(0.8f, 1.8f);
            }
            float dip = nibbleTimer > 0f ? Mathf.Sin(nibbleTimer / 0.2f * Mathf.PI) * 0.05f : 0f;
            BobAt(dip);

            if (Use.WasPressedThisFrame())
            {
                Message = "Too early! The fish swam off.";
                StartWaiting();
                return;
            }

            if (timer >= nextBiteAt)
            {
                SetPhase(Phase.Bite);
                timer = 0f;
                Message = "Bite!  Press  E";
            }
        }

        void TickBite()
        {
            BobAt(0.22f);
            if (Use.WasPressedThisFrame())
            {
                SetPhase(Phase.Reeling);
                Tension = 0.2f;
                Progress = 0.15f;
                reelTime = 0f;
                surgeTimer = UnityEngine.Random.Range(1f, 2.5f);
                Message = "Hold  E  to reel, let go when the line strains";
                return;
            }
            if (timer >= biteWindow)
            {
                Message = "Too slow! It got away.";
                StartWaiting();
            }
        }

        void TickReeling()
        {
            reelTime += Time.deltaTime;
            surgeTimer -= Time.deltaTime;
            if (surgeTimer <= 0f)
            {
                surging = !surging;
                surgeTimer = surging ? UnityEngine.Random.Range(0.5f, 1.2f) : UnityEngine.Random.Range(1f, 2.5f);
            }

            float pull = Hooked.pull * (surging ? 2f : 1f);
            if (Use.IsPressed())
            {
                Progress += reelSpeed / Mathf.Sqrt(Hooked.pull) * Time.deltaTime;
                Tension += tensionRise * pull * Time.deltaTime;
            }
            else
            {
                Progress -= slipSpeed * pull * Time.deltaTime;
                Tension -= tensionFall * Time.deltaTime;
            }
            Progress = Mathf.Clamp01(Progress);
            Tension = Mathf.Clamp01(Tension);

            // Bobber drifts in from the water as progress builds.
            Vector3 water = WaterPoint();
            Vector3 shore = Vector3.Lerp(water, castStart, 0.85f);
            shore.y = water.y;
            Vector3 p = Vector3.Lerp(water, shore, Progress);
            p += new Vector3(Mathf.Sin(Time.time * 9f), 0f, Mathf.Cos(Time.time * 7f)) * (surging ? 0.12f : 0.04f);
            bobber.transform.position = p;

            if (Tension >= 1f)
            {
                Message = "Snap! The line broke.";
                Finish(false);
            }
            else if (Progress >= 1f)
            {
                Catch();
            }
            else if (Progress <= 0f || reelTime >= reelTimeout)
            {
                Message = "It slipped away.";
                Finish(false);
            }
        }

        void Catch()
        {
            FishType caught = Hooked;
            SetPhase(Phase.Showing);
            timer = 0f;
            bobber.SetActive(false);
            line.enabled = false;
            Message = "You caught a " + caught.displayName + "!";

            FishingLog.Store(caught.displayName, caught.heal);
            FishingHUD.Ensure();
            eatReady = catchChoiceMade = false;
            FishingLog.Record(caught.displayName);
            FishCaught?.Invoke(caught.displayName);

            if (caught.model)
            {
                shownFish = Instantiate(caught.model, Player.transform);
                // Just above the player's health bar, and enlarged so it reads from the follow camera.
                shownFish.transform.localPosition = new Vector3(0f, 2.4f, 0f);
                shownFish.transform.localScale = Vector3.one * 2.5f;
                foreach (Collider c in shownFish.GetComponentsInChildren<Collider>()) c.enabled = false;
                if (caught.glow.maxColorComponent > 0f)
                    AddGlow(shownFish, caught.glow);
            }
        }

        void TickShowing()
        {
            if (shownFish)
                shownFish.transform.Rotate(0f, 120f * Time.deltaTime, 0f, Space.World);
            if (!Use.IsPressed()) eatReady = true;
            if (CanChooseCatch && eatReady && Use.WasPressedThisFrame())
            {
                if (FishingLog.TryEat(Player.GetComponent<Health>(), latest: true))
                    Message = "Ate a fish and restored health.";
                else
                    Message = "Fish kept in inventory.";
                // Keep the minigame input lock until the next frame, so E cannot
                // also interact with an object or switch a combat target.
                catchChoiceMade = true;
                timer = 3.4f;
                return;
            }

            if (timer >= 4f)
                Finish(true);
        }

        // ExplorerPlayer is switched off while fishing, so its follow camera stops; this one
        // eases to a view over the shoulder that keeps the rod, the line and the bobber in frame.
        void LateUpdate()
        {
            if (!Running || !aimCamera || !cam || !Player) return;

            Vector3 water = WaterPoint();
            Vector3 head = Player.transform.position + Vector3.up * 1.2f;
            Vector3 toWater = water - Player.transform.position;
            toWater.y = 0f;
            if (toWater.sqrMagnitude < 0.01f) toWater = Player.transform.forward;
            toWater.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, toWater);

            Vector3 wanted = Player.transform.position - toWater * cameraBack + Vector3.up * cameraUp + side * cameraSide;
            Vector3 dir = wanted - head;
            float allowed = dir.magnitude;
            foreach (RaycastHit hit in Physics.SphereCastAll(head, 0.18f, dir.normalized, allowed, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(Player.transform))
                    allowed = Mathf.Min(allowed, Mathf.Max(0.3f, hit.distance - 0.12f));
            wanted = head + dir.normalized * allowed;

            Vector3 focus = Vector3.Lerp(head, CurrentPhase == Phase.Showing ? head + Vector3.up * 1.2f : water, 0.6f);
            float ease = Mathf.Max(0.01f, cameraEaseSeconds);
            cam.transform.position = Vector3.SmoothDamp(cam.transform.position, wanted, ref camVelocity, ease);
            Quaternion look = Quaternion.LookRotation(focus - cam.transform.position);
            camRotation = Quaternion.Slerp(camRotation, look, 1f - Mathf.Exp(-Time.deltaTime * 4f / ease));
            cam.transform.rotation = camRotation;
        }

        // ---------- helpers ----------

        void SetPhase(Phase phase) => CurrentPhase = phase;

        FishType PickFish()
        {
            bool night = IsNight();
            float total = 0f;
            foreach (FishType f in fish)
                if (!f.nightOnly || night) total += f.weight;
            float roll = UnityEngine.Random.value * total;
            foreach (FishType f in fish)
            {
                if (f.nightOnly && !night) continue;
                roll -= f.weight;
                if (roll <= 0f) return f;
            }
            return fish[0];
        }

        static bool IsNight()
        {
            var sky = FindAnyObjectByType<DayNightAtmosphere>();
            if (!sky) return false;
            float t = sky.TimeOfDay; // 0 = midnight, 0.5 = noon
            return t < 0.25f || t > 0.8f;
        }

        Vector3 WaterPoint() => castTarget ? castTarget.position : transform.position + transform.forward * 4f;

        void BobAt(float dip)
        {
            Vector3 p = WaterPoint();
            p.y += Mathf.Sin(Time.time * 2.2f) * 0.02f - dip;
            bobber.transform.position = p;
        }

        void FaceWater()
        {
            if (!Player || !Player.visual) return;
            Vector3 d = WaterPoint() - Player.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f)
                Player.visual.rotation = Quaternion.LookRotation(d);
        }

        void BuildRod()
        {
            if (!rod)
            {
                rod = rodModel ? Instantiate(rodModel) : FallbackRod();
                rod.name = "Fishing Rod";
                foreach (Collider c in rod.GetComponentsInChildren<Collider>()) c.enabled = false;
                rodTip = new GameObject("Rod Tip").transform;
                rodTip.SetParent(rod.transform, false);
                rodTip.localPosition = FindTip(rod.transform);

                bobber = bobberModel ? Instantiate(bobberModel) : FallbackBobber();
                bobber.name = "Bobber";
                foreach (Collider c in bobber.GetComponentsInChildren<Collider>()) c.enabled = false;

                line = rod.AddComponent<LineRenderer>();
                line.positionCount = 2;
                line.widthMultiplier = 0.008f;
                line.material = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
                line.material.color = new Color(0.92f, 0.92f, 0.88f);
                line.useWorldSpace = true;
            }

            Transform holder = Player.visual ? Player.visual : Player.transform;
            rod.transform.SetParent(holder, false);
            rod.transform.localPosition = rodLocalPosition;
            rod.transform.localRotation = Quaternion.Euler(rodLocalEuler);
            rod.SetActive(true);
        }

        // The tip is the end of the rod's longest axis that lies farthest from the handle (pivot).
        Vector3 FindTip(Transform root)
        {
            MeshFilter mf = root.GetComponentInChildren<MeshFilter>();
            if (!mf || !mf.sharedMesh)
                return new Vector3(0f, 0f, rodLength);

            Bounds b = mf.sharedMesh.bounds;
            Vector3 size = b.size;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
            Vector3 lo = b.center, hi = b.center;
            lo[axis] = b.min[axis];
            hi[axis] = b.max[axis];
            Vector3 tip = hi.sqrMagnitude >= lo.sqrMagnitude ? hi : lo;
            return root.InverseTransformPoint(mf.transform.TransformPoint(tip));
        }

        void UpdateLine()
        {
            if (!line || !line.enabled) return;
            line.SetPosition(0, rodTip.position);
            line.SetPosition(1, bobber.transform.position + Vector3.up * 0.06f);
        }

        static void AddGlow(GameObject go, Color glow)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                foreach (Material m in r.materials)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", glow * 2f);
                }
            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point;
            light.color = glow;
            light.range = 3f;
            light.intensity = 2f;
        }

        // Used only until the Blender models are imported and assigned.
        static GameObject FallbackRod()
        {
            var root = new GameObject("Rod");
            var stick = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stick.transform.SetParent(root.transform, false);
            stick.transform.localPosition = new Vector3(0f, 0f, 0.875f);
            stick.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            stick.transform.localScale = new Vector3(0.03f, 0.875f, 0.03f);
            return root;
        }

        static GameObject FallbackBobber()
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            b.transform.localScale = Vector3.one * 0.08f;
            return b;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(standPoint ? standPoint.position : transform.position, useRange);
            if (castTarget)
            {
                Gizmos.DrawLine(transform.position, castTarget.position);
                Gizmos.DrawWireSphere(castTarget.position, 0.2f);
            }
        }
    }
}
