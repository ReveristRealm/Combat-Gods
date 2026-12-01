using System.Collections;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Finishes setting up the Autumn Ruins once the scene is where it belongs.
    /// ShrinePassage moves an additively loaded scene after its objects have woken, and
    /// EnemyBrain saves its home position when it wakes. So the enemy is saved inactive and
    /// switched on here, after the move and after the NavMesh has been added at the new place.
    /// </summary>
    public sealed class RuinsSceneSetup : MonoBehaviour
    {
        [SerializeField] private NavMeshSurface navigation;
        [Tooltip("Saved inactive in the scene.")]
        [SerializeField] private GameObject[] enemies;
        [Tooltip("Stops the player walking off the south end when the scene is played on its own.")]
        [SerializeField] private GameObject standaloneBackstop;

        private IEnumerator Start()
        {
            bool joinedToRoute = gameObject.scene != SceneManager.GetActiveScene();
            if (joinedToRoute && standaloneBackstop)
                standaloneBackstop.SetActive(false);

            if (navigation)
            {
                navigation.RemoveData();
                navigation.AddData();
            }

            yield return null;

            foreach (GameObject enemy in enemies)
            {
                if (enemy)
                    enemy.SetActive(true);
            }
        }
    }
}
