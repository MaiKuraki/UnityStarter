using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    public enum BuildConfigurationRole
    {
        Profile,

        StepConfiguration,

        PlayerExtensionSelection,

        PlayerExtensionMarker,

        Support
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class BuildConfigurationAuthoringAttribute : Attribute
    {
        public BuildConfigurationAuthoringAttribute(BuildConfigurationRole role)
        {
            Role = role;
        }

        public BuildConfigurationRole Role { get; }

        public string OwnerStepTypeId { get; set; }

        public string Purpose { get; set; }

        public string ParameterSource { get; set; }

        public bool AllowStandaloneCreation { get; set; } = true;

        public string WiringHint { get; set; }
    }

    public sealed class BuildConfigurationReference
    {
        internal BuildConfigurationReference(
            string containerAssetPath,
            string slot,
            BuildConfigurationRole containerRole)
        {
            ContainerAssetPath = containerAssetPath ?? string.Empty;
            Slot = slot ?? string.Empty;
            ContainerRole = containerRole;
        }

        public string ContainerAssetPath { get; }
        public string Slot { get; }
        public BuildConfigurationRole ContainerRole { get; }

        public string Label => string.IsNullOrWhiteSpace(Slot)
            ? ContainerAssetPath
            : ContainerAssetPath + "  /  " + Slot;
    }

    public sealed class BuildConfigurationUsage
    {
        internal BuildConfigurationUsage(
            string title,
            string roleLabel,
            string purpose,
            string ownerLabel,
            string parameterSource,
            string wiringHint,
            bool allowStandaloneCreation,
            IReadOnlyList<BuildConfigurationReference> directReferences,
            IReadOnlyList<BuildConfigurationReference> profileReferences,
            bool scriptReferenceValid,
            BuildConfigurationRole role,
            string assetPath = "",
            string typeName = "")
        {
            Role = role;
            AssetPath = assetPath ?? string.Empty;
            TypeName = typeName ?? string.Empty;
            Title = title ?? string.Empty;
            RoleLabel = roleLabel ?? string.Empty;
            Purpose = purpose ?? string.Empty;
            OwnerLabel = ownerLabel ?? string.Empty;
            ParameterSource = parameterSource ?? string.Empty;
            WiringHint = wiringHint ?? string.Empty;
            AllowStandaloneCreation = allowStandaloneCreation;
            DirectReferences = directReferences
                ?? new ReadOnlyCollection<BuildConfigurationReference>(
                    Array.Empty<BuildConfigurationReference>());
            ProfileReferences = profileReferences
                ?? new ReadOnlyCollection<BuildConfigurationReference>(
                    Array.Empty<BuildConfigurationReference>());
            ScriptReferenceValid = scriptReferenceValid;
        }

        public BuildConfigurationRole Role { get; }
        public string AssetPath { get; }
        public string TypeName { get; }

        public bool IsRoot => Role == BuildConfigurationRole.Profile;
        public string Title { get; }
        public string RoleLabel { get; }
        public string Purpose { get; }
        public string OwnerLabel { get; }
        public string ParameterSource { get; }
        public string WiringHint { get; }
        public bool AllowStandaloneCreation { get; }
        public IReadOnlyList<BuildConfigurationReference> DirectReferences { get; }
        public IReadOnlyList<BuildConfigurationReference> ProfileReferences { get; }
        public bool ScriptReferenceValid { get; }

        public bool IsWired => IsRoot || ProfileReferences.Count > 0;

        public bool IsOrphan => !IsWired;
    }
}
