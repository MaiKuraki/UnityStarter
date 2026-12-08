using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Persistent ordered selection of Player build extension markers. This asset selects
    /// and orders extensions; Player-wide build settings remain on BuildProfile.
    /// </summary>
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.PlayerExtensionSelection,
        Purpose = "Persistent ordered selection of Player build extension markers. A player invocation with no selection still builds a normal, unextended Player.",
        ParameterSource = "Vendor-owned settings. This asset records selection and order only.",
        WiringHint = "Assign to a Build Profile 'player' invocation. Add provider markers from the extension list. Leave the invocation configuration empty when no extension is needed.")]
    [CreateAssetMenu(
        menuName = "CycloneGames/Build/Player Extensions/Selection",
        fileName = "PlayerBuildExtensionSelection")]
    public sealed class PlayerBuildExtensionSelection : ScriptableObject
    {
        [Tooltip("Provider-owned extensions around the Unity Player build. They begin in list order and are disposed in reverse order after BuildPlayer. An empty list builds an unextended Player.")]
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
