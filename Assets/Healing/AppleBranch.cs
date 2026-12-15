using UnityEngine;

namespace CombatGods
{
    /// <summary>A finite, decorative fruiting branch on a trail-side tree.</summary>
    [DisallowMultipleComponent]
    public sealed class AppleBranch : Interactable
    {
        internal const string ItemName = "Apple";
        internal const float Heal = 8f;
        [SerializeField] Vector3 pickOffset;
        [SerializeField] Vector3[] branchTips;
        GameObject[] fruit;
        int picked;
        Material scarlet, ruby, bark, leaf;

        public override string Prompt => "pick an apple";
        public override bool CanInteract => base.CanInteract && fruit != null && picked < fruit.Length &&
            !MossgateStory.OpeningActive && !PauseMenuManager.IsPaused && MiniGameZone.Active == null;

        // Fruit hangs higher up; pick from beside the trunk without jumping.
        public override Vector3 FocusPoint => transform.TransformPoint(pickOffset);

        void Awake()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Standard");
            scarlet = Tint(shader, new Color(.84f, .085f, .044f), .29f);
            ruby = Tint(shader, new Color(.62f, .055f, .09f), .25f);
            bark = Tint(shader, new Color(.28f, .17f, .10f), .13f);
            leaf = Tint(shader, new Color(.24f, .48f, .13f), .17f);

            fruit = new GameObject[branchTips?.Length ?? 0];
            for (int i = 0; i < fruit.Length; i++)
            {
                float scale = i % 3 == 0 ? 1f : i % 3 == 1 ? .87f : .92f;
                MakeApple(i, branchTips[i], scale, i % 3 == 1 ? ruby : scarlet);
            }
        }

        public override void Interact(ExplorerPlayer player)
        {
            if (!CanInteract || !player || !player.TryGetComponent<Health>(out var health) ||
                health.IsDead || Time.timeScale <= 0f) return;

            FishingLog.StoreFood(ItemName, Heal);
            fruit[picked++].SetActive(false);
            FishingHUD.NotifyFoodStored(ItemName);
        }

        void MakeApple(int index, Vector3 branchTip, float scale, Material red)
        {
            var root = new GameObject(ItemName);
            root.transform.SetParent(transform, false);
            root.transform.localPosition = branchTip - Vector3.up * (.235f * scale);
            root.transform.localScale = Vector3.one * scale;
            fruit[index] = root;
            Part(root.transform, "Fruit", PrimitiveType.Sphere, Vector3.zero, new Vector3(.26f, .235f, .24f), red, Quaternion.identity);
            Twig(root.transform, new Vector3(-.016f, .105f, 0f), new Vector3(0f, .245f, 0f), .017f);
            Part(root.transform, "Apple leaf", PrimitiveType.Sphere, new Vector3(.061f, .156f, .002f),
                new Vector3(.13f, .025f, .064f), leaf, Quaternion.Euler(7f, 12f, 23f));
        }

        void Twig(Transform host, Vector3 from, Vector3 to, float width)
        {
            Vector3 delta = to - from;
            Part(host, "Twig", PrimitiveType.Cylinder, (from + to) * .5f,
                new Vector3(width, delta.magnitude * .5f, width), bark, Quaternion.FromToRotation(Vector3.up, delta));
        }

        static void Part(Transform host, string label, PrimitiveType type, Vector3 position, Vector3 size, Material material, Quaternion rotation)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = label;
            go.transform.SetParent(host, false);
            go.transform.SetLocalPositionAndRotation(position, rotation);
            go.transform.localScale = size;
            var collider = go.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Material Tint(Shader shader, Color color, float shine)
        {
            var material = new Material(shader) { color = color, hideFlags = HideFlags.DontSave };
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", shine);
            return material;
        }

        void OnDestroy()
        {
            Destroy(scarlet);
            Destroy(ruby);
            Destroy(bark);
            Destroy(leaf);
        }
    }
}
