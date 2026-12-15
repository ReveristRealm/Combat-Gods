using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// The swords the player owns. The Great Blade is picked up once from its stand, goes into the inventory
    /// (T), and is equipped or put away from there. It hits harder and reaches further but swings slower.
    /// </summary>
    public static class PlayerWeapons
    {
        const float Damage = 1.5f, Speed = 0.75f, Reach = 0.5f, Size = 1.35f;

        static Mesh greatBladeMesh;

        public static bool HasGreatBlade { get; private set; }
        public static bool GreatBladeEquipped { get; private set; }
        /// <summary>Goes up whenever something changes, so the inventory knows to redraw.</summary>
        public static int Version { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            HasGreatBlade = GreatBladeEquipped = false;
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
            if (greatBlade && !HasGreatBlade) return;
            GreatBladeEquipped = greatBlade;
            Version++;
            var player = Object.FindAnyObjectByType<ExplorerPlayer>();
            if (!player) return;

            var combat = player.GetComponent<PlayerCombat>();
            if (combat)
            {
                combat.WeaponDamage = greatBlade ? Damage : 1f;
                combat.WeaponSpeed = greatBlade ? Speed : 1f;
                combat.WeaponReach = greatBlade ? Reach : 0f;
            }
            var sword = FindSword(player);
            if (!sword) return;
            var look = sword.GetComponent<PlayerSwordLook>();
            if (!look) look = sword.gameObject.AddComponent<PlayerSwordLook>();
            look.Show(greatBlade ? greatBladeMesh : null, greatBlade ? Size : 1f);
        }

        internal static MeshFilter FindSword(ExplorerPlayer player)
        {
            foreach (var filter in player.GetComponentsInChildren<MeshFilter>())
                if (filter.transform.parent && filter.transform.parent.name == "weapon_r")
                    return filter;
            return null;
        }
    }

    /// <summary>The Great Blade on display beside the village well. E picks it up once.</summary>
    public sealed class WeaponStand : Interactable
    {
        const float DisplaySize = 1.35f * 1.3f;

        [SerializeField] private Mesh heavyMesh;

        private Transform display;
        private GameObject glow;

        public override string Prompt => "take the Great Blade";
        public override bool CanInteract => !PlayerWeapons.HasGreatBlade && base.CanInteract;
        public override Vector3 FocusPoint => transform.position + Vector3.up;

        public override void Interact(ExplorerPlayer player)
        {
            if (PlayerWeapons.HasGreatBlade) return;
            PlayerWeapons.Collect(heavyMesh);
            Hide();
            InteractPrompt.ShowMessage("Great Blade taken and equipped: 50% more damage, longer reach, slower swings.\n" +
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

            var blade = new GameObject("Great Blade Display");
            blade.transform.SetParent(transform, false);
            blade.transform.localPosition = Vector3.up * 1.6f;
            blade.transform.localScale = Vector3.one * DisplaySize; // big enough to spot from the path
            blade.AddComponent<MeshFilter>().sharedMesh = heavyMesh;
            blade.AddComponent<MeshRenderer>().sharedMaterials = sword.GetComponent<MeshRenderer>().sharedMaterials;
            display = blade.transform;

            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.localPosition = Vector3.up * 1.8f;
            light.color = new Color(1f, 0.82f, 0.45f);
            light.range = 9f;
            light.intensity = 8f;
            glow = light.gameObject;

            if (PlayerWeapons.HasGreatBlade) Hide();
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

        private void Awake()
        {
            ownMesh = GetComponent<MeshFilter>().sharedMesh;
            ownScale = transform.localScale;
        }

        public void Show(Mesh mesh, float size)
        {
            GetComponent<MeshFilter>().sharedMesh = mesh ? mesh : ownMesh;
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

            var prefab = Resources.Load<WeaponStand>("GreatBladeStand");
            if (well && prefab && FindOpenSpot(well.position, out var spot))
            {
                var stand = Instantiate(prefab, spot, Quaternion.identity);
                SceneManager.MoveGameObjectToScene(stand.gameObject, village);
                var marker = MiniMapMarker.Ensure(stand.gameObject, MiniMapMarker.Kind.Custom, pinToEdge: false);
                typeof(MiniMapMarker).GetField("customColor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    ?.SetValue(marker, new Color(0.55f, 0.85f, 1f)); // light blue: a weapon
            }
            Destroy(gameObject);
        }

        // Out in the open near the well: flat ground, nothing solid within 1.5 m, so it can be seen from the square.
        private static bool FindOpenSpot(Vector3 near, out Vector3 spot)
        {
            spot = near;
            var blockers = new Collider[16];
            for (float radius = 3.5f; radius <= 9f; radius += 1.5f)
                for (int step = 0; step < 12; step++)
                {
                    float angle = step * 30f * Mathf.Deg2Rad;
                    var probe = near + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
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
