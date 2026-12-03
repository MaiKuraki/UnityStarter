using System;
using System.Collections.Generic;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    public enum AtlasPipelineBuildMode
    {
        Disabled = 0,
        ValidateOnly = 1,
        Generate = 2
    }

    /// <summary>
    /// Provider-neutral configuration for one atlas-pipeline invocation.
    /// The concrete asset type selects the registered provider.
    /// </summary>
    public abstract class AtlasPipelineBuildConfiguration : ScriptableObject
    {
        [SerializeField] private AtlasPipelineBuildMode mode =
            AtlasPipelineBuildMode.Disabled;

        public abstract string ProviderId { get; }
        public AtlasPipelineBuildMode Mode => mode;
    }

    /// <summary>
    /// Provider-neutral input for atlas validation and generation.
    /// </summary>
    public sealed class AtlasPipelineBuildRequest
    {
        public AtlasPipelineBuildRequest(
            BuildExecutionContext context,
            BuildStepInvocation invocation,
            AtlasPipelineBuildConfiguration configuration)
        {
            Context = context ?? throw new ArgumentNullException(nameof(context));
            Invocation = invocation ?? throw new ArgumentNullException(nameof(invocation));
            Configuration = configuration
                ?? throw new ArgumentNullException(nameof(configuration));
        }

        public BuildExecutionContext Context { get; }
        public BuildStepInvocation Invocation { get; }
        public AtlasPipelineBuildConfiguration Configuration { get; }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class AtlasPipelineAdapterRegistrationAttribute : Attribute
    {
        public AtlasPipelineAdapterRegistrationAttribute(
            string providerId,
            Type configurationType)
        {
            if (string.IsNullOrWhiteSpace(providerId))
            {
                throw new ArgumentException(
                    "Atlas Pipeline adapter provider id is required.",
                    nameof(providerId));
            }

            BuildIdentityPolicy.ValidateBuildIdentifier(
                providerId,
                "Atlas Pipeline adapter provider id");

            if (configurationType == null)
            {
                throw new ArgumentNullException(nameof(configurationType));
            }

            if (!typeof(AtlasPipelineBuildConfiguration).IsAssignableFrom(configurationType)
                || configurationType.IsAbstract
                || configurationType.ContainsGenericParameters)
            {
                throw new ArgumentException(
                    "Atlas Pipeline adapter configuration type must be a concrete "
                    + "AtlasPipelineBuildConfiguration.",
                    nameof(configurationType));
            }

            ProviderId = providerId.Trim();
            ConfigurationType = configurationType;
        }

        public string ProviderId { get; }
        public Type ConfigurationType { get; }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class AtlasPipelineProviderAuthoringAttribute : Attribute
    {
        public AtlasPipelineProviderAuthoringAttribute(
            string providerId,
            string displayName)
        {
            if (string.IsNullOrWhiteSpace(providerId))
            {
                throw new ArgumentException(
                    "Atlas Pipeline provider authoring id is required.",
                    nameof(providerId));
            }

            BuildIdentityPolicy.ValidateBuildIdentifier(
                providerId,
                "Atlas Pipeline provider authoring id");

            if (string.IsNullOrWhiteSpace(displayName))
            {
                throw new ArgumentException(
                    "Atlas Pipeline provider display name is required.",
                    nameof(displayName));
            }

            ProviderId = providerId.Trim();
            DisplayName = displayName.Trim();
        }

        public string ProviderId { get; }
        public string DisplayName { get; }
        public string Description { get; set; }
        public string[] RequiredEditorTypeNames { get; set; } = Array.Empty<string>();
        public int Order { get; set; }
    }

    public sealed class AtlasPipelineProviderDescriptor
    {
        internal AtlasPipelineProviderDescriptor(
            string providerId,
            string displayName,
            string description,
            int order,
            Type configurationType,
            Type adapterType,
            bool dependencyAvailable)
        {
            ProviderId = providerId ?? throw new ArgumentNullException(nameof(providerId));
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
            Description = description ?? string.Empty;
            Order = order;
            ConfigurationType = configurationType
                ?? throw new ArgumentNullException(nameof(configurationType));
            AdapterType = adapterType;
            DependencyAvailable = dependencyAvailable;
        }

        public string ProviderId { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public int Order { get; }
        public Type ConfigurationType { get; }
        public Type AdapterType { get; }
        public bool AdapterAvailable => AdapterType != null;
        public bool DependencyAvailable { get; }
        public bool IsAvailable => AdapterAvailable && DependencyAvailable;
    }

    /// <summary>
    /// Provider-owned strategy for one atlas-pipeline invocation.
    /// Generic mode handling remains in AtlasPipelineBuildStep.
    /// </summary>
    public interface IAtlasPipelineBuildAdapter
    {
        string ProviderId { get; }
        Type ConfigurationType { get; }
        BuildStepRequirements GetRequirements(AtlasPipelineBuildRequest request);
        IReadOnlyList<string> Validate(AtlasPipelineBuildRequest request);
        void Execute(AtlasPipelineBuildRequest request);
    }

    /// <summary>
    /// Optional provider contract for absolute output paths that must not overlap.
    /// </summary>
    public interface IAtlasPipelineBuildOutputClaimProvider
    {
        IReadOnlyList<string> GetExclusiveOutputPaths(
            AtlasPipelineBuildRequest request);
    }
}
