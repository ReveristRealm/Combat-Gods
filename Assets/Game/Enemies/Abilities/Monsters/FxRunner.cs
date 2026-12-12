using System.Collections;
using UnityEngine;

namespace CombatGods
{
    public class FxRunner : MonoBehaviour
    {
        public IEnumerator Stop(float seconds)
        {
            if (Time.timeScale < 0.99f) yield break;          // paused or already in hitstop
            Time.timeScale = 0.06f;
            yield return new WaitForSecondsRealtime(seconds);
            if (Mathf.Approximately(Time.timeScale, 0.06f)) Time.timeScale = 1f;   // leave a pause menu alone
        }
    }
}
