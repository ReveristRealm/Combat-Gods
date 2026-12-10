using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CombatGods.EditorTools
{
    /// <summary>
    /// Rebuilds the enemy animator controllers + prefabs from the Monster DUO pack, and the test arena.
    /// Menu: Combat Gods / Enemies / ...
    /// </summary>
    public static class EnemyBuilder
    {
        const string Root = "Assets/Game/Enemies";
        const string PackAnims = "Assets/RPG Monster DUO PBR Polyart/Animations";
        const string PackPrefabs = "Assets/RPG Monster DUO PBR Polyart/Prefabs/PBRDefault";

        static AnimationClip Clip(string type, string name)
        {
            var path = $"{PackAnims}/{type}/{name}_{type}_Anim.fbx";
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) return c;
            throw new FileNotFoundException("Clip not found: " + path);
        }

        static AnimatorController BuildController(string type, float walk, float run)
        {
            var path = $"{Root}/{type}Enemy.controller";
            AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Attack2", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            var sm = c.layers[0].stateMachine;

            var loco = sm.AddState("Locomotion"); sm.defaultState = loco;
            var tree = new BlendTree { name = "Locomotion", blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(tree, c);
            tree.AddChild(Clip(type, "IdleBattle"), 0);
            tree.AddChild(Clip(type, "Walk"), walk);
            tree.AddChild(Clip(type, "Run"), run);
            loco.motion = tree;

            var attack = sm.AddState("Attack"); attack.motion = Clip(type, "Attack01");
            var attack2 = sm.AddState("Attack2"); attack2.motion = Clip(type, "Attack02");
            AddHeavy(loco, attack2);
            var hit = sm.AddState("Hit"); hit.motion = Clip(type, "GetHit");
            var die = sm.AddState("Die"); die.motion = Clip(type, "Die");

            var toAttack = loco.AddTransition(attack); toAttack.hasExitTime = false; toAttack.duration = 0.1f;
            toAttack.AddCondition(AnimatorConditionMode.If, 0, "Attack");
            var fromAttack = attack.AddTransition(loco); fromAttack.hasExitTime = true; fromAttack.exitTime = 0.9f; fromAttack.duration = 0.1f;

            var anyHit = sm.AddAnyStateTransition(hit); anyHit.hasExitTime = false; anyHit.duration = 0.05f; anyHit.canTransitionToSelf = true;
            anyHit.AddCondition(AnimatorConditionMode.If, 0, "Hit");
            var fromHit = hit.AddTransition(loco); fromHit.hasExitTime = true; fromHit.exitTime = 0.85f; fromHit.duration = 0.1f;

            var anyDie = sm.AddAnyStateTransition(die); anyDie.hasExitTime = false; anyDie.duration = 0.05f; anyDie.canTransitionToSelf = false;
            anyDie.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            return c;
        }

        static void AddHeavy(AnimatorState loco, AnimatorState heavy)
        {
            var to = loco.AddTransition(heavy); to.hasExitTime = false; to.duration = 0.1f;
            to.AddCondition(AnimatorConditionMode.If, 0, "Attack2");
            var back = heavy.AddTransition(loco); back.hasExitTime = true; back.exitTime = 0.9f; back.duration = 0.1f;
        }

        static GameObject BuildPrefab(string type, AnimatorController controller, float hp, float speed,
            float damage, float range, float windup, float duration, float cooldown, float scale, float radius, float height)
        {
            var path = $"{Root}/{type}Enemy.prefab";
            var root = new GameObject(type + "Enemy");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>($"{PackPrefabs}/{type}PBR.prefab"));
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * scale;
            MakeUrpRenderers(model, type);
            var animator = model.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = radius; agent.height = height; agent.baseOffset = 0;
            agent.acceleration = 14; agent.angularSpeed = 360;
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = radius; col.height = height; col.center = new Vector3(0, height / 2, 0);
            var health = root.AddComponent<Health>(); health.maxHealth = hp;
            var brain = root.AddComponent<EnemyBrain>();
            brain.animator = animator; brain.moveSpeed = speed; brain.attackDamage = damage;
            brain.attackRange = range; brain.attackWindup = windup; brain.attackDuration = duration; brain.attackCooldown = cooldown;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        [MenuItem("Combat Gods/Enemies/Rebuild Enemy Prefabs")]
        public static void BuildPrefabs()
        {
            Directory.CreateDirectory(Root);
            AssetDatabase.Refresh();
            // Slime: fast, fragile, weak bites.  Turtle: slow, tanky, heavy hits.
            var slimeCtrl = BuildController("Slime", 1.5f, 3.5f);
            BuildPrefab("Slime", slimeCtrl, hp: 36, speed: 3.2f, damage: 6, range: 1.5f, windup: 0.4f, duration: 0.9f, cooldown: 1.3f, scale: 1f, radius: 0.5f, height: 1f);
            var turtleCtrl = BuildController("TurtleShell", 1f, 2.5f);
            BuildPrefab("TurtleShell", turtleCtrl, hp: 105, speed: 2f, damage: 12, range: 2f, windup: 0.6f, duration: 1.3f, cooldown: 2.2f, scale: 1f, radius: 0.7f, height: 1.4f);
            AssetDatabase.SaveAssets();
            ApplyAbilities();
            Debug.Log("Enemy prefabs rebuilt in " + Root);
        }

        // ---------------------------------------------------------------- Abilities
        static void EditPrefab(string path, System.Action<GameObject> change)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try { change(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static T Ensure<T>(GameObject go) where T : Component => go.TryGetComponent<T>(out var c) ? c : go.AddComponent<T>();

        /// <summary>
        /// States the Knight's abilities play by name. The warcry uses the victory pose: the pack's level-up
        /// clip lifts the helmet and weapons off this model.
        /// </summary>
        static void AddKnightPoses(AnimatorController c)
        {
            var sm = c.layers[0].stateMachine;
            AnimatorState Find(string name)
            {
                foreach (var child in sm.states) if (child.state.name == name) return child.state;
                return null;
            }
            var cry = Find("Warcry");
            if (cry != null)
            {
                var clip = HeroClip("Victory_Battle_SwordAndShield.fbx");
                cry.motion = clip; cry.speed = Mathf.Max(0.5f, clip.length / 1.4f);
            }
            void Add(string name, string clip, bool returns, float speed)
            {
                if (Find(name) != null) return;
                var state = sm.AddState(name); state.motion = HeroClip(clip); state.speed = speed;
                if (!returns) return;
                var back = state.AddTransition(sm.defaultState); back.hasExitTime = true; back.exitTime = 0.95f; back.duration = 0.15f;
            }
            Add("Guard", "Defend_SwordAndShield.fbx", false, 1f);        // held until the ability leaves it
            Add("Counter", "Attack01_SwordAndShiled.fbx", true, 1.5f);
            Add("Lunge", "Attack02_SwordAndShiled.fbx", false, 1f);      // stays extended after the thrust
            Add("Slam", "Attack03_SwordAndShiled.fbx", true, 1f);
            Add("Phantom", "Attack04_SwordAndShiled.fbx", true, 1f);
            EditorUtility.SetDirty(c);
        }

        static bool HasParameter(AnimatorController c, string name) => System.Array.Exists(c.parameters, x => x.name == name);

        /// <summary>Adds Mitosis / Warcry + Cleave / Fortify to whichever enemy prefabs exist. Safe to re-run.</summary>
        [MenuItem("Combat Gods/Enemies/Apply Abilities")]
        public static void ApplyAbilities()
        {
            var slime = $"{Root}/SlimeEnemy.prefab";
            var mini = $"{Root}/MiniSlimeEnemy.prefab";
            if (File.Exists(slime))
            {
                SlimeVisualsBuilder.Apply(slime); // before the copy, so the mini looks the same
                // Mini slime: a smaller, weaker, quicker copy that cannot split again.
                var root = PrefabUtility.LoadPrefabContents(slime);
                if (root.TryGetComponent<MitosisAbility>(out var old)) Object.DestroyImmediate(old);
                if (root.TryGetComponent<SlimeArtsAbility>(out var arts)) Object.DestroyImmediate(arts);
                Ensure<MiniSlimeAbility>(root);
                root.name = "MiniSlimeEnemy";
                root.transform.localScale = Vector3.one * 0.6f;
                root.GetComponent<Health>().maxHealth = 14;
                var b = root.GetComponent<EnemyBrain>();
                b.moveSpeed = 3.8f; b.attackDamage = 3; b.attackRange = 1.1f; b.heavyChance = 0; b.eyeHeight = 0.7f; b.wanderRadius = 4;
                PrefabUtility.SaveAsPrefabAsset(root, mini);
                PrefabUtility.UnloadPrefabContents(root);
                EditPrefab(slime, go =>
                {
                    var split = Ensure<MitosisAbility>(go);
                    split.miniPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(mini).GetComponent<EnemyBrain>();
                    split.spread = 2.2f; // wide enough that the minis land apart
                    Ensure<SlimeArtsAbility>(go);
                    go.GetComponent<EnemyBrain>().heavyChance = 0; // Acidic Siphon is the strong hit now
                });
                EditPrefab(mini, go => go.GetComponent<MiniSlimeAbility>().slimePrefab =
                    AssetDatabase.LoadAssetAtPath<GameObject>(slime).GetComponent<EnemyBrain>());
            }

            var knight = $"{Root}/CorruptedKnightEnemy.prefab";
            if (File.Exists(knight))
                EditPrefab(knight, go =>
                {
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go); // the retired passive speed aura
                    Ensure<WarcryAbility>(go); Ensure<KnightArtsAbility>(go);
                    Ensure<CleaveAbility>(go).cooldown = 11f; // one move among several now
                    go.GetComponent<EnemyBrain>().heavyChance = 0; // Vortex Cleave is its own move now
                });
            var knightController = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{Root}/CorruptedKnight/CorruptedKnight.controller");
            if (knightController && !HasParameter(knightController, "Warcry"))
            {
                knightController.AddParameter("Warcry", AnimatorControllerParameterType.Trigger);
                var sm = knightController.layers[0].stateMachine;
                var cry = sm.AddState("Warcry"); cry.motion = HeroClip("LevelUp_Battle_SwordAndShield.fbx");
                cry.speed = Mathf.Max(0.5f, ((AnimationClip)cry.motion).length / 1.4f); // fit the cast time
                var enter = sm.AddAnyStateTransition(cry); enter.hasExitTime = false; enter.duration = 0.1f; enter.canTransitionToSelf = false;
                enter.AddCondition(AnimatorConditionMode.If, 0, "Warcry");
                enter.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                var leave = cry.AddTransition(sm.defaultState); leave.hasExitTime = true; leave.exitTime = 0.92f; leave.duration = 0.1f;
                EditorUtility.SetDirty(knightController);
            }
            if (knightController) AddKnightPoses(knightController);

            var turtle = $"{Root}/TurtleShellEnemy.prefab";
            if (File.Exists(turtle))
            {
                EditPrefab(turtle, go =>
                {
                    Ensure<FortifyAbility>(go).duration = 4f;
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go); // the retired ground slam
                    Ensure<DreadnoughtSnapAbility>(go); Ensure<ThermalShockwaveAbility>(go);
                    go.GetComponent<EnemyBrain>().heavyChance = 0; // Dreadnought Snap is the heavy attack now
                });
                TurtleVisualsBuilder.Apply(turtle);
                var c = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{Root}/TurtleShellEnemy.controller");
                if (!HasParameter(c, "Fortified"))
                {
                    c.AddParameter("Fortified", AnimatorControllerParameterType.Bool);
                    var sm = c.layers[0].stateMachine;
                    var loco = sm.defaultState;
                    var hide = sm.AddState("HideInShell"); hide.motion = Clip("TurtleShell", "Defend");
                    var enter = sm.AddAnyStateTransition(hide); enter.hasExitTime = false; enter.duration = 0.15f; enter.canTransitionToSelf = false;
                    enter.AddCondition(AnimatorConditionMode.If, 0, "Fortified");
                    enter.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                    var leave = hide.AddTransition(loco); leave.hasExitTime = false; leave.duration = 0.2f;
                    leave.AddCondition(AnimatorConditionMode.IfNot, 0, "Fortified");
                    EditorUtility.SetDirty(c);
                }
                if (!HasParameter(c, "Flipped"))
                {
                    c.AddParameter("Flipped", AnimatorControllerParameterType.Bool);
                    var sm = c.layers[0].stateMachine;
                    var flipped = sm.AddState("Flipped"); flipped.motion = Clip("TurtleShell", "Dizzy");
                    var enter = sm.AddAnyStateTransition(flipped); enter.hasExitTime = false; enter.duration = 0.1f; enter.canTransitionToSelf = false;
                    enter.AddCondition(AnimatorConditionMode.If, 0, "Flipped");
                    enter.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                    var leave = flipped.AddTransition(sm.defaultState); leave.hasExitTime = false; leave.duration = 0.2f;
                    leave.AddCondition(AnimatorConditionMode.IfNot, 0, "Flipped");
                    EditorUtility.SetDirty(c);
                }
            }
            AssetDatabase.SaveAssets();
            if (File.Exists(knight)) KnightVisualsBuilder.Apply();
            ApplyBalance();
            Debug.Log("Enemy abilities applied.");
        }

        // ---------------------------------------------------------------- Balance
        /// <summary>
        /// The balance numbers for the older enemies, in one place. Every builder calls this at the end, so a rebuild
        /// keeps them; run it on its own after editing the values here.
        /// </summary>
        [MenuItem("Combat Gods/Enemies/Apply Balance (older enemies)")]
        public static void ApplyBalance()
        {
            void Edit(string name, System.Action<GameObject, Health, EnemyBrain> change)
            {
                var path = $"{Root}/{name}.prefab";
                if (File.Exists(path)) EditPrefab(path, go => change(go, go.GetComponent<Health>(), go.GetComponent<EnemyBrain>()));
            }

            Edit("MiniSlimeEnemy", (go, h, b) =>
            {
                h.maxHealth = 14; b.attackDamage = 3;
                if (go.TryGetComponent<MiniSlimeAbility>(out var a)) a.popDamage = 4;
            });
            Edit("SlimeEnemy", (go, h, b) =>
            {
                h.maxHealth = 36; b.attackDamage = 6; b.attackCooldown = 1.3f;
                if (go.TryGetComponent<MitosisAbility>(out var m)) m.impactDamage = 7;
                if (go.TryGetComponent<SlimeArtsAbility>(out var a))
                {
                    a.lungeDamage = 8; a.siphonDamage = 8;
                    a.healShare = 0.75f;   // 8 damage heals 6
                    a.attackSlow = 0.75f;  // 25% slower attacks
                }
            });
            Edit("BeholderEnemy", (go, h, b) =>
            {
                h.maxHealth = 55; b.attackDamage = 10;
                if (go.TryGetComponent<BeholderBeamAbility>(out var a)) a.stunDuration = 1.5f;
            });
            Edit("ChestMonsterEnemy", (go, h, b) =>
            {
                h.maxHealth = 75; b.attackDamage = 12; b.heavyDamageMultiplier = 19f / 12f;   // heavy 19
            });
            Edit("TurtleShellEnemy", (go, h, b) =>
            {
                h.maxHealth = 105; h.armor = 1.25f; b.attackDamage = 12; b.attackCooldown = 2.2f;
                if (go.TryGetComponent<FortifyAbility>(out var f)) f.spinDamage = 11;
                if (go.TryGetComponent<ThermalShockwaveAbility>(out var t)) t.damage = 16;
                if (go.TryGetComponent<DreadnoughtSnapAbility>(out var d)) d.damage = 20;
            });
            Edit("CorruptedKnightEnemy", (go, h, b) =>
            {
                h.maxHealth = 115; h.armor = 1.15f; b.attackDamage = 11;
                if (go.TryGetComponent<CleaveAbility>(out var c)) c.damageMultiplier = 17f / 11f;   // cleave 17
                if (go.TryGetComponent<KnightArtsAbility>(out var k))
                {
                    k.lungeDamage = 17; k.slamDamage = 14; k.corruptionTick = 2;
                    k.phantomDamage = 11; k.eruptionDamage = 16; k.counterDamage = 6;
                }
            });
            AssetDatabase.SaveAssets();
            Debug.Log("Older enemy balance applied.");
        }

        // ---------------------------------------------------------------- Corrupted Knight
        const string Hero = "Assets/RPG Tiny Hero Duo";
        const string HeroAnims = Hero + "/Animation/SwordAndShield";

        static AnimationClip HeroClip(string relative)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"{HeroAnims}/{relative}"))
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) return c;
            throw new FileNotFoundException("Clip not found: " + relative);
        }

        // The asset packs ship Standard-shader materials, which render magenta in this URP project.
        // This makes a URP/Lit copy (keeping textures) saved under Assets/Game/Enemies/Materials.
        static Material ToUrp(Material src, string name)
        {
            Directory.CreateDirectory($"{Root}/Materials");
            var path = $"{Root}/Materials/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            if (src != null)
            {
                if (src.HasProperty("_MainTex")) m.SetTexture("_BaseMap", src.GetTexture("_MainTex"));
                if (src.HasProperty("_Color")) m.SetColor("_BaseColor", src.GetColor("_Color"));
                if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap")) { m.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); m.EnableKeyword("_NORMALMAP"); }
                if (src.HasProperty("_MetallicGlossMap") && src.GetTexture("_MetallicGlossMap")) { m.SetTexture("_MetallicGlossMap", src.GetTexture("_MetallicGlossMap")); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                if (src.HasProperty("_Metallic")) m.SetFloat("_Metallic", src.GetFloat("_Metallic"));
                if (src.HasProperty("_Glossiness")) m.SetFloat("_Smoothness", src.GetFloat("_Glossiness"));
                if (src.HasProperty("_EmissionMap") && src.GetTexture("_EmissionMap"))
                {
                    m.SetTexture("_EmissionMap", src.GetTexture("_EmissionMap"));
                    m.SetColor("_EmissionColor", src.HasProperty("_EmissionColor") ? src.GetColor("_EmissionColor") : Color.white);
                    m.EnableKeyword("_EMISSION");
                }
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        internal static void MakeUrpRenderers(GameObject model, string prefix)
        {
            var cache = new System.Collections.Generic.Dictionary<Material, Material>();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var s = mats[i]; if (s == null) continue;
                    if (!cache.TryGetValue(s, out var u)) cache[s] = u = ToUrp(s, prefix + "_" + s.name);
                    mats[i] = u;
                }
                r.sharedMaterials = mats;
            }
        }

        static Material MakeMat(string name, Color color, float metallic, float smooth, Color? emission = null, bool keepTexture = false)
        {
            if (emission.HasValue)
            {
                // Always-bright unlit red (URP Lit emission keywords don't persist reliably when set from code).
                var path = $"{Root}/Materials/{name}.mat";
                AssetDatabase.DeleteAsset(path);
                var u = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
                u.SetColor("_BaseColor", new Color(1f, 0.08f, 0.08f));
                AssetDatabase.CreateAsset(u, path);
                return u;
            }
            var src = keepTexture ? AssetDatabase.LoadAssetAtPath<Material>(Hero + "/Material/PBR_Default.mat") : null;
            var m = ToUrp(src, name);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            if (src != null) { m.SetTexture("_MetallicGlossMap", null); m.DisableKeyword("_METALLICSPECGLOSSMAP"); }
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return m;
        }

        [MenuItem("Combat Gods/Enemies/Build Corrupted Knight")]
        public static void BuildCorruptedKnight()
        {
            Directory.CreateDirectory($"{Root}/CorruptedKnight");
            AssetDatabase.Refresh();

            // Animator: Tiny Hero sword-and-shield clips.
            var ctrlPath = $"{Root}/CorruptedKnight/CorruptedKnight.controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var c = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            var sm = c.layers[0].stateMachine;
            var loco = sm.AddState("Locomotion"); sm.defaultState = loco;
            var tree = new BlendTree { name = "Locomotion", blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(tree, c);
            tree.AddChild(HeroClip("Idle_Battle_SwordAndShiled.fbx"), 0);
            tree.AddChild(HeroClip("InPlace/MoveFWD_Battle_InPlace_SwordAndShield.fbx"), 2f);
            tree.AddChild(HeroClip("InPlace/SprintFWD_Battle_InPlace_SwordAndShield.fbx"), 4f);
            loco.motion = tree;
            var attack = sm.AddState("Attack"); attack.motion = HeroClip("Attack01_SwordAndShiled.fbx");
            c.AddParameter("Attack2", AnimatorControllerParameterType.Trigger);
            var attack2 = sm.AddState("Attack2"); attack2.motion = HeroClip("Attack02_SwordAndShiled.fbx");
            AddHeavy(loco, attack2);
            var hit = sm.AddState("Hit"); hit.motion = HeroClip("GetHit01_SwordAndShield.fbx");
            var die = sm.AddState("Die"); die.motion = HeroClip("Die01_Stay_SwordAndShield.fbx");
            var toAttack = loco.AddTransition(attack); toAttack.hasExitTime = false; toAttack.duration = 0.1f;
            toAttack.AddCondition(AnimatorConditionMode.If, 0, "Attack");
            var fromAttack = attack.AddTransition(loco); fromAttack.hasExitTime = true; fromAttack.exitTime = 0.9f; fromAttack.duration = 0.1f;
            var anyHit = sm.AddAnyStateTransition(hit); anyHit.hasExitTime = false; anyHit.duration = 0.05f; anyHit.canTransitionToSelf = true;
            anyHit.AddCondition(AnimatorConditionMode.If, 0, "Hit");
            var fromHit = hit.AddTransition(loco); fromHit.hasExitTime = true; fromHit.exitTime = 0.85f; fromHit.duration = 0.1f;
            var anyDie = sm.AddAnyStateTransition(die); anyDie.hasExitTime = false; anyDie.duration = 0.05f; anyDie.canTransitionToSelf = false;
            anyDie.AddCondition(AnimatorConditionMode.If, 0, "Dead");

            // Materials.
            var armor = MakeMat("Knight_Armor", new Color(0.26f, 0.22f, 0.40f), 0.25f, 0.4f);
            var cloak = MakeMat("Knight_Cloak", new Color(0.46f, 0.15f, 0.62f), 0f, 0.2f);
            var steel = MakeMat("Knight_Steel", new Color(0.40f, 0.42f, 0.52f), 0.45f, 0.55f);
            var shield = MakeMat("Knight_Shield", new Color(0.55f, 0.55f, 0.65f), 0f, 0.3f, null, true);
            var helm = MakeMat("Knight_Helm", new Color(0.24f, 0.23f, 0.34f), 0.3f, 0.5f);
            var visor = MakeMat("Knight_Visor", new Color(0.03f, 0.03f, 0.05f), 0f, 0.2f);
            var eye = MakeMat("Knight_Eye", Color.black, 0f, 0f, new Color(3.2f, 0.1f, 0.1f));

            // Model.
            var root = new GameObject("CorruptedKnightEnemy");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Hero + "/Prefab/MaleCharacterPBR.prefab"));
            model.transform.SetParent(root.transform, false);
            var animator = model.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = c; animator.applyRootMotion = false;

            Transform head = null;
            Bounds headBounds = default;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                switch (r.name)
                {
                    case "Hair01": case "Mouth01": case "Eye01": case "Head01_Male":
                        if (r.name == "Head01_Male") { headBounds = r.bounds; head = r.transform.parent; }
                        r.enabled = false; break;               // helmet covers the face
                    case "Cloak02": r.sharedMaterials = Fill(r, cloak); break;
                    case "Shield08": r.sharedMaterials = Fill(r, shield); break;
                    case "OHS03": r.sharedMaterials = Fill(r, steel); break;
                    default: r.sharedMaterials = Fill(r, armor); break;
                }
            }

            // Helmet + visor slit + glowing eyes, built from simple shapes on the head bone.
            Vector3 ctr = headBounds.center; Vector3 sz = headBounds.size;
            var f = root.transform.forward; var rt = root.transform.right; var up = Vector3.up;
            // Sized from the measured head (about 0.74 wide, 0.63 tall, 0.64 deep): helmet hugs it.
            float w = sz.x * 1.06f, h = sz.y * 1.18f, d = sz.z * 1.12f;
            Vector3 hc = ctr + up * sz.y * 0.12f;
            Shape(PrimitiveType.Sphere, "Helmet", head, hc, new Vector3(w, h, d), helm);
            float faceZ = hc.z + d * 0.5f;
            float eyeY = ctr.y - sz.y * 0.06f;
            Shape(PrimitiveType.Cube, "Visor", head, new Vector3(ctr.x, eyeY, faceZ - d * 0.04f), new Vector3(w * 0.62f, sz.y * 0.26f, d * 0.12f), visor);
            foreach (var side in new[] { -1f, 1f })
                Shape(PrimitiveType.Sphere, "Eye", head, new Vector3(ctr.x + side * w * 0.17f, eyeY + sz.y * 0.01f, faceZ + d * 0.035f), new Vector3(w * 0.19f, sz.y * 0.09f, d * 0.05f), eye);
            Shape(PrimitiveType.Cube, "Crest", head, hc + up * (h * 0.5f - sz.y * 0.03f), new Vector3(w * 0.08f, sz.y * 0.14f, d * 0.55f), helm);

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f; agent.height = 1.5f; agent.baseOffset = 0; agent.acceleration = 16; agent.angularSpeed = 420;
            var col = root.AddComponent<CapsuleCollider>(); col.radius = 0.35f; col.height = 1.5f; col.center = new Vector3(0, 0.75f, 0);
            var health = root.AddComponent<Health>(); health.maxHealth = 115; health.armor = 1.15f;
            var brain = root.AddComponent<EnemyBrain>();
            brain.animator = animator; brain.moveSpeed = 3.2f; brain.attackDamage = 11; brain.attackRange = 1.8f;
            brain.attackWindup = 0.5f; brain.attackDuration = 1f; brain.attackCooldown = 1.4f;

            PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/CorruptedKnightEnemy.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            ApplyAbilities();
            Debug.Log("Built Corrupted Knight prefab.");
        }

        static Material[] Fill(Renderer r, Material m)
        {
            var arr = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = m;
            return arr;
        }

        static void Shape(PrimitiveType type, string name, Transform parent, Vector3 worldPos, Vector3 worldSize, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.identity;
            var ls = parent.lossyScale;
            go.transform.localScale = new Vector3(worldSize.x / ls.x, worldSize.y / ls.y, worldSize.z / ls.z);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        // ---------------------------------------------------------------- Monster Partners (Beholder, Chest Monster)
        const string Partners = "Assets/RPGMonsterPartnersPBRPolyart";

        static AnimationClip PartnerClip(string folder, string name)
        {
            var path = $"{Partners}/Animations/{folder}/{name}.fbx";
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) return c;
            throw new FileNotFoundException("Clip not found: " + path);
        }

        static void BuildPartner(string type, string folder, string heavyClip, float walk, float run,
            float hp, float speed, float damage, float range, float windup, float duration, float cooldown,
            float radius, float height, float eyeHeight, string abilityParam, string abilityClip)
        {
            var ctrlPath = $"{Root}/{type}Enemy.controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var c = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Attack2", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            var sm = c.layers[0].stateMachine;

            var loco = sm.AddState("Locomotion"); sm.defaultState = loco;
            var tree = new BlendTree { name = "Locomotion", blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(tree, c);
            tree.AddChild(PartnerClip(folder, "IdleBattle"), 0);
            tree.AddChild(PartnerClip(folder, "WalkFWD"), walk);
            tree.AddChild(PartnerClip(folder, "Run"), run);
            loco.motion = tree;

            var attack = sm.AddState("Attack"); attack.motion = PartnerClip(folder, "Attack01");
            var toAttack = loco.AddTransition(attack); toAttack.hasExitTime = false; toAttack.duration = 0.1f;
            toAttack.AddCondition(AnimatorConditionMode.If, 0, "Attack");
            var fromAttack = attack.AddTransition(loco); fromAttack.hasExitTime = true; fromAttack.exitTime = 0.9f; fromAttack.duration = 0.1f;
            var attack2 = sm.AddState("Attack2"); attack2.motion = PartnerClip(folder, heavyClip);
            AddHeavy(loco, attack2);

            var hit = sm.AddState("Hit"); hit.motion = PartnerClip(folder, "GetHit");
            var anyHit = sm.AddAnyStateTransition(hit); anyHit.hasExitTime = false; anyHit.duration = 0.05f; anyHit.canTransitionToSelf = true;
            anyHit.AddCondition(AnimatorConditionMode.If, 0, "Hit");
            var fromHit = hit.AddTransition(loco); fromHit.hasExitTime = true; fromHit.exitTime = 0.85f; fromHit.duration = 0.1f;

            var die = sm.AddState("Die"); die.motion = PartnerClip(folder, "Die");
            var anyDie = sm.AddAnyStateTransition(die); anyDie.hasExitTime = false; anyDie.duration = 0.05f; anyDie.canTransitionToSelf = false;
            anyDie.AddCondition(AnimatorConditionMode.If, 0, "Dead");

            // A looping state held while an ability's bool is on (Beholder dizzy, Chest Monster disguise).
            c.AddParameter(abilityParam, AnimatorControllerParameterType.Bool);
            var special = sm.AddState(abilityClip); special.motion = PartnerClip(folder, abilityClip);
            var enter = sm.AddAnyStateTransition(special); enter.hasExitTime = false; enter.duration = 0.15f; enter.canTransitionToSelf = false;
            enter.AddCondition(AnimatorConditionMode.If, 0, abilityParam);
            enter.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            var leave = special.AddTransition(loco); leave.hasExitTime = false; leave.duration = 0.2f;
            leave.AddCondition(AnimatorConditionMode.IfNot, 0, abilityParam);

            var root = new GameObject(type + "Enemy");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>($"{Partners}/Prefabs/Character/{type}PBRDefault.prefab"));
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            MakeUrpRenderers(model, type);
            var animator = model.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = c; animator.applyRootMotion = false;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = radius; agent.height = height; agent.baseOffset = 0; agent.acceleration = 14; agent.angularSpeed = 360;
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = radius; col.height = height; col.center = new Vector3(0, height / 2, 0);
            var health = root.AddComponent<Health>(); health.maxHealth = hp;
            var brain = root.AddComponent<EnemyBrain>();
            brain.animator = animator; brain.moveSpeed = speed; brain.attackDamage = damage; brain.attackRange = range;
            brain.attackWindup = windup; brain.attackDuration = duration; brain.attackCooldown = cooldown;
            brain.heavyWindup = windup + 0.15f; brain.heavyDuration = duration + 0.3f;
            brain.eyeHeight = eyeHeight;

            PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/{type}Enemy.prefab");
            Object.DestroyImmediate(root);
        }

        /// <summary>Builds both monsters with their abilities. Safe to re-run.</summary>
        [MenuItem("Combat Gods/Enemies/Build Beholder + Chest Monster")]
        public static void BuildPartnerMonsters()
        {
            // Beholder: floats, ranged, medium health.  Chest Monster: slower, tougher, hard bite.
            BuildPartner("Beholder", "Beholder", "Attack03", 1.3f, 3f,
                hp: 55, speed: 2.8f, damage: 10, range: 8f, windup: 0.45f, duration: 0.8f, cooldown: 1.5f,
                radius: 0.6f, height: 2.2f, eyeHeight: 1.4f, abilityParam: "Dizzy", abilityClip: "Dizzy");
            BuildPartner("ChestMonster", "Chest Monster", "Attack02", 1.2f, 2.8f,
                hp: 75, speed: 2.6f, damage: 12, range: 1.7f, windup: 0.4f, duration: 0.85f, cooldown: 1.8f,
                radius: 0.6f, height: 1.4f, eyeHeight: 1f, abilityParam: "Hiding", abilityClip: "IdleChest");
            ApplyPartnerAbilities();
            ApplyBalance();
            AssetDatabase.SaveAssets();
            Debug.Log("Built Beholder and Chest Monster prefabs.");
        }

        static void ApplyPartnerAbilities()
        {
            EditPrefab($"{Root}/BeholderEnemy.prefab", go =>
            {
                Ensure<BeholderBeamAbility>(go);
                go.GetComponent<EnemyBrain>().heavyChance = 0; // its only attack is the beam
            });

            var wood = BuildLoot("LootWood", ResourceType.Wood, PrimitiveMesh(PrimitiveType.Cylinder), new Vector3(0.14f, 0.2f, 0.14f), new Color(0.45f, 0.27f, 0.12f), 0f);
            var stone = BuildLoot("LootStone", ResourceType.Stone, SavedMesh("LootRockMesh", AbilityVfx.Rock()), Vector3.one * 0.3f, new Color(0.55f, 0.57f, 0.62f), 0f);
            var part = BuildLoot("LootMonsterPart", ResourceType.MonsterPart, SavedMesh("LootShardMesh", AbilityVfx.Pyramid()), Vector3.one * 0.24f, new Color(0.62f, 0.12f, 0.85f), 0.6f);

            int enemy = EnsureLayer("Enemy");
            EditPrefab($"{Root}/ChestMonsterEnemy.prefab", go =>
            {
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = enemy;
                Ensure<ChestAmbushAbility>(go);
                Ensure<ResourceThiefAbility>(go);
                Ensure<LootDropAbility>(go).drops = new[]
                {
                    new LootDropAbility.Drop { prefab = wood, count = 4 },
                    new LootDropAbility.Drop { prefab = stone, count = 4 },
                    new LootDropAbility.Drop { prefab = part, count = 2 },
                };
            });
        }

        static int EnsureLayer(string name)
        {
            int existing = LayerMask.NameToLayer(name);
            if (existing >= 0) return existing;
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                if (!string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue)) continue;
                layers.GetArrayElementAtIndex(i).stringValue = name;
                tags.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
                return i;
            }
            throw new System.InvalidOperationException("No free layer for " + name);
        }

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var temp = GameObject.CreatePrimitive(type);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            return mesh;
        }

        static Mesh SavedMesh(string name, Mesh mesh)
        {
            Directory.CreateDirectory($"{Root}/Loot");
            var path = $"{Root}/Loot/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static LootPiece BuildLoot(string name, ResourceType type, Mesh mesh, Vector3 scale, Color color, float smooth)
        {
            Directory.CreateDirectory($"{Root}/Loot");
            AssetDatabase.Refresh();
            var material = ToUrp(null, name);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smooth);

            var go = new GameObject(name) { layer = 2 }; // Ignore Raycast: loot never blocks enemy sight
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            var box = go.AddComponent<BoxCollider>(); box.center = mesh.bounds.center; box.size = mesh.bounds.size;
            go.AddComponent<Rigidbody>().mass = 0.2f;
            go.AddComponent<LootPiece>().type = type;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Root}/Loot/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab.GetComponent<LootPiece>();
        }

        // ---------------------------------------------------------------- Real level
        const string LevelSource = "Assets/AutumnVisualTests/A_BalancedAutumn/A_BalancedAutumn.unity";
        const string LevelCopy = Root + "/A_BalancedAutumn_Enemies.unity";

        /// <summary>
        /// Copies the autumn level (so the original is untouched), bakes a NavMesh from its colliders around the
        /// player spawn, and places enemies on walkable ground. Safe to re-run: it rebuilds the copy.
        /// </summary>
        [MenuItem("Combat Gods/Enemies/Build Enemy Level (copy of autumn scene)")]
        public static void BuildEnemyLevel()
        {
            AssetDatabase.DeleteAsset(LevelCopy);
            if (!AssetDatabase.CopyAsset(LevelSource, LevelCopy)) throw new System.Exception("Could not copy " + LevelSource);
            var scene = EditorSceneManager.OpenScene(LevelCopy, OpenSceneMode.Single);

            var spawn = Object.FindFirstObjectByType<PlayerSpawnPoint>();
            var center = spawn.transform.position;

            var navGo = new GameObject("Enemy NavMesh");
            var surface = navGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = center; surface.size = new Vector3(220, 60, 220);
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true; surface.voxelSize = 0.2f;
            surface.BuildNavMesh();

            var enemies = new GameObject("Enemies");
            // offsets from the player spawn: type, x, z. Spread so the player meets them one group at a time.
            var plan = new (string prefab, float x, float z)[]
            {
                ("SlimeEnemy", 14, 12), ("SlimeEnemy", 20, 6), ("SlimeEnemy", -12, 22),
                ("CorruptedKnightEnemy", 24, 28), ("CorruptedKnightEnemy", -22, 34),
                ("TurtleShellEnemy", 4, 45),
            };
            int placed = 0;
            foreach (var (prefab, x, z) in plan)
            {
                var guess = center + new Vector3(x, 0, z);
                if (!Physics.Raycast(guess + Vector3.up * 80, Vector3.down, out var hit, 200, ~0, QueryTriggerInteraction.Ignore)) { Debug.LogWarning("No ground for " + prefab + " at " + guess); continue; }
                if (!NavMesh.SamplePosition(hit.point, out var nav, 6f, NavMesh.AllAreas)) { Debug.LogWarning("Not on NavMesh: " + prefab + " at " + hit.point); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{prefab}.prefab"), enemies.transform);
                go.transform.position = nav.position;
                go.transform.rotation = Quaternion.LookRotation(center - nav.position == Vector3.zero ? Vector3.forward : new Vector3(center.x - nav.position.x, 0, center.z - nav.position.z));
                placed++;
            }

            // Enemies need the player to carry Health (added to the prefab by the arena builder); make sure it's there.
            var playerPath = "Assets/Game/Player/ExplorerPlayer.prefab";
            var pr = PrefabUtility.LoadPrefabContents(playerPath);
            if (!pr.GetComponent<Health>()) pr.AddComponent<Health>().maxHealth = 100;
            if (!pr.GetComponent<PlayerRespawn>()) pr.AddComponent<PlayerRespawn>();
            PrefabUtility.SaveAsPrefabAsset(pr, playerPath);
            PrefabUtility.UnloadPrefabContents(pr);

            EditorSceneManager.SaveScene(scene);
            Debug.Log($"Enemy level built: {placed}/{plan.Length} enemies placed in {LevelCopy}");
        }

        [MenuItem("Combat Gods/Enemies/Build Test Arena")]
        public static void BuildArena()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground"; ground.transform.localScale = new Vector3(6, 1, 6);
            var surface = ground.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;

            var spawn = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Player/PlayerSpawnPoint.prefab"));
            spawn.transform.position = new Vector3(0, 0.5f, -10);
            var point = spawn.GetComponent<PlayerSpawnPoint>();
            point.playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Player/ExplorerPlayer.prefab").GetComponent<ExplorerPlayer>();
            point.sceneCamera = Camera.main;

            // Enemies need a Health component on the player to damage it.
            var playerPath = "Assets/Game/Player/ExplorerPlayer.prefab";
            var playerRoot = PrefabUtility.LoadPrefabContents(playerPath);
            if (!playerRoot.GetComponent<Health>()) playerRoot.AddComponent<Health>().maxHealth = 100;
            PrefabUtility.SaveAsPrefabAsset(playerRoot, playerPath);
            PrefabUtility.UnloadPrefabContents(playerRoot);

            Spawn("SlimeEnemy", new Vector3(-6, 0, 6));
            Spawn("SlimeEnemy", new Vector3(6, 0, 8));
            Spawn("TurtleShellEnemy", new Vector3(0, 0, 14));
            if (File.Exists(Root + "/CorruptedKnightEnemy.prefab")) Spawn("CorruptedKnightEnemy", new Vector3(10, 0, 14));

            surface.BuildNavMesh();
            EditorSceneManager.SaveScene(scene, Root + "/EnemyTestArena.unity");
            Debug.Log("Built " + Root + "/EnemyTestArena.unity");
        }

        static void Spawn(string prefabName, Vector3 pos)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{prefabName}.prefab"));
            go.transform.position = pos;
        }
    }
}
