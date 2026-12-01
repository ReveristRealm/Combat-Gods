using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    public enum KnightMove { None, Guard, Veil, Lunge, Slam, Phantom }

    /// <summary>
    /// Corrupted Knight's combat arts. It picks a move to suit the distance:
    /// Punishing Guard (blocks a close hit and counters), Deflecting Veil (reflects a distant hit),
    /// Abyssal Lunge (long narrow charge, favoured when you back off), Tectonic Slam (a line of spikes that
    /// leaves corrupted ground) and Phantom Cleave (a swing whose trail explodes a moment later).
    /// There is no damage type yet, so a hit from within meleeRange counts as melee and anything farther as ranged.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public class KnightArtsAbility : MonoBehaviour
    {
        [Tooltip("Breather after any special move before the next one starts.")]
        public float breather = 1.6f;
        public float meleeRange = 3f;

        [Header("Punishing Guard")]
        public float guardTime = 1.5f;
        public float guardCooldown = 9f;
        public float counterDamage = 8f;
        public float staggerTime = 1f;

        [Header("Deflecting Veil")]
        public float veilTime = 1.5f;
        public float veilCooldown = 10f;
        public float reflectMinimumDamage = 12f;

        [Header("Abyssal Lunge")]
        public float lungeWindUp = 0.7f;
        public float lungeMaxDistance = 10f;
        public float lungeSpeed = 30f;
        public float lungeWidth = 1.5f;
        public float lungeDamage = 24f;
        public float lungeCooldown = 8f;

        [Header("Tectonic Slam")]
        public float slamWindUp = 1.1f;
        public float slamLength = 11f;
        public float slamWidth = 1.8f;
        public float slamDamage = 18f;
        public float corruptionTime = 5f;
        public float corruptionTick = 4f;
        public float slamCooldown = 11f;

        [Header("Phantom Cleave")]
        public float phantomWindUp = 0.55f;
        public float phantomReach = 2.6f;
        public float phantomDamage = 14f;
        public float eruptionDelay = 0.5f;
        public float eruptionDamage = 22f;
        public float phantomCooldown = 7f;

        public KnightMove Current { get; private set; }
        public bool VeilActive { get; private set; }

        EnemyBrain brain;
        Health health;
        NavMeshAgent agent;
        readonly float[] ready = new float[6];
        bool guarding, countering;
        GameObject shield, veil;
        GroundStrip warning;
        float retreating, atRange;
        Transform watched;
        Vector3 lastTargetPosition;

        void Awake()
        {
            brain = GetComponent<EnemyBrain>(); health = GetComponent<Health>(); agent = GetComponent<NavMeshAgent>();
        }

        void OnEnable()
        {
            health.Died += Cancel;
            health.Blocker = Block;
            // Staggered first uses, so the fight opens up gradually.
            Hold(KnightMove.Phantom, 1.5f); Hold(KnightMove.Guard, 4f); Hold(KnightMove.Lunge, 2.5f);
            Hold(KnightMove.Slam, 5f); Hold(KnightMove.Veil, 3f);
        }

        void OnDisable() { health.Died -= Cancel; if (health.Blocker == Block) health.Blocker = null; Cancel(); }

        void Hold(KnightMove move, float seconds) => ready[(int)move] = Time.time + seconds;
        bool Ready(KnightMove move) => Time.time >= ready[(int)move];

        void Update()
        {
            if (health.IsDead) return;
            var target = brain.Target;
            float distance = brain.TargetDistance;
            bool fighting = target && (brain.State == EnemyState.Chase || brain.State == EnemyState.Attack);

            // How long has the target been backing away (its own movement), or keeping its distance?
            if (fighting && Time.deltaTime > 0)
            {
                if (watched == target)
                {
                    var away = target.position - transform.position; away.y = 0;
                    float speed = Vector3.Dot((target.position - lastTargetPosition) / Time.deltaTime, away.normalized);
                    bool backing = speed > 1f && speed < 10f && distance > 2.5f; // faster than that is a teleport
                    retreating = backing ? retreating + Time.deltaTime : Mathf.Max(0, retreating - Time.deltaTime * 2f);
                }
                atRange = distance > 5.5f ? atRange + Time.deltaTime : 0;
                watched = target; lastTargetPosition = target.position;
            }
            else watched = null;

            if (Current != KnightMove.None || brain.State != EnemyState.Chase || !brain.CanSeeTarget) return;
            if (Time.time - brain.LastAbilityEnd < breather) return;

            // The veil is not a stance: the Knight keeps advancing behind it.
            if (!VeilActive && Ready(KnightMove.Veil) && distance > 4.5f && distance < 15f) StartCoroutine(VeilUp());

            var options = new List<KnightMove>();
            if (Ready(KnightMove.Lunge) && distance > 3.5f && distance <= lungeMaxDistance && (retreating > 0.35f || atRange > 1.2f))
            {
                Use(KnightMove.Lunge); return;
            }
            if (Ready(KnightMove.Slam) && distance > 3.5f && distance <= slamLength - 1f) options.Add(KnightMove.Slam);
            if (Ready(KnightMove.Lunge) && distance > 5f && distance <= lungeMaxDistance) options.Add(KnightMove.Lunge);
            if (Ready(KnightMove.Phantom) && distance <= phantomReach) options.Add(KnightMove.Phantom);
            if (Ready(KnightMove.Guard) && distance <= meleeRange) options.Add(KnightMove.Guard);
            if (options.Count > 0) Use(options[Random.Range(0, options.Count)]);
        }

        /// <summary>Starts a move now (the Knight must have a target). Returns false if it is busy.</summary>
        public bool Use(KnightMove move)
        {
            if (move == KnightMove.Veil)
            {
                if (VeilActive || health.IsDead) return false;
                StartCoroutine(VeilUp()); return true;
            }
            if (Current != KnightMove.None || health.IsDead || brain.State == EnemyState.Ability || !brain.Target) return false;
            Current = move;
            brain.BeginAbility();
            StartCoroutine(move == KnightMove.Guard ? Guard() : move == KnightMove.Lunge ? Lunge()
                : move == KnightMove.Slam ? Slam() : Phantom());
            return true;
        }

        void Finish(float cooldown)
        {
            Hold(Current, cooldown);
            Current = KnightMove.None;
            brain.EndAbility();
        }

        // ------------------------------------------------------------ helpers
        Vector3 Toward(Vector3 point)
        {
            var d = point - transform.position; d.y = 0;
            return d.sqrMagnitude > 0.01f ? d.normalized : transform.forward;
        }

        void Face(Vector3 direction, float sharpness = 12f)
        {
            if (direction.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 1 - Mathf.Exp(-sharpness * Time.deltaTime));
        }

        void Pose(string state, float normalizedTime = 0f)
        {
            if (brain.animator) brain.animator.Play(state, 0, normalizedTime);
        }

        void Relax()
        {
            if (brain.animator && !health.IsDead) brain.animator.CrossFade("Locomotion", 0.15f, 0);
        }

        TrailRenderer bladeTrail;

        /// <summary>The sword's glowing trail, on while a swing is happening.</summary>
        public void SwingTrail(float seconds)
        {
            if (!bladeTrail) bladeTrail = GetComponentInChildren<TrailRenderer>(true);
            if (!bladeTrail) return;
            CancelInvoke(nameof(EndTrail));
            bladeTrail.Clear(); bladeTrail.emitting = true;
            Invoke(nameof(EndTrail), seconds);
        }

        void EndTrail() { if (bladeTrail) bladeTrail.emitting = false; }

        void Strike(float reach, float arc, float damage, float push)
        {
            foreach (var victim in AbilityTargets.Within(transform.position, reach))
            {
                var to = victim.transform.position - transform.position; to.y = 0;
                if (to.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, to) > arc * 0.5f) continue;
                victim.TakeDamage(damage, transform.position);
                AbilityTargets.Shove(victim, to.normalized * push);
            }
        }

        // ------------------------------------------------------------ blocking
        bool Block(float amount, Vector3 from)
        {
            if (health.IsDead) return false;
            bool close = AbilityTargets.FlatDistance(from, transform.position) <= meleeRange;
            if (countering) return close; // still braced while the counter lands
            if (guarding && close)
            {
                guarding = false;
                StopAllMoves();
                StartCoroutine(Counter(from));
                return true;
            }
            if (VeilActive && !close)
            {
                Reflect(amount, from);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------ 1. Punishing Guard
        IEnumerator Guard()
        {
            guarding = true;
            shield = AbilityVfx.GuardShield(transform);
            Pose("Guard");
            for (float t = 0; t < guardTime; t += Time.deltaTime)
            {
                if (brain.Target) Face(Toward(brain.Target.position), 6f);
                yield return null;
            }
            guarding = false;
            Destroy(shield);
            Relax();
            Finish(guardCooldown);
        }

        IEnumerator Counter(Vector3 attacker)
        {
            countering = true;
            Current = KnightMove.Guard;
            transform.rotation = Quaternion.LookRotation(Toward(attacker));
            var clash = transform.position + transform.forward * 0.8f + Vector3.up * 0.9f;
            AbilityVfx.Sparks(clash, new Color(1f, 0.85f, 0.35f), 40);
            FloatingText.Show("Blocked!", transform.position + Vector3.up * 2f, new Color(1f, 0.85f, 0.35f));
            Pose("Counter");
            SwingTrail(0.35f);
            yield return new WaitForSeconds(0.18f);

            foreach (var victim in AbilityTargets.Within(transform.position, meleeRange + 0.2f))
            {
                var to = victim.transform.position - transform.position; to.y = 0;
                if (to.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, to) > 70f) continue;
                victim.TakeDamage(counterDamage, transform.position);
                AbilityTargets.Shove(victim, to.normalized * 0.8f);
                if (victim.TryGetComponent<ExplorerPlayer>(out var player)) PlayerSlow.Stagger(player, staggerTime);
                AbilityVfx.Sparks(victim.transform.position + Vector3.up * 0.9f, new Color(1f, 0.6f, 0.2f), 20);
            }
            yield return new WaitForSeconds(0.45f);
            countering = false;
            Relax();
            Finish(guardCooldown);
        }

        // ------------------------------------------------------------ 2. Deflecting Veil
        IEnumerator VeilUp()
        {
            VeilActive = true;
            veil = AbilityVfx.Veil(transform);
            yield return new WaitForSeconds(veilTime);
            VeilDown();
        }

        void VeilDown()
        {
            VeilActive = false;
            if (veil) Destroy(veil);
            Hold(KnightMove.Veil, veilCooldown);
        }

        void Reflect(float amount, Vector3 from)
        {
            var start = transform.position + Vector3.up * 1f + Toward(from) * 0.9f;
            AbilityVfx.Sparks(start, new Color(0.7f, 0.15f, 1f), 30);
            FloatingText.Show("Reflected!", transform.position + Vector3.up * 2f, new Color(0.85f, 0.45f, 1f));
            Health attacker = null; float best = float.MaxValue;
            foreach (var candidate in AbilityTargets.Within(from, 4f))
            {
                float d = AbilityTargets.FlatDistance(from, candidate.transform.position);
                if (d < best) { best = d; attacker = candidate; }
            }
            HomingBolt.Fire(start, attacker, from + Vector3.up * 0.9f, Mathf.Max(reflectMinimumDamage, amount));
        }

        // ------------------------------------------------------------ 3. Abyssal Lunge
        IEnumerator Lunge()
        {
            var direction = Toward(brain.Target.position);
            float length = Mathf.Min(lungeMaxDistance, brain.TargetDistance + 3f);
            warning = GroundStrip.Create("Lunge Warning", new Color(0.55f, 0f, 0.9f, 0.3f), new Color(0.9f, 0.3f, 1f, 0.95f));
            var model = brain.animator ? brain.animator.transform : null;
            var scale = model ? model.localScale : Vector3.one;
            var dust = AbilityVfx.VortexSwirl(transform, 1.8f);
            Pose("Guard");
            for (float t = 0; t < lungeWindUp; t += Time.deltaTime)
            {
                if (t < lungeWindUp - 0.25f && brain.Target) // aim, then commit
                {
                    direction = Toward(brain.Target.position);
                    length = Mathf.Min(lungeMaxDistance, brain.TargetDistance + 3f);
                }
                Face(direction, 20f);
                if (model) model.localScale = Vector3.Scale(scale, new Vector3(1.08f, Mathf.Lerp(1f, 0.72f, t / lungeWindUp), 1.08f)); // crouch
                warning.Set(transform.position, direction, length, lungeWidth, 0.35f + 0.65f * t / lungeWindUp);
                yield return null;
            }
            if (model) model.localScale = scale;
            if (dust) dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            Destroy(warning.gameObject);
            transform.rotation = Quaternion.LookRotation(direction);
            Pose("Lunge");
            SwingTrail(0.5f);

            var struck = new HashSet<Health>();
            float travelled = 0;
            while (travelled < length)
            {
                float step = Mathf.Min(lungeSpeed * Time.deltaTime, length - travelled);
                var before = transform.position;
                if (agent.isOnNavMesh) agent.Move(direction * step);
                travelled += Mathf.Max(step, 0.001f);
                // Everything in the narrow corridor just covered (plus the blade's reach) is run through once.
                foreach (var victim in AbilityTargets.Within(transform.position, step + 1.6f))
                    if (!struck.Contains(victim) && GroundStrip.Contains(victim.transform.position, before, direction, step + 1.3f, lungeWidth))
                    {
                        struck.Add(victim);
                        victim.TakeDamage(lungeDamage, before);
                        AbilityTargets.Shove(victim, direction * 1.8f);
                        AbilityVfx.Sparks(victim.transform.position + Vector3.up * 0.9f, new Color(0.8f, 0.2f, 1f), 30);
                    }
                AbilityVfx.Sparks(transform.position + Vector3.up * 0.5f, new Color(0.55f, 0.05f, 0.9f), 7);
                if (step > 0.05f && AbilityTargets.FlatDistance(before, transform.position) < step * 0.3f) break; // wall
                yield return null;
            }
            yield return new WaitForSeconds(0.8f); // overextended: the moment to punish
            Relax();
            Finish(lungeCooldown);
        }

        // ------------------------------------------------------------ 4. Tectonic Slam
        IEnumerator Slam()
        {
            var direction = Toward(brain.Target.position);
            warning = GroundStrip.Create("Slam Warning", new Color(0.8f, 0f, 0.3f, 0.25f), new Color(1f, 0.15f, 0.4f, 0.9f));
            var glow = AbilityVfx.WeakPoint(transform, 2.1f); // energy gathering on the raised blade
            for (float t = 0; t < slamWindUp; t += Time.deltaTime)
            {
                if (t < slamWindUp - 0.3f && brain.Target) direction = Toward(brain.Target.position);
                Face(direction, 20f);
                Pose("Slam", Mathf.Lerp(0f, 0.17f, t / (slamWindUp * 0.5f))); // raise the blade and hold it high
                warning.Set(transform.position + direction * 0.8f, direction, slamLength, slamWidth, 0.3f + 0.7f * t / slamWindUp);
                yield return null;
            }
            Destroy(glow);
            Destroy(warning.gameObject);
            transform.rotation = Quaternion.LookRotation(direction);
            Pose("Slam", 0.17f);
            SwingTrail(0.4f);
            yield return new WaitForSeconds(0.12f);

            var impact = transform.position + direction * 0.8f;
            AbilityVfx.ShockBurst(impact);
            CorruptedGround.Spawn(impact, direction, slamLength, slamWidth, slamDamage, corruptionTick, corruptionTime);
            yield return new WaitForSeconds(0.75f);
            Relax();
            Finish(slamCooldown);
        }

        // ------------------------------------------------------------ 5. Phantom Cleave
        IEnumerator Phantom()
        {
            for (float t = 0; t < phantomWindUp; t += Time.deltaTime)
            {
                if (brain.Target) Face(Toward(brain.Target.position));
                Pose("Phantom", Mathf.Lerp(0f, 0.12f, t / phantomWindUp));
                yield return null;
            }
            Pose("Phantom", 0.12f);
            SwingTrail(0.55f);
            yield return new WaitForSeconds(0.12f);

            Strike(phantomReach, 150f, phantomDamage, 0.4f);
            AbilityVfx.CleaveSlash(transform, phantomReach, 150f);
            PhantomTrail.Spawn(transform.position, transform.rotation, transform.position, phantomReach + 0.5f, 170f,
                eruptionDelay, eruptionDamage);
            yield return new WaitForSeconds(eruptionDelay + 0.25f);
            Relax();
            Finish(phantomCooldown);
        }

        void StopAllMoves()
        {
            StopAllCoroutines();
            if (shield) Destroy(shield);
            if (warning) Destroy(warning.gameObject);
            if (VeilActive) VeilDown();
        }

        void Cancel()
        {
            StopAllMoves();
            guarding = countering = false;
            Current = KnightMove.None;
        }
    }

    /// <summary>The reflected shot: chases its target, turning only so fast, so a late sidestep can shake it.</summary>
    public class HomingBolt : MonoBehaviour
    {
        const float Speed = 12f, TurnDegrees = 150f, Life = 3f;

        Health target;
        Vector3 fallback, direction;
        float damage, age;

        public static HomingBolt Fire(Vector3 from, Health target, Vector3 fallback, float damage)
        {
            var go = new GameObject("Reflected Bolt");
            go.transform.position = from;
            var bolt = go.AddComponent<HomingBolt>();
            bolt.target = target; bolt.fallback = fallback; bolt.damage = damage;
            bolt.direction = (bolt.Aim() - from).normalized;
            go.transform.rotation = Quaternion.LookRotation(bolt.direction);
            AbilityVfx.DressDarkBolt(go.transform);
            return bolt;
        }

        Vector3 Aim() => target && !target.IsDead ? target.transform.position + Vector3.up * 0.9f : fallback;

        void Update()
        {
            direction = Vector3.RotateTowards(direction, (Aim() - transform.position).normalized, TurnDegrees * Mathf.Deg2Rad * Time.deltaTime, 0);
            float step = Speed * Time.deltaTime;
            var next = transform.position + direction * step;
            if (target && !target.IsDead)
            {
                // Closest point of this frame's travel to the target's chest.
                var chest = Aim();
                var along = Mathf.Clamp(Vector3.Dot(chest - transform.position, direction), 0, step);
                if (Vector3.Distance(transform.position + direction * along, chest) < 0.65f)
                {
                    target.TakeDamage(damage, transform.position - direction);
                    Burst(chest);
                    return;
                }
            }
            foreach (var hit in Physics.RaycastAll(transform.position, direction, step, ~(1 << 2), QueryTriggerInteraction.Ignore))
                if (!hit.collider.GetComponentInParent<Health>()) { Burst(hit.point); return; } // wall or ground
            transform.position = next;
            transform.rotation = Quaternion.LookRotation(direction);
            age += Time.deltaTime;
            if (age > Life) Burst(transform.position);
        }

        void Burst(Vector3 at)
        {
            AbilityVfx.Sparks(at, new Color(0.7f, 0.15f, 1f), 30);
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Tectonic Slam's aftermath: spikes erupt in sequence along a line, then the ground stays corrupted and
    /// keeps hurting whatever stands on it.
    /// </summary>
    public class CorruptedGround : MonoBehaviour
    {
        const float TravelTime = 0.5f, TickEvery = 0.5f;
        const int Clusters = 5;

        Vector3 start, direction;
        float length, width, eruptDamage, tickDamage, duration, age;
        GroundStrip stain;
        readonly Mesh[] rockMeshes = new Mesh[3];
        readonly List<Transform> rocks = new List<Transform>();
        readonly List<Vector3> sizes = new List<Vector3>();
        readonly List<Vector3> ground = new List<Vector3>();
        readonly List<float> births = new List<float>();
        readonly HashSet<Health> erupted = new HashSet<Health>();
        readonly Dictionary<Health, float> nextTick = new Dictionary<Health, float>();
        int announced;

        public static CorruptedGround Spawn(Vector3 start, Vector3 direction, float length, float width,
            float eruptDamage, float tickDamage, float duration)
        {
            var go = new GameObject("Corrupted Ground");
            go.transform.position = start;
            var g = go.AddComponent<CorruptedGround>();
            g.start = start; g.direction = direction; g.length = length; g.width = width;
            g.eruptDamage = eruptDamage; g.tickDamage = tickDamage; g.duration = duration;
            g.stain = GroundStrip.Create("Corruption Stain", new Color(0.2f, 0f, 0.32f, 0.9f), new Color(0.75f, 0.1f, 1f, 0.9f));
            var material = Resources.Load<Material>("KnightRock");
            for (int i = 0; i < g.rockMeshes.Length; i++) g.rockMeshes[i] = LowPoly.Rock(i + 1);

            var across = Vector3.Cross(Vector3.up, direction);
            float height = start.y;
            for (int c = 0; c < Clusters; c++)
            {
                float along = (c + 0.5f) / Clusters * length;
                var centre = start + direction * along;
                height = AbilityTargets.GroundHeight(centre, height);
                centre.y = height;
                // One big boulder with smaller ones around it; each cluster a little bigger than the last.
                float grow = Mathf.Lerp(0.8f, 1.2f, c / (Clusters - 1f));
                for (int k = 0; k < 4; k++)
                {
                    bool main = k == 0;
                    var offset = main ? Vector3.zero
                        : across * Random.Range(0.25f, 0.5f) * width * (k % 2 == 0 ? 1f : -1f) + direction * Random.Range(-0.8f, 0.8f);
                    var size = Vector3.one * grow * (main ? Random.Range(1f, 1.15f) : Random.Range(0.35f, 0.6f));
                    var rock = new GameObject("Rock");
                    rock.transform.SetParent(go.transform, true);
                    rock.transform.position = centre + offset;
                    rock.transform.rotation = Quaternion.AngleAxis(Random.Range(8f, 24f), across)
                        * Quaternion.Euler(Random.Range(-10f, 10f), Random.Range(0f, 360f), Random.Range(-10f, 10f));
                    rock.transform.localScale = Vector3.zero;
                    rock.AddComponent<MeshFilter>().sharedMesh = g.rockMeshes[Random.Range(0, g.rockMeshes.Length)];
                    rock.AddComponent<MeshRenderer>().sharedMaterial = material;
                    g.rocks.Add(rock.transform);
                    g.sizes.Add(size);
                    g.ground.Add(centre + offset);
                    g.births.Add(c / (float)(Clusters - 1) * TravelTime);
                }
            }
            return g;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= duration) { Destroy(gameObject); return; }
            float front = Mathf.Clamp01(age / TravelTime) * length;
            float fade = Mathf.Clamp01((duration - age) / 0.7f);
            stain.Set(start, direction, Mathf.Max(0.1f, front), width, fade * (0.85f + 0.15f * Mathf.Sin(age * 9f)));

            // Each cluster bursts out as the shockwave reaches it, and sinks away at the end.
            while (announced < Clusters && age >= announced / (float)(Clusters - 1) * TravelTime)
            {
                var at = ground[announced * 4];
                AbilityVfx.Sparks(at + Vector3.up * 0.4f, new Color(0.75f, 0.2f, 1f), 18);
                AbilityVfx.Sparks(at + Vector3.up * 0.2f, new Color(0.45f, 0.35f, 0.5f), 14);
                announced++;
            }
            for (int i = 0; i < rocks.Count; i++)
            {
                float alive = age - births[i];
                if (alive < 0) continue;
                float pop = alive < 0.12f ? alive / 0.12f * 1.25f : Mathf.Lerp(1.25f, 1f, (alive - 0.12f) / 0.15f);
                rocks[i].localScale = sizes[i] * Mathf.Max(0, pop);
                rocks[i].position = ground[i] + Vector3.down * ((1f - fade) * sizes[i].y);
            }

            foreach (var victim in AbilityTargets.Within(start + direction * length * 0.5f, length * 0.5f + width))
            {
                var feet = victim.transform.position;
                if (!GroundStrip.Contains(feet, start, direction, front, width)) continue;
                if (Mathf.Abs(feet.y - AbilityTargets.GroundHeight(feet, start.y)) > 0.55f) continue; // in the air
                if (age <= TravelTime + 0.15f)
                {
                    if (erupted.Add(victim)) { victim.TakeDamage(eruptDamage, feet - direction); nextTick[victim] = Time.time + TickEvery; }
                }
                else if (!nextTick.TryGetValue(victim, out var time) || Time.time >= time)
                {
                    nextTick[victim] = Time.time + TickEvery;
                    victim.TakeDamage(tickDamage, feet + Vector3.down);
                }
            }
        }

        void OnDestroy()
        {
            if (stain) Destroy(stain.gameObject);
            foreach (var mesh in rockMeshes) if (mesh) Destroy(mesh);
        }
    }

    /// <summary>The glowing crescent a Phantom Cleave leaves hanging in the air, which then explodes.</summary>
    public class PhantomTrail : MonoBehaviour
    {
        Vector3 source;
        float reach, arc, delay, damage, age;
        readonly List<Transform> bands = new List<Transform>();
        readonly List<Vector3> bandSizes = new List<Vector3>();
        GroundShape mark;
        Material material;
        Mesh block, core;

        void Block(Mesh mesh, Vector3 at, Quaternion turn, Vector3 size)
        {
            var go = new GameObject("Phantom Block");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at; go.transform.localRotation = turn; go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            bands.Add(go.transform); bandSizes.Add(size);
        }

        public static PhantomTrail Spawn(Vector3 position, Quaternion facing, Vector3 source, float reach, float arc, float delay, float damage)
        {
            var go = new GameObject("Phantom Trail");
            go.transform.SetPositionAndRotation(position, facing);
            var trail = go.AddComponent<PhantomTrail>();
            trail.source = source; trail.reach = reach; trail.arc = arc; trail.delay = delay; trail.damage = damage;
            trail.material = AbilityVfx.NewGlow(false, 1.5f, 1f);
            trail.block = LowPoly.Sphere(0, 0.5f, new Color(0.55f, 0.04f, 1f, 0.9f).linear);
            trail.core = LowPoly.Sphere(0, 0.5f, new Color(1f, 0.45f, 1f, 1f).linear);
            const int blocks = 13;
            for (int i = 0; i < blocks; i++)
            {
                float t = i / (blocks - 1f), angle = Mathf.Lerp(-arc / 2, arc / 2, t);
                float size = Mathf.Sin(Mathf.Lerp(0.12f, 0.88f, t) * Mathf.PI); // thick in the middle, thin at the tips
                var dir = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                var at = dir * reach * 0.78f + Vector3.up * (0.65f + 0.55f * t);
                var turn = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, 18f);
                trail.Block(trail.block, at, turn, new Vector3(reach * 0.34f, 0.12f + 0.22f * size, 0.2f * size + 0.06f));
                trail.Block(trail.core, at + dir * 0.09f, turn, new Vector3(reach * 0.26f, 0.05f + 0.09f * size, 0.1f));
            }
            trail.mark = GroundShape.Create("Eruption Mark", false, new Color(0.7f, 0f, 1f, 0f),
                new Color(0.7f, 0.05f, 1f, 0.15f), new Color(0.9f, 0.35f, 1f, 0.7f), new Color(0.8f, 0.2f, 1f, 0f));
            return trail;
        }

        void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / delay);
            // Hangs there, trembling and brightening, so there is time to stay back.
            material.SetFloat("_Intensity", Mathf.Lerp(1f, 2.4f, t * t));
            for (int i = 0; i < bands.Count; i++)
                bands[i].localScale = bandSizes[i] * (Mathf.Min(1f, age / 0.1f) + 0.22f * Mathf.Sin(age * 38f + i * 1.7f) * t);
            mark.Set(transform.position, 0.3f, reach, 0.4f + 0.6f * t);
            if (age >= delay) Erupt();
        }

        void Erupt()
        {
            foreach (var victim in AbilityTargets.Within(transform.position, reach))
            {
                var to = victim.transform.position - transform.position; to.y = 0;
                if (to.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, to) > arc * 0.5f) continue;
                victim.TakeDamage(damage, source);
                AbilityTargets.Shove(victim, to.normalized * 1.6f);
            }
            AbilityVfx.CleaveSlash(transform, reach, arc);
            AbilityVfx.Shatter(transform.position + transform.forward * reach * 0.5f + Vector3.up * 0.8f, reach);
            for (int i = 0; i < 7; i++)
            {
                var at = transform.position + transform.rotation * Quaternion.Euler(0, Mathf.Lerp(-arc / 2, arc / 2, i / 6f), 0) * Vector3.forward * reach * 0.75f;
                AbilityVfx.Sparks(at + Vector3.up * 0.6f, new Color(0.85f, 0.3f, 1f), 16);
            }
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (mark) Destroy(mark.gameObject);
            if (material) Destroy(material);
            if (block) Destroy(block);
            if (core) Destroy(core);
        }
    }
}
