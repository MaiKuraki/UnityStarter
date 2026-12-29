using System;

namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// Lighting facts collected from the scene that plays the persistent role. The persistent scene is active
    /// for a moment during every transition, so its render settings apply to the whole session while they are
    /// in effect; a scene that owns lighting would therefore leak lighting into every transition.
    /// </summary>
    public readonly struct SceneFlowEditorSceneLighting
    {
        public SceneFlowEditorSceneLighting(
            int lightCount,
            int lightProbeGroupCount,
            int reflectionProbeCount,
            int rendererCount,
            bool hasSkybox,
            bool hasBakedLightingData,
            bool sceneLevelSettingsVerified)
        {
            if (lightCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(lightCount));
            }

            if (lightProbeGroupCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(lightProbeGroupCount));
            }

            if (reflectionProbeCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(reflectionProbeCount));
            }

            if (rendererCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(rendererCount));
            }

            LightCount = lightCount;
            LightProbeGroupCount = lightProbeGroupCount;
            ReflectionProbeCount = reflectionProbeCount;
            RendererCount = rendererCount;
            HasSkybox = hasSkybox;
            HasBakedLightingData = hasBakedLightingData;
            SceneLevelSettingsVerified = sceneLevelSettingsVerified;
        }

        public int LightCount { get; }

        public int LightProbeGroupCount { get; }

        public int ReflectionProbeCount { get; }

        /// <summary>Every renderer is treated as light receiving, because a renderer can be lit at any time.</summary>
        public int RendererCount { get; }

        public bool HasSkybox { get; }

        public bool HasBakedLightingData { get; }

        /// <summary>
        /// False when the scene level render settings could not be read. The engine exposes them through the
        /// active scene only, so an unverified scene is never reported as lighting neutral.
        /// </summary>
        public bool SceneLevelSettingsVerified { get; }
    }
}
