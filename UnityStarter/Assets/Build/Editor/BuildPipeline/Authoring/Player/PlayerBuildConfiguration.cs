using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>Optional ordered selection of Player build extensions.</summary>
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.PlayerExtension,
        Purpose = "Optional ordered selection of Player build extensions. A player invocation with no configuration still builds a normal, unextended Player.",
        ParameterSource = "Vendor-owned settings. This asset records selection and order only.",
        WiringHint = "Assign to a BuildData 'player' invocation. Add provider markers from the extension list. Leave the invocation configuration empty when no extension is needed.")]
    [CreateAssetMenu(
        menuName = "CycloneGames/Build/Player Build Configuration",
        fileName = "PlayerBuildConfig")]
    public sealed class PlayerBuildConfiguration : ScriptableObject
    {
        [Tooltip("Ordered, provider-owned extensions applied around the Unity Player build. An empty list builds an unextended Player.")]
        [SerializeField] private PlayerBuildExtensionConfiguration[] extensions =
            Array.Empty<PlayerBuildExtensionConfiguration>();

        public IReadOnlyList<PlayerBuildExtensionConfiguration> Extensions
        {
            get
            {
                if (extensions == null || extensions.Length == 0)
                {
                    return Array.Empty<PlayerBuildExtensionConfiguration>();
                }

                var snapshot = new PlayerBuildExtensionConfiguration[extensions.Length];
                Array.Copy(extensions, snapshot, extensions.Length);
                return new ReadOnlyCollection<PlayerBuildExtensionConfiguration>(snapshot);
            }
        }
    }
}
