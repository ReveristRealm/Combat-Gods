using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Session-owned swords. Pickups unlock weapons in the T inventory; switching restores
    /// the appropriate combat multipliers, mesh, scale and materials.
    /// </summary>
    public static class PlayerWeapons
    {
        public enum Weapon { KnightSword, GreatBlade, Oblivion }
        const float Damage = 1.5f, Speed = 0.75f, Reach = 0.5f, Size = 1.35f;

        static Mesh greatBladeMesh;
        static Mesh oblivionMesh;
        static Material[] oblivionMaterials;

        public static bool HasGreatBlade { get; private set; }
        public static bool HasOblivion { get; private set; }
        public static Weapon Equipped { get; private set; }
        public static bool GreatBladeEquipped => Equipped == Weapon.GreatBlade;
        public static int InventoryCount => HasGreatBlade || HasOblivion ? 1 + (HasGreatBlade ? 1 : 0) + (HasOblivion ? 1 : 0) : 0;
        public static Weapon InventoryWeapon(int row) => row == 0 ? Weapon.KnightSword : HasGreatBlade && row == 1 ? Weapon.GreatBlade : Weapon.Oblivion;
        public static string Name(Weapon weapon) => weapon == Weapon.Oblivion ? "Oblivion" : weapon == Weapon.GreatBlade ? "Great Blade" : "Knight Sword";
        public static bool Owns(Weapon weapon) => weapon == Weapon.KnightSword || (weapon == Weapon.GreatBlade && HasGreatBlade) || (weapon == Weapon.Oblivion && HasOblivion);
        /// <summary>Goes up whenever something changes, so the inventory knows to redraw.</summary>
        public static int Version { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            HasGreatBlade = HasOblivion = false;
            Equipped = Weapon.KnightSword;
            greatBladeMesh = oblivionMesh = null;
            oblivionMaterials = null;
            Version++;
        }

        public static void Collect(Mesh mesh)
        {
            greatBladeMesh = mesh;
            HasGreatBlade = true;
            Equip(true);
        }

        public static void Equip(bool greatBlade)
        {
            TryEquip(greatBlade ? Weapon.GreatBlade : Weapon.KnightSword);
        }

        public static bool CanChange(ExplorerPlayer player)
        {
            if (!player || !player.isActiveAndEnabled || Time.timeScale <= 0f || PauseMenuManager.IsPaused) return false;
            var health = player.GetComponent<Health>();
            var combat = player.GetComponent<PlayerCombat>();
            return health && !health.IsDead && combat && (combat.State == "Ready" || combat.State == "Block");
        }

        public static bool CollectOblivion(Mesh mesh, Material[] materials, ExplorerPlayer player)
        {
            if (!mesh || materials == null || materials.Length != mesh.subMeshCount || !CanChange(player)) return false;
            oblivionMesh = mesh;
            oblivionMaterials = materials;
            HasOblivion = true;
            Equipped = Weapon.Oblivion;
            Version++;
            ApplyEquipped(player);
            return true;
        }

        public static bool TryEquip(Weapon weapon)
        {
            if (!Owns(weapon)) return false;
            var player = Object.FindAnyObjectByType<ExplorerPlayer>();
            if (!CanChange(player)) return false;
            Equipped = weapon;
            Version++;
            ApplyEquipped(player);
            return true;
        }

        internal static void ApplyEquipped(ExplorerPlayer player)
        {
            if (!player) return;
            bool greatBlade = Equipped == Weapon.GreatBlade;
            bool oblivion = Equipped == Weapon.Oblivion;
            var combat = player.GetComponent<PlayerCombat>();
            if (combat)
            {
                combat.WeaponDamage = oblivion ? 1.3f : greatBlade ? Damage : 1f;
                combat.WeaponSpeed = greatBlade ? Speed : 1f;
                combat.WeaponReach = oblivion ? .3f : greatBlade ? Reach : 0f;
            }
            var sword = FindSword(player);
            if (!sword) return;
            var look = sword.GetComponent<PlayerSwordLook>();
            if (!look) look = sword.gameObject.AddComponent<PlayerSwordLook>();
            look.Show(oblivion ? oblivionMesh : greatBlade ? greatBladeMesh : null, greatBlade ? Size : 1f, oblivion ? oblivionMaterials : null);
        }

        internal static MeshFilter FindSword(ExplorerPlayer player)
        {
            foreach (var filter in player.GetComponentsInChildren<MeshFilter>())
                if (filter.transform.parent && filter.transform.parent.name == "weapon_r")
                    return filter;
            return null;
        }
    }

    /// <summary>A sword on display beside the village well. E picks it up once per session.</summary>
    public sealed class WeaponStand : Interactable
    {
        const float DisplaySize = 1.35f * 1.3f;

        [SerializeField] private Mesh heavyMesh;
        [SerializeField] private PlayerWeapons.Weapon weapon = PlayerWeapons.Weapon.GreatBlade;
        [SerializeField] private Material[] displayMaterials;
        public PlayerWeapons.Weapon WeaponKind => weapon;

        private Transform display;
        private GameObject glow;

        public override string Prompt => "take " + PlayerWeapons.Name(weapon);
        public override bool CanInteract => !PlayerWeapons.Owns(weapon) && base.CanInteract;
        public override Vector3 FocusPoint => transform.position + Vector3.up;

        public override void Interact(ExplorerPlayer player)
        {
            if (!CanInteract || !PlayerWeapons.CanChange(player)) return;
            if (weapon == PlayerWeapons.Weapon.Oblivion)
            {
                if (!PlayerWeapons.CollectOblivion(heavyMesh, displayMaterials, player)) return;
            }
            else PlayerWeapons.Collect(heavyMesh);
            Hide();
            InteractPrompt.ShowMessage((weapon == PlayerWeapons.Weapon.Oblivion
                ? "Oblivion taken and equipped: 30% more damage, normal swing speed, 2.4m reach.\n"
                : "Great Blade taken and equipped: 50% more damage, longer reach, slower swings.\n") +
                                       "Press T to open the inventory and switch swords.", 6f, FocusPoint);
        }

        private void Hide()
        {
            if (display) display.gameObject.SetActive(false);
            if (glow) glow.SetActive(false);
            if (TryGetComponent(out MiniMapMarker marker)) marker.enabled = false;
        }

        private void Start()
        {
            var player = FindAnyObjectByType<ExplorerPlayer>();
            var sword = player ? PlayerWeapons.FindSword(player) : null;
            if (!sword) return;

            var blade = new GameObject(PlayerWeapons.Name(weapon) + " Display");
            blade.transform.SetParent(transform, false);
            blade.transform.localPosition = Vector3.up * 1.6f;
            blade.transform.localScale = Vector3.one * (weapon == PlayerWeapons.Weapon.Oblivion ? 1f : DisplaySize);
            blade.AddComponent<MeshFilter>().sharedMesh = heavyMesh;
            var look = sword.GetComponent<PlayerSwordLook>();
            blade.AddComponent<MeshRenderer>().sharedMaterials = displayMaterials != null && displayMaterials.Length > 0
                ? displayMaterials : look ? look.OriginalMaterials : sword.GetComponent<MeshRenderer>().sharedMaterials;
            display = blade.transform;

            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.localPosition = Vector3.up * 1.8f;
            light.color = weapon == PlayerWeapons.Weapon.Oblivion ? new Color(.65f, .35f, 1f) : new Color(1f, 0.82f, 0.45f);
            light.range = 9f;
            light.intensity = 8f;
            glow = light.gameObject;

            if (PlayerWeapons.Owns(weapon)) Hide();
        }

        private void Update()
        {
            if (display) display.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
        }
    }

    /// <summary>Remembers the player's own sword mesh so it can be put back.</summary>
    public sealed class PlayerSwordLook : MonoBehaviour
    {
        private Mesh ownMesh;
        private Vector3 ownScale;
        private Material[] ownMaterials;
        public Material[] OriginalMaterials => ownMaterials;

        private void Awake()
        {
            ownMesh = GetComponent<MeshFilter>().sharedMesh;
            ownScale = transform.localScale;
            ownMaterials = GetComponent<MeshRenderer>().sharedMaterials;
        }

        public void Show(Mesh mesh, float size, Material[] materials = null)
        {
            GetComponent<MeshFilter>().sharedMesh = mesh ? mesh : ownMesh;
            GetComponent<MeshRenderer>().sharedMaterials = materials ?? ownMaterials;
            transform.localScale = ownScale * size;
        }
    }

    /// <summary>Puts the stand on open ground beside the village well once the village has loaded and been moved into place.</summary>
    internal static class WeaponStandSpawner
    {
        const string AreaScene = "BrookmillVillage";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != AreaScene) return;
            new GameObject("Weapon Stand Placer").AddComponent<WeaponStandPlacer>();
        }
    }

    internal sealed class WeaponStandPlacer : MonoBehaviour
    {
        private System.Collections.IEnumerator Start()
        {
            // The village is moved after it loads, and the player spawns about then.
            for (int i = 0; i < 30; i++) yield return null;

            var village = SceneManager.GetSceneByName("BrookmillVillage");
            Transform well = null;
            if (village.isLoaded)
                foreach (var root in village.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        if (!well && t.name == "Village Well") well = t;

            Vector3? previousSpot = null;
            foreach (var resource in new[] { "GreatBladeStand" })
            {
                var prefab = Resources.Load<WeaponStand>(resource);
                if (!well || !prefab) continue;
                bool exists = false;
                foreach (var existing in FindObjectsByType<WeaponStand>())
                    if (existing.gameObject.scene == village && existing.WeaponKind == prefab.WeaponKind) { exists = true; previousSpot = existing.transform.position; break; }
                if (exists || PlayerWeapons.Owns(prefab.WeaponKind)) continue;
                if (!FindOpenSpot(well.position, out var spot, previousSpot)) continue;
                var stand = Instantiate(prefab, spot, Quaternion.identity);
                previousSpot = spot;
                SceneManager.MoveGameObjectToScene(stand.gameObject, village);
                var marker = MiniMapMarker.Ensure(stand.gameObject, MiniMapMarker.Kind.Custom, pinToEdge: false);
                typeof(MiniMapMarker).GetField("customColor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    ?.SetValue(marker, prefab.WeaponKind == PlayerWeapons.Weapon.Oblivion ? new Color(.75f, .45f, 1f) : new Color(0.55f, 0.85f, 1f));
            }
            Destroy(gameObject);
        }

        // Out in the open near the well: flat ground, nothing solid within 1.5 m, so it can be seen from the square.
        private static bool FindOpenSpot(Vector3 near, out Vector3 spot, Vector3? avoid = null)
        {
            spot = near;
            var blockers = new Collider[16];
            int directions = avoid.HasValue ? 24 : 12;
            for (float radius = 3.5f; radius <= (avoid.HasValue ? 16f : 9f); radius += avoid.HasValue ? .75f : 1.5f)
                for (int step = 0; step < directions; step++)
                {
                    float angle = step * (360f / directions) * Mathf.Deg2Rad;
                    var probe = near + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    if (avoid.HasValue && Vector3.ProjectOnPlane(probe - avoid.Value, Vector3.up).sqrMagnitude < 9f) continue;
                    if (!Physics.Raycast(probe + Vector3.up * 8f, Vector3.down, out var hit, 16f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!(hit.collider is TerrainCollider) || hit.normal.y < 0.94f) continue;
                    if (!UnityEngine.AI.NavMesh.SamplePosition(hit.point, out _, 1f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                    int count = Physics.OverlapSphereNonAlloc(hit.point + Vector3.up * 1.2f, 1.5f, blockers, ~0, QueryTriggerInteraction.Ignore);
                    bool clear = true;
                    for (int i = 0; i < count; i++)
                        if (!(blockers[i] is TerrainCollider) && !blockers[i].GetComponentInParent<ExplorerPlayer>()) { clear = false; break; }
                    if (!clear) continue;
                    spot = hit.point;
                    return true;
                }
            return false;
        }
    }
}
