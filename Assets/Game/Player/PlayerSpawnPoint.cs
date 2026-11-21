using UnityEngine;

namespace CombatGods
{
    public sealed class PlayerSpawnPoint : MonoBehaviour
    {
        public ExplorerPlayer playerPrefab;
        [Tooltip("Optional scene camera. Its URP and post-processing settings are preserved.")]
        public Camera sceneCamera;
        public ExplorerPlayer SpawnedPlayer { get; private set; }

        void Start()
        {
            // Scene-local lifetime: no persistent objects and no scene-transition system.
            if(FindAnyObjectByType<ExplorerPlayer>()) return;
            if(!playerPrefab) {Debug.LogError("Assign the ExplorerPlayer prefab to the spawn point.",this);return;}
            var position=transform.position;
            // Snap only to a surface below the marker; place the marker above the intended floor.
            if(Physics.Raycast(position+Vector3.up*.1f,Vector3.down,out var hit,5,~0,QueryTriggerInteraction.Ignore)) position=hit.point+Vector3.up*.08f;
            SpawnedPlayer=Instantiate(playerPrefab,position,transform.rotation);
            var camera=sceneCamera ? sceneCamera : Camera.main;
            if(!camera)
            {
                camera=new GameObject("Player Camera").AddComponent<Camera>();
                camera.gameObject.AddComponent<AudioListener>();
                camera.tag="MainCamera";
            }
            foreach(var other in FindObjectsByType<Camera>())
            {
                if(other==camera || other.targetTexture!=null)continue;
                other.enabled=false;
                var listener=other.GetComponent<AudioListener>();if(listener)listener.enabled=false;
            }
            camera.enabled=true;
            var audioListener=camera.GetComponent<AudioListener>();if(audioListener)audioListener.enabled=true;
            foreach(var behaviour in camera.GetComponents<MonoBehaviour>())
                if(behaviour.GetType().Name=="FreeCamera") behaviour.enabled=false;
            SpawnedPlayer.viewCamera=camera;
        }

        void OnDrawGizmos() {Gizmos.color=Color.cyan;Gizmos.DrawWireSphere(transform.position,.3f);Gizmos.DrawLine(transform.position,transform.position+transform.forward);}
    }
}
