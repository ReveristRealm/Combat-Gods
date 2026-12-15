using System.Collections;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Minimal "player dies" handling so enemies have real stakes: when the player's Health hits zero,
    /// wait a moment, put the player back at where they started with full health.
    /// Lives on its own component so ExplorerPlayer.cs doesn't need changes. Replace with the team's
    /// game-over / respawn flow when that exists.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(CharacterController))]
    public class PlayerRespawn : MonoBehaviour
    {
        public float respawnDelay = 2.5f;
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        Health health;
        CharacterController controller;

        void Start()
        {
            spawnPosition = transform.position; spawnRotation = transform.rotation;
            health = GetComponent<Health>(); controller = GetComponent<CharacterController>();
            health.Died += OnDied;
        }

        void OnDestroy() { if (health) health.Died -= OnDied; }

        void OnDied() { StartCoroutine(Respawn()); }

        IEnumerator Respawn()
        {
            Debug.Log("Player defeated - respawning.");
            var message = DeathScreen.Show(transform, Checkpoint.TryGetRespawn(out _, out _));
            yield return new WaitForSeconds(respawnDelay);
            Destroy(message);
            var position = spawnPosition; var rotation = spawnRotation;
            // Last route checkpoint touched, if any (Assets/Checkpoints); otherwise where the player started.
            if (Checkpoint.TryGetRespawn(out var checkpointPosition, out var checkpointRotation))
            { position = checkpointPosition; rotation = checkpointRotation; }
            controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            controller.enabled = true;
            health.ResetHealth();
            foreach (var seal in FindObjectsByType<ShrineArenaSeal>(FindObjectsSortMode.None))
                seal.ReopenEntrance();
        }
    }
}
