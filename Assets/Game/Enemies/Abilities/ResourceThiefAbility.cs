using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Chest Monster: each hit on a player structure steals a little Wood or Stone.
    /// No structures exist yet, so stealFromPlayer also counts hits on the player (or a player dummy).
    /// Untick it once bunkhouses and barricades are in.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain))]
    public class ResourceThiefAbility : MonoBehaviour
    {
        public int minStolen = 1;
        public int maxStolen = 3;
        public bool stealFromPlayer = true;

        EnemyBrain brain;

        void Awake() { brain = GetComponent<EnemyBrain>(); }
        void OnEnable() { brain.DealtDamage += OnDealtDamage; }
        void OnDisable() { brain.DealtDamage -= OnDealtDamage; }

        void OnDealtDamage(Health victim, float damage)
        {
            if (!victim.GetComponent<PlayerStructure>() && !(stealFromPlayer && EnemyBrain.IsOpponent(victim))) return;

            var type = Random.value < 0.5f ? ResourceType.Wood : ResourceType.Stone;
            if (PlayerResources.Get(type) == 0) type = type == ResourceType.Wood ? ResourceType.Stone : ResourceType.Wood;
            int taken = PlayerResources.Take(type, Random.Range(minStolen, maxStolen + 1));
            if (taken > 0)
                FloatingText.Show($"-{taken} {type}  ({PlayerResources.Get(type)} left)", victim.transform.position + Vector3.up * 2.2f,
                    new Color(1f, 0.82f, 0.25f));
        }
    }

    /// <summary>A short message that rises, faces the camera and fades.</summary>
    public class FloatingText : MonoBehaviour
    {
        const float Life = 1.6f;
        TextMesh label;
        float age;

        public static void Show(string message, Vector3 position, Color color)
        {
            var go = new GameObject("Floating Text");
            go.transform.position = position;
            var text = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            text.text = message; text.color = color; text.fontStyle = FontStyle.Bold;
            text.anchor = TextAnchor.MiddleCenter; text.fontSize = 64; text.characterSize = 0.04f;
            go.AddComponent<FloatingText>().label = text;
        }

        void LateUpdate()
        {
            age += Time.deltaTime;
            if (age >= Life) { Destroy(gameObject); return; }
            transform.position += Vector3.up * 0.7f * Time.deltaTime;
            var cam = Camera.main;
            if (cam) transform.rotation = cam.transform.rotation;
            var c = label.color; c.a = Mathf.Clamp01((Life - age) / 0.6f); label.color = c;
        }
    }
}
