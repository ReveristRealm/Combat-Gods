using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Caps the game at a steady frame rate. Uncapped (VSync off, no target) the editor and builds render as fast as
    /// they can, which gives uneven frame timing and heats up laptops, so movement looks jerky.
    /// Runs before the first scene loads; no object needs to be placed in a scene.
    /// </summary>
    public static class FrameRateCap
    {
        public const int TargetFps = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            QualitySettings.vSyncCount = 0;          // let targetFrameRate decide; VSync would follow the monitor (e.g. 120 Hz)
            Application.targetFrameRate = TargetFps;
        }
    }
}
