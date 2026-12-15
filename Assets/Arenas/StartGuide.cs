using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Tam, the boy on the path where the Bellbearer wakes. Press E to hear who the girl is and what
    /// is asked of you (see MossgateStory.TalkToGuide). He is placed next to where the player starts
    /// each time Mossgate Shrine loads on its own (also on Play Again), so nothing in the scene changes.
    /// The model is Resources/StartGuide (a copy of the Tiny Hero Duo male character, weapons hidden).
    /// </summary>
    public sealed class StartGuide : Interactable
    {
        private static readonly Vector3 SideOffset = new Vector3(1.6f, 0f, 4.2f);
        private Animator animator;

        public override string Prompt => "talk to Tam";

        // Spawns him once the player exists, then does nothing until the scene is loaded again.
        private sealed class Spawner : MonoBehaviour
        {
            private bool placed;

            private void Start() => SceneManager.sceneLoaded += OnLoaded;
            private void OnDestroy() => SceneManager.sceneLoaded -= OnLoaded;

            private void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                if (mode == LoadSceneMode.Single) placed = false;
            }

            private void Update()
            {
                if (placed || SceneManager.GetActiveScene().name != "MossgateShrine")
                    return;
                var player = FindAnyObjectByType<ExplorerPlayer>();
                if (!player)
                    return;
                placed = true;
                Place(player.transform);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var host = new GameObject("Start Guide Spawner");
            DontDestroyOnLoad(host);
            host.AddComponent<Spawner>();
        }

        private static void Place(Transform player)
        {
            var prefab = Resources.Load<GameObject>("StartGuide");
            if (!prefab)
                return;

            Vector3 at = player.position + player.right * SideOffset.x + player.forward * SideOffset.z;
            // Ground near the player's own height, so a branch or ledge above is not mistaken for the floor.
            if (Physics.Raycast(new Vector3(at.x, player.position.y + 1.5f, at.z), Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
                at = hit.point;
            else
                at.y = player.position.y;

            Vector3 toPlayer = player.position - at;
            toPlayer.y = 0f;
            GameObject tam = Instantiate(prefab, at, toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer) : Quaternion.identity);
            tam.name = "Tam";
            SceneManager.MoveGameObjectToScene(tam, SceneManager.GetActiveScene());
            tam.AddComponent<StartGuide>();
        }

        private void Awake()
        {
            range = 3.5f;
            animator = GetComponent<Animator>();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (animator)
                animator.CrossFade("Idle_Normal_SwordAndShield", 0f, 0);
        }

        private void Update()
        {
            // He turns to whoever is near.
            var player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player)
                return;
            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f && to.sqrMagnitude < 36f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 3f * Time.unscaledDeltaTime);
        }

        public override void Interact(ExplorerPlayer player) => MossgateStory.TalkToGuide();
    }
}
