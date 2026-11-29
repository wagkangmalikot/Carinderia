using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Lighter settings for the browser build (iPad / iPhone Safari especially): hard, short-range shadows from one
    /// cascade, no MSAA, one pixel light. The page itself also renders at a lower pixel ratio on touch screens
    /// (see the KainNa WebGL template).
    /// </summary>
    public static class Performance
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        public const bool Web = true;
#else
        public const bool Web = false;
#endif

        public static void ApplyWebQuality()
        {
            QualitySettings.antiAliasing = 0;
            QualitySettings.shadows = ShadowQuality.HardOnly;
            QualitySettings.shadowResolution = ShadowResolution.Low;
            QualitySettings.shadowCascades = 1;
            QualitySettings.shadowDistance = 16f;
            QualitySettings.pixelLightCount = 1;
            QualitySettings.softParticles = false;
            QualitySettings.vSyncCount = 0;
        }
    }
}
