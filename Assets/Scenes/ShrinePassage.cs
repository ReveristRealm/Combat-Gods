using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class ShrinePassage : MonoBehaviour
    {
        [SerializeField] private GameObject mountainPassGate;
        [SerializeField] private string destinationScene;
        [SerializeField] private Vector3 sceneOffset;
        [SerializeField] private bool preloadOnStart = true;

        private static readonly Dictionary<string, Vector3> PendingOffsets = new Dictionary<string, Vector3>();
        private static bool hooked;

        private Vector3 currentSceneOffset;
        private bool loading;

        public void SetCurrentSceneOffset(Vector3 offset) => currentSceneOffset = offset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            PendingOffsets.Clear();
            if (hooked)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                hooked = false;
            }
        }

        private void Start()
        {
            if (preloadOnStart)
                BeginPreload();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (loading || (mountainPassGate && mountainPassGate.activeSelf) || !other.TryGetComponent<ExplorerPlayer>(out _))
                return;

            BeginPreload();
        }

        private void BeginPreload()
        {
            if (loading || string.IsNullOrEmpty(destinationScene))
                return;

            var existing = SceneManager.GetSceneByName(destinationScene);
            if (existing.IsValid() && existing.isLoaded)
            {
                loading = true;
                return;
            }

            if (!hooked)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                hooked = true;
            }

            loading = true;
            PendingOffsets[destinationScene] = currentSceneOffset + sceneOffset;
            SceneManager.LoadSceneAsync(destinationScene, LoadSceneMode.Additive);
        }

        private static void OnSceneLoaded(Scene loaded, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive || !PendingOffsets.TryGetValue(loaded.name, out Vector3 totalOffset))
                return;

            PendingOffsets.Remove(loaded.name);

            foreach (var root in loaded.GetRootGameObjects())
            {
                root.transform.position += totalOffset;

                foreach (var tc in root.GetComponentsInChildren<TerrainCollider>(true))
                {
                    tc.enabled = false;
                    tc.enabled = true;
                }

                foreach (var spawn in root.GetComponentsInChildren<PlayerSpawnPoint>(true))
                    spawn.enabled = false;

                foreach (var cam in root.GetComponentsInChildren<Camera>(true))
                    cam.enabled = false;

                foreach (var listener in root.GetComponentsInChildren<AudioListener>(true))
                    listener.enabled = false;

                foreach (var light in root.GetComponentsInChildren<Light>(true))
                    if (light.type == LightType.Directional)
                        light.enabled = false;

                foreach (var childPassage in root.GetComponentsInChildren<ShrinePassage>(true))
                    childPassage.SetCurrentSceneOffset(totalOffset);
            }

            Physics.SyncTransforms();
        }
    }
}
