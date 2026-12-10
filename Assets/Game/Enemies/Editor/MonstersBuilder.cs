using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods.EditorTools
{
    /// <summary>
    /// Builds the six monster prefabs (Lich, Rock Golem and four dragons): Animator controllers whose clips carry
    /// animation events, the Animation Event Bridge, the ability director and every ability with tuned values.
    /// Menu: Combat Gods / Enemies / Build Monster Pack. Safe to re-run.
    /// </summary>
    public static class MonstersBuilder
    {
        const string Root = "Assets/Game/Enemies";
        const string ClipDir = Root + "/Monsters/Clips";
        const string CtrlDir = Root + "/Monsters";

        // ------------------------------------------------------------------ clip lookup & event copies

        static string Norm(string s) => s.Replace(" ", "").Replace("_", "").ToLowerInvariant();

        static AnimationClip FindClip(string folder, string name)
        {
            foreach (var guid in AssetDatabase.FindAssets("", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".fbx") && !path.EndsWith(".anim")) continue;
                if (Norm(Path.GetFileNameWithoutExtension(path)) != Norm(name)) continue;
                if (path.EndsWith(".anim")) return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview")) return c;
            }
            throw new FileNotFoundException($"Clip '{name}' not found under {folder}");
        }

        /// <summary>Copies the clip to an editable .anim asset and stamps animation events (fraction of the clip, key) on it.</summary>
        // Clips already made during this build. Several states can share one clip (idle in locomotion and strafe, a
        // basic attack and an ability), so a second request reuses the asset and adds its events instead of
        // deleting it, which would leave the first state with no animation.
        static readonly Dictionary<string, AnimationClip> prepared = new Dictionary<string, AnimationClip>();

        static AnimationClip Prepare(string owner, string folder, string name, bool loop, params (float at, string key)[] events)
        {
            var path = $"{ClipDir}/{owner}_{Norm(name)}.anim";
            if (prepared.TryGetValue(path, out var existing) && existing)
            {
                var merged = new List<AnimationEvent>(AnimationUtility.GetAnimationEvents(existing));
                foreach (var e in events)
                    if (!merged.Exists(x => x.stringParameter == e.key))
                        merged.Add(new AnimationEvent { functionName = "AE", stringParameter = e.key, time = Mathf.Clamp01(e.at) * existing.length });
                merged.Sort((x, y) => x.time.CompareTo(y.time));
                AnimationUtility.SetAnimationEvents(existing, merged.ToArray());
                EditorUtility.SetDirty(existing);
                return existing;
            }
            var src = FindClip(folder, name);
            Directory.CreateDirectory(ClipDir);
            AssetDatabase.DeleteAsset(path);
            var copy = UnityEngine.Object.Instantiate(src);
            copy.name = $"{owner}_{name}";
            var settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.loopTime = loop; copy.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            var list = new List<AnimationEvent>();
            foreach (var e in events)
                list.Add(new AnimationEvent { functionName = "AE", stringParameter = e.key, time = Mathf.Clamp01(e.at) * copy.length });
            AnimationUtility.SetAnimationEvents(copy, list.ToArray());
            AssetDatabase.CreateAsset(copy, path);
            prepared[path] = copy;
            return copy;
        }

        // ------------------------------------------------------------------ controller construction

        class Ctl
        {
            public AnimatorController c;
            public AnimatorStateMachine sm;
            public AnimatorState loco, hover;
            public bool flying;
            readonly List<AnimatorState> oneShots = new List<AnimatorState>();

            public Ctl(string name)
            {
                Directory.CreateDirectory(CtrlDir);
                var path = $"{CtrlDir}/{name}.controller";
                AssetDatabase.DeleteAsset(path);
                c = AnimatorController.CreateAnimatorControllerAtPath(path);
                sm = c.layers[0].stateMachine;
                c.AddParameter("Speed", AnimatorControllerParameterType.Float);
                c.AddParameter("Dead", AnimatorControllerParameterType.Bool);
                c.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
                c.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
                c.AddParameter("Attack2", AnimatorControllerParameterType.Trigger);
                c.AddParameter("WalkSpeed", AnimatorControllerParameterType.Float);
                foreach (var p in c.parameters) if (p.name == "WalkSpeed") { }
                var ps = c.parameters; ps[Array.FindIndex(ps, x => x.name == "WalkSpeed")].defaultFloat = 1f; c.parameters = ps;
            }

            public void Param(string n, AnimatorControllerParameterType t) { if (Array.FindIndex(c.parameters, x => x.name == n) < 0) c.AddParameter(n, t); }

            public void Locomotion(AnimationClip idle, AnimationClip walk, float walkSpeed, AnimationClip run, float runSpeed)
            {
                loco = sm.AddState("Locomotion"); sm.defaultState = loco;
                var tree = new BlendTree { name = "Locomotion", blendParameter = "Speed", useAutomaticThresholds = false };
                AssetDatabase.AddObjectToAsset(tree, c);
                tree.AddChild(idle, 0); tree.AddChild(walk, walkSpeed);
                if (run) tree.AddChild(run, runSpeed);
                loco.motion = tree;
                loco.speedParameterActive = true; loco.speedParameter = "WalkSpeed";
            }

            void Leave(AnimatorState s, float exitTime, string whileFlying = null)
            {
                if (hover != null && s != hover)
                {
                    var up = s.AddTransition(hover); up.hasExitTime = exitTime >= 0; up.exitTime = Mathf.Max(0, exitTime); up.duration = 0.12f;
                    up.AddCondition(AnimatorConditionMode.If, 0, "Fly");
                }
                var t = s.AddTransition(loco); t.hasExitTime = exitTime >= 0; t.exitTime = Mathf.Max(0, exitTime); t.duration = 0.12f;
                if (hover != null) t.AddCondition(AnimatorConditionMode.IfNot, 0, "Fly");
            }

            /// <summary>A clip fired by a trigger from anywhere, returning to idle (or hovering).</summary>
            public AnimatorState Shot(string state, string trigger, AnimationClip clip, float exit = 0.92f, float blend = 0.08f)
            {
                Param(trigger, AnimatorControllerParameterType.Trigger);
                var s = sm.AddState(state); s.motion = clip;
                var any = sm.AddAnyStateTransition(s); any.hasExitTime = false; any.duration = blend; any.canTransitionToSelf = false;
                any.AddCondition(AnimatorConditionMode.If, 0, trigger);
                any.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                Leave(s, exit);
                oneShots.Add(s);
                return s;
            }

            /// <summary>A looping clip held while a bool is on.</summary>
            public AnimatorState Hold(string state, string boolName, AnimationClip clip, float blend = 0.15f)
            {
                Param(boolName, AnimatorControllerParameterType.Bool);
                var s = sm.AddState(state); s.motion = clip;
                var any = sm.AddAnyStateTransition(s); any.hasExitTime = false; any.duration = blend; any.canTransitionToSelf = false;
                any.AddCondition(AnimatorConditionMode.If, 0, boolName);
                any.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                var back = s.AddTransition(loco); back.hasExitTime = false; back.duration = 0.2f;
                back.AddCondition(AnimatorConditionMode.IfNot, 0, boolName);
                return s;
            }

            public void Strafe(AnimationClip left, AnimationClip right, AnimationClip idle)
            {
                Param("Strafe", AnimatorControllerParameterType.Bool); Param("StrafeX", AnimatorControllerParameterType.Float);
                var s = sm.AddState("Strafe");
                var tree = new BlendTree { name = "Strafe", blendParameter = "StrafeX", useAutomaticThresholds = false };
                AssetDatabase.AddObjectToAsset(tree, c);
                tree.AddChild(left, -1); tree.AddChild(idle, 0); tree.AddChild(right, 1);
                s.motion = tree;
                var any = sm.AddAnyStateTransition(s); any.hasExitTime = false; any.duration = 0.2f; any.canTransitionToSelf = false;
                any.AddCondition(AnimatorConditionMode.If, 0, "Strafe"); any.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                var back = s.AddTransition(loco); back.hasExitTime = false; back.duration = 0.2f;
                back.AddCondition(AnimatorConditionMode.IfNot, 0, "Strafe");
            }

            /// <summary>Take-off, hover, glide and landing, driven by the FlightController's Fly and Glide bools.</summary>
            public void Flight(AnimationClip takeOff, AnimationClip hoverClip, AnimationClip glide, AnimationClip land)
            {
                flying = true;
                Param("Fly", AnimatorControllerParameterType.Bool); Param("Glide", AnimatorControllerParameterType.Bool);
                hover = sm.AddState("Hover"); hover.motion = hoverClip;
                var off = sm.AddState("TakeOff"); off.motion = takeOff;
                var gl = sm.AddState("Glide"); gl.motion = glide;
                var ld = sm.AddState("Land"); ld.motion = land;

                var start = sm.AddAnyStateTransition(off); start.hasExitTime = false; start.duration = 0.1f; start.canTransitionToSelf = false;
                start.AddCondition(AnimatorConditionMode.If, 0, "Fly"); start.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                start.AddCondition(AnimatorConditionMode.IfNot, 0, "Glide");
                var toHover = off.AddTransition(hover); toHover.hasExitTime = true; toHover.exitTime = 0.95f; toHover.duration = 0.15f;
                toHover.AddCondition(AnimatorConditionMode.IfNot, 0, "Glide");
                var toGlideEarly = off.AddTransition(gl); toGlideEarly.hasExitTime = false; toGlideEarly.duration = 0.2f;
                toGlideEarly.AddCondition(AnimatorConditionMode.If, 0, "Glide");

                var g1 = hover.AddTransition(gl); g1.hasExitTime = false; g1.duration = 0.2f; g1.AddCondition(AnimatorConditionMode.If, 0, "Glide");
                var g2 = gl.AddTransition(hover); g2.hasExitTime = false; g2.duration = 0.2f; g2.AddCondition(AnimatorConditionMode.IfNot, 0, "Glide");
                foreach (var from in new[] { hover, gl, off })
                {
                    var l = from.AddTransition(ld); l.hasExitTime = false; l.duration = 0.2f;
                    l.AddCondition(AnimatorConditionMode.IfNot, 0, "Fly");
                }
                var done = ld.AddTransition(loco); done.hasExitTime = true; done.exitTime = 0.95f; done.duration = 0.15f;
                var again = ld.AddTransition(off); again.hasExitTime = false; again.duration = 0.1f; again.AddCondition(AnimatorConditionMode.If, 0, "Fly");
                // The one-shot states built later also return to hover while flying (Leave handles that).
            }

            public void Finish(AnimationClip hit, AnimationClip die)
            {
                var h = sm.AddState("Hit"); h.motion = hit;
                var anyHit = sm.AddAnyStateTransition(h); anyHit.hasExitTime = false; anyHit.duration = 0.05f; anyHit.canTransitionToSelf = true;
                anyHit.AddCondition(AnimatorConditionMode.If, 0, "Hit");
                Leave(h, 0.85f);
                var d = sm.AddState("Die"); d.motion = die;
                var anyDie = sm.AddAnyStateTransition(d); anyDie.hasExitTime = false; anyDie.duration = 0.05f; anyDie.canTransitionToSelf = false;
                anyDie.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            }
        }

        // ------------------------------------------------------------------ prefab construction

        static T Add<T>(GameObject go, Action<T> set = null) where T : Component
        {
            var c = go.GetComponent<T>() ? go.GetComponent<T>() : go.AddComponent<T>();
            set?.Invoke(c);
            return c;
        }

        static GameObject Body(string name, string modelPath, AnimatorController ctrl, float targetHeight, float radius,
            float hp, float speed, float holdRange, float eyeHeight, bool flier, out Animator animator)
        {
            var root = new GameObject(name);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
            EnemyBuilder.MakeUrpRenderers(model, name);

            // Fit the model to its intended height, standing on the ground.
            var bounds = new Bounds(); bool first = true;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            { var b = r.sharedMesh ? r.sharedMesh.bounds : r.localBounds; var wb = TransformBounds(r.transform, b); if (first) { bounds = wb; first = false; } else bounds.Encapsulate(wb); }
            float h = Mathf.Max(0.1f, bounds.size.y);
            model.transform.localScale = model.transform.localScale * (targetHeight / h);
            Debug.Log($"{name}: model height {h:F2} scaled to {targetHeight:F2}");

            animator = model.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = ctrl; animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.gameObject.AddComponent<EnemyAnimationEventBridge>();

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = radius; agent.height = targetHeight; agent.baseOffset = 0; agent.acceleration = 14; agent.angularSpeed = 360;
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = radius; col.height = targetHeight; col.center = new Vector3(0, targetHeight / 2f, 0);
            root.AddComponent<Health>().maxHealth = hp;
            var brain = root.AddComponent<EnemyBrain>();
            brain.animator = animator; brain.moveSpeed = speed; brain.attackRange = holdRange; brain.eyeHeight = eyeHeight;
            brain.sightRange = 16f; brain.loseSightRange = 22f;
            var director = root.AddComponent<EnemyAbilityDirector>(); director.abilitiesReplaceBasicAttack = true;
            if (flier)
            {
                var f = root.AddComponent<FlightController>(); f.model = model.transform; f.body = col;
            }
            return root;
        }

        static Bounds TransformBounds(Transform t, Bounds local)
        {
            var c = t.TransformPoint(local.center); var b = new Bounds(c, Vector3.zero);
            foreach (var sx in new[] { -1, 1 }) foreach (var sy in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 })
                b.Encapsulate(t.TransformPoint(local.center + Vector3.Scale(local.extents, new Vector3(sx, sy, sz))));
            return b;
        }

        static void Ability<T>(GameObject go, string name, float cooldown, float min, float max, float weight, string trigger,
            float telegraph, float damage, float knock, Action<T> extra = null) where T : EnemyAbilityBase
        {
            var a = go.AddComponent<T>();
            a.abilityName = name; a.cooldown = cooldown; a.minRange = min; a.maxRange = max; a.weight = weight;
            a.trigger = trigger; a.telegraphSeconds = telegraph; a.damage = damage; a.knockback = knock;
            extra?.Invoke(a);
        }

        /// <summary>Close-range fallback attack, so the monster never just stands next to the player.</summary>
        static void Strike(GameObject go, float damage, float reach, float knock, string trigger, string hitKey,
            float comboChance, string comboTrigger, string comboKey, string vfx, float vfxScale, float flinchEvery)
        {
            Ability<EnemyMeleeStrike>(go, "Close Strike", 1.8f, 0f, reach + 0.6f, 3f, trigger, 0f, damage, knock, a =>
            {
                a.hitKey = hitKey; a.reach = reach; a.comboChance = comboChance; a.comboTrigger = comboTrigger; a.comboKey = comboKey;
                a.impactVfx = vfx; a.vfxScale = vfxScale; a.eventTimeout = 1.2f;
            });
            var d = go.GetComponent<EnemyAbilityDirector>(); d.flinchEvery = flinchEvery; d.gapBetweenAbilities = 0.45f;
            go.GetComponent<EnemyBrain>().hurtStun = 0.3f;
        }

        /// <summary>Circles the player (or backs off) between attacks instead of waiting in place.</summary>
        static void Reposition(GameObject go, float keepDistance, bool backOff, float maxRange, float cooldown, float weight)
        {
            Ability<EnemyReposition>(go, backOff ? "Back Off" : "Circle", cooldown, 0f, maxRange, weight, "", 0f, 0f, 0f, a =>
            { a.keepDistance = keepDistance; a.backOff = backOff; });
        }

        static string Save(GameObject root)
        {
            var path = $"{Root}/{root.name}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return path;
        }

        // ------------------------------------------------------------------ the six monsters

        [MenuItem("Combat Gods/Enemies/Build Monster Pack")]
        public static void Build()
        {
            prepared.Clear();
            var made = new List<(string label, string path)>();
            made.Add(("Lich", BuildLich()));
            made.Add(("Rock Golem", BuildGolem()));
            made.Add(("Nightmare Dragon", BuildNightmare()));
            made.Add(("Soul Eater Dragon", BuildSoulEater()));
            made.Add(("Terror Bringer Dragon", BuildTerror()));
            made.Add(("Usurper Dragon", BuildUsurper()));
            AssetDatabase.SaveAssets();
            AddToRoster(made);
            AssetDatabase.Refresh();
            Debug.Log("Built the monster pack: " + string.Join(", ", made.ConvertAll(m => m.label)));
        }

        static string BuildLich()
        {
            const string anims = "Assets/Mini Legion Lich PBR HP Polyart/Animations/Lich";
            var c = new Ctl("LichEnemy");
            c.Locomotion(Prepare("Lich", anims, "Idle", true), Prepare("Lich", anims, "Walk", true), 1.2f, Prepare("Lich", anims, "Run", true), 3f);
            c.Shot("Necrotic Bolt", "Attack", Prepare("Lich", anims, "Attack01", false, (0.45f, "launch")));
            c.Shot("Graveyard Zone", "Attack2", Prepare("Lich", anims, "Attack02", false, (0.35f, "begin")));
            c.Hold("Soul Siphon", "Siphon", Prepare("Lich", anims, "Victory", true));
            c.Finish(Prepare("Lich", anims, "GetHit", false), Prepare("Lich", anims, "Die", false));

            var root = Body("LichEnemy", "Assets/Mini Legion Lich PBR HP Polyart/Prefabs/FreeLichPBR.prefab", c.c, 2.0f, 0.45f, 80, 2.6f, 11f, 1.7f, false, out _);
            Ability<LichNecroticBolt>(root, "Necrotic Bolt", 3.8f, 3f, 20f, 1.5f, "Attack", 0.6f, 8f, 1.8f);
            Ability<LichGraveyardZone>(root, "Graveyard Zone", 10f, 4f, 20f, 1f, "Attack2", 1.5f, 14f, 3f);
            Ability<LichSoulSiphon>(root, "Soul Siphon", 14f, 0f, 40f, 2f, "Siphon", 0f, 0f, 0f, a => a.healPerSecond = 6f);
            Ability<LichKite>(root, "Kite", 4.5f, 0f, 6.5f, 6f, "", 0f, 0f, 0f);
            Strike(root, 6f, 2.8f, 3f, "Attack", "launch", 0f, "", "", "NecroticImpact", 0.6f, 1.5f);   // staff jab that shoves you off
            Reposition(root, 8f, true, 7f, 3f, 2f);
            var b = root.GetComponent<EnemyBrain>(); b.attackRange = 11f;
            return Save(root);
        }

        static string BuildGolem()
        {
            const string anims = "Assets/Mini Legion Rock Golem PBR HP Polyart/Animations";
            var c = new Ctl("RockGolemEnemy");
            c.Locomotion(Prepare("Golem", anims, "Idle", true), Prepare("Golem", anims, "Walk", true), 1f, null, 0);
            c.Shot("Boulder Toss", "Attack", Prepare("Golem", anims, "Attack01", false, (0.28f, "grab"), (0.55f, "launch")));
            c.Shot("Seismic Slam", "Attack2", Prepare("Golem", anims, "Attack02", false, (0.55f, "impact")));
            c.Finish(Prepare("Golem", anims, "GetHit", false), Prepare("Golem", anims, "Die", false));

            var root = Body("RockGolemEnemy", "Assets/Mini Legion Rock Golem PBR HP Polyart/Prefabs/PBR_Golem.prefab", c.c, 3.0f, 0.9f, 210, 1.7f, 4.5f, 2.2f, false, out _);
            Ability<GolemSeismicSlam>(root, "Seismic Slam", 6.5f, 0f, 6f, 2f, "Attack2", 1.1f, 16f, 3f, a => a.ringDamage = 11f);
            Ability<GolemBoulderToss>(root, "Boulder Toss", 7.5f, 5f, 18f, 2f, "Attack", 0.8f, 15f, 2.5f);
            Add<GolemCrumblingArmor>(root, a => a.speedBonus = 1.10f);
            Strike(root, 10f, 4f, 3f, "Attack", "launch", 0.3f, "Attack2", "impact", "BoulderImpact", 0.8f, 3.5f);   // backhand, sometimes a stomp
            Reposition(root, 3.5f, false, 6f, 4f, 1f);
            root.GetComponent<Health>().armor = 1.2f;
            return Save(root);
        }

        static string BuildNightmare()
        {
            const string a = "Assets/FourEvilDragonsPBR/Animations/DragonNightMare";
            var c = new Ctl("NightmareDragonEnemy");
            c.Locomotion(Prepare("Nightmare", a, "idle01", true), Prepare("Nightmare", a, "walk", true), 1.4f, Prepare("Nightmare", a, "run", true), 4f);
            c.Shot("Horn", "Horn", Prepare("Nightmare", a, "Horn Attack", false, (0.42f, "gore")));
            c.Shot("Jump", "Jump", Prepare("Nightmare", a, "Jump", false));
            c.Shot("Claw", "Claw", Prepare("Nightmare", a, "Claw Attack", false, (0.4f, "claw")));
            c.Shot("Scream", "Scream", Prepare("Nightmare", a, "scream", false, (0.4f, "roar")));
            c.Shot("Attack", "Attack", Prepare("Nightmare", a, "Basic Attack", false, (0.4f, "hit")));
            c.Shot("Attack2", "Attack2", Prepare("Nightmare", a, "Basic Attack", false));
            c.Hold("Rush", "Rush", Prepare("Nightmare", a, "run", true));
            c.Hold("Guard", "Guard", Prepare("Nightmare", a, "defend", true));
            c.Strafe(Prepare("Nightmare", a, "walkLeft", true), Prepare("Nightmare", a, "walkRight", true), Prepare("Nightmare", a, "idle01", true));
            c.Finish(Prepare("Nightmare", a, "getHit", false), Prepare("Nightmare", a, "die", false));

            var root = Body("NightmareDragonEnemy", "Assets/FourEvilDragonsPBR/Prefab/DragonNightmare/Red.prefab", c.c, 2.4f, 0.9f, 195, 3.4f, 4f, 1.8f, false, out _);
            Ability<NightmareBullRush>(root, "Bull Rush & Gore", 10f, 7f, 20f, 2f, "Horn", 1.0f, 18f, 3f, a => { a.goreScale = 1f; a.contactDamageScale = 8f / 18f; });   // rush 8, gore 18
            Ability<NightmarePounce>(root, "Pounce Slam", 8.5f, 4f, 14f, 2f, "Jump", 0.9f, 15f, 3f, a => a.clawScale = 11f / 15f);   // pounce 15, claw 11
            Ability<NightmareRoar>(root, "Terrifying Roar", 15f, 0f, 14f, 1f, "Scream", 0f, 3f, 0f, a => { a.slowAmount = 0.6f; a.slowSeconds = 2.5f; });   // 40% slow
            Ability<NightmareIronScales>(root, "Iron Scales", 16f, 3f, 16f, 1f, "Guard", 0f, 0f, 0f);
            Strike(root, 9f, 4f, 2f, "Attack", "hit", 0.4f, "Attack2", "hit", "ClawImpact", 1f, 3f);
            Reposition(root, 4f, false, 7f, 3.5f, 1.5f);
            root.GetComponent<Health>().armor = 1.1f;
            return Save(root);
        }

        static string BuildSoulEater()
        {
            const string a = "Assets/FourEvilDragonsPBR/Animations/DragonSoulEater";
            var c = new Ctl("SoulEaterDragonEnemy");
            c.Locomotion(Prepare("SoulEater", a, "Idle", true), Prepare("SoulEater", a, "Walk", true), 1.4f, Prepare("SoulEater", a, "Run", true), 4f);
            c.Flight(Prepare("SoulEater", a, "Take Off", false), Prepare("SoulEater", a, "Fly Float", true), Prepare("SoulEater", a, "Fly Glide", true), Prepare("SoulEater", a, "Land", false));
            c.Shot("Air Fire", "AirFire", Prepare("SoulEater", a, "Fly Fireball Shoot", false, (0.4f, "fire")));
            c.Shot("Tail", "Tail", Prepare("SoulEater", a, "Tail Attack", false, (0.45f, "sweep")));
            c.Shot("Attack", "Attack", Prepare("SoulEater", a, "Basic Attack", false, (0.4f, "hit")));
            c.Shot("Attack2", "Attack2", Prepare("SoulEater", a, "Fireball Shoot", false));
            c.Finish(Prepare("SoulEater", a, "Get Hit", false), Prepare("SoulEater", a, "Die", false));

            var root = Body("SoulEaterDragonEnemy", "Assets/FourEvilDragonsPBR/Prefab/DragonSoulEater/Purple.prefab", c.c, 2.6f, 0.9f, 160, 3.2f, 9f, 2f, true, out _);
            Ability<SoulEaterBarrage>(root, "Soul Barrage", 9f, 5f, 22f, 2f, "AirFire", 0f, 8f, 2f, a => a.zoneTickDamage = 2f);
            Ability<SoulEaterWhipLash>(root, "Whip-Lash Punish", 6f, 0f, 6f, 8f, "Tail", 0f, 14f, 3.5f);
            Ability<SoulEaterSwoop>(root, "Swoop & Dive", 13f, 6f, 24f, 1.5f, "", 0f, 14f, 2.5f, a => { a.fireballDamage = 5f; a.zoneTickDamage = 2f; });
            Strike(root, 9f, 4f, 2f, "Attack", "hit", 0.3f, "Attack", "hit", "ClawImpact", 1f, 3f);
            Reposition(root, 5f, false, 8f, 3.5f, 1.5f);
            return Save(root);
        }

        static string BuildTerror()
        {
            const string a = "Assets/FourEvilDragonsPBR/Animations/DragonTerrorBringer";
            var c = new Ctl("TerrorBringerDragonEnemy");
            c.Locomotion(Prepare("Terror", a, "idle01", true), Prepare("Terror", a, "walk", true), 1.5f, Prepare("Terror", a, "Run", true), 4.5f);
            c.Flight(Prepare("Terror", a, "TakeOff", false, (0.5f, "gust")), Prepare("Terror", a, "FlyIdle", true), Prepare("Terror", a, "FlyGlide", true), Prepare("Terror", a, "Landing", false));
            c.Shot("Fly Attack", "AirAttack", Prepare("Terror", a, "FlyAttack", false, (0.3f, "strike")));
            c.Shot("Wing Claw", "Claw", Prepare("Terror", a, "AttackWingClaw", false, (0.45f, "claw")));
            c.Shot("Attack", "Attack", Prepare("Terror", a, "Basic Attack", false, (0.4f, "hit")));
            c.Shot("Attack2", "Attack2", Prepare("Terror", a, "Flame Attack", false));
            c.Finish(Prepare("Terror", a, "GetHit", false), Prepare("Terror", a, "die", false));

            var root = Body("TerrorBringerDragonEnemy", "Assets/FourEvilDragonsPBR/Prefab/DragonTerrorBringer/Green.prefab", c.c, 2.6f, 0.9f, 175, 3.8f, 6f, 2f, true, out _);
            Ability<TerrorFireRun>(root, "Strafing Fire Run", 10f, 6f, 24f, 2f, "", 0f, 8f, 2f, a => a.burnTickDamage = 2f);
            Ability<TerrorTalonDive>(root, "Aerial Talon Dive", 9.5f, 4f, 20f, 2f, "AirAttack", 0.9f, 14f, 3f, a => a.clawScale = 10f / 14f);   // dive 14, claw 10
            Ability<TerrorGaleGust>(root, "Gale Gust", 12f, 0f, 9f, 1.5f, "", 0f, 5f, 6f);
            Strike(root, 9f, 4f, 2f, "Attack", "hit", 0.3f, "Attack", "hit", "ClawImpact", 1f, 3f);
            Reposition(root, 4.5f, false, 8f, 3.5f, 1.5f);
            return Save(root);
        }

        static string BuildUsurper()
        {
            const string a = "Assets/FourEvilDragonsPBR/Animations/DragonUsurper";
            var c = new Ctl("UsurperDragonEnemy");
            c.Locomotion(Prepare("Usurper", a, "idle01", true), Prepare("Usurper", a, "Walk", true), 1.5f, Prepare("Usurper", a, "Run", true), 4f);
            c.Flight(Prepare("Usurper", a, "takeOff", false), Prepare("Usurper", a, "FlyIdle", true), Prepare("Usurper", a, "FlyGlide", true), Prepare("Usurper", a, "Land", false));
            c.Shot("Hand", "Hand", Prepare("Usurper", a, "attackHand", false, (0.45f, "hit1")));
            c.Shot("Mouth", "Mouth", Prepare("Usurper", a, "attackMouth", false, (0.4f, "hit2")));
            c.Shot("Flame", "Flame", Prepare("Usurper", a, "attackFlame", false, (0.3f, "flame")));
            c.Shot("Air Flame", "AirFlame", Prepare("Usurper", a, "FlyFlame", false));
            c.Shot("Scream", "Scream", Prepare("Usurper", a, "Scream", false, (0.4f, "roar")));
            c.Shot("Attack", "Attack", Prepare("Usurper", a, "attackHand", false));
            c.Shot("Attack2", "Attack2", Prepare("Usurper", a, "attackMouth", false));
            c.Hold("Sleep", "Sleep", Prepare("Usurper", a, "Sleep", true));
            c.Finish(Prepare("Usurper", a, "getHit", false), Prepare("Usurper", a, "Die", false));

            var root = Body("UsurperDragonEnemy", "Assets/FourEvilDragonsPBR/Prefab/DragonUsurper/Black.prefab", c.c, 4.0f, 1.5f, 360, 3.2f, 5f, 3f, true, out _);
            Ability<UsurperCleaveBite>(root, "Cleave & Bite", 5.5f, 0f, 6f, 3f, "Hand", 0f, 13f, 3.5f, a => a.biteDamage = 19f);
            Ability<UsurperGroundInferno>(root, "Sweeping Inferno", 12f, 2f, 12f, 2f, "Flame", 1.2f, 12f, 2f, a => a.burnTickDamage = 2f);
            Ability<UsurperAirInferno>(root, "Inferno Carpet Bomb", 16f, 3f, 20f, 1.5f, "AirFlame", 1.6f, 14f, 2.5f, a => a.unlockBelowHealth = 0.65f);
            Add<UsurperAmbush>(root, a => a.attackSpeedBonus = 1.15f);
            Strike(root, 11f, 5f, 2.5f, "Attack", "hit1", 0.4f, "Attack2", "hit2", "SlashCrimson", 1.2f, 4.5f);   // claw, often followed by a snap
            Reposition(root, 5f, false, 8f, 4f, 1f);
            root.GetComponent<Health>().armor = 1.3f;
            return Save(root);
        }

        // ------------------------------------------------------------------ arena roster

        static void AddToRoster(List<(string label, string path)> made)
        {
            var roster = Resources.Load<ArenaRoster>("ArenaRoster");
            if (!roster) { Debug.LogWarning("ArenaRoster asset not found; spawn the monsters from their prefabs instead."); return; }
            var list = new List<ArenaRoster.Entry>(roster.enemies);
            foreach (var m in made)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(m.path).GetComponent<EnemyBrain>();
                list.RemoveAll(e => e.label == m.label);
                list.Add(new ArenaRoster.Entry { label = m.label, prefab = prefab });
            }
            roster.enemies = list.ToArray();
            EditorUtility.SetDirty(roster);
            AssetDatabase.SaveAssets();
        }
    }
}
