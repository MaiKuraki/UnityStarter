using System;
using System.Collections.Generic;
using UnityEditor.Build;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [BuildStepRegistration(
        BuildStepTypeIds.AtlasPipeline,
        DisplayName = "Atlas Pipeline",
        Description = "Prepare SpriteAtlas content through the provider selected by the configuration asset.",
        Category = "Content",
        ConfigurationType = typeof(AtlasPipelineBuildConfiguration),
        ConfigurationRequired = true,
        Multiplicity = BuildStepMultiplicity.Multiple)]
    public sealed class AtlasPipelineBuildStep :
        IBuildStep,
        IBuildStepRequirementsProvider
    {
        public string StepTypeId => BuildStepTypeIds.AtlasPipeline;

        public BuildStepRequirements GetRequirements(
            BuildExecutionContext context,
            BuildStepInvocation invocation)
        {
            AtlasPipelineBuildConfiguration configuration =
                invocation.GetRequiredConfiguration<AtlasPipelineBuildConfiguration>();
            if (configuration.Mode == AtlasPipelineBuildMode.Disabled)
            {
                return BuildStepRequirements.None;
            }

            IAtlasPipelineBuildAdapter adapter = RequireAdapter(
                context,
                invocation,
                configuration);
            return adapter.GetRequirements(CreateRequest(
                context,
                invocation,
                configuration));
        }

        public bool IsApplicable(
            BuildExecutionContext context,
            BuildStepInvocation invocation)
        {
            return true;
        }

        public IReadOnlyList<string> Validate(
            BuildExecutionContext context,
            BuildStepInvocation invocation)
        {
            var errors = new List<string>();
            AtlasPipelineBuildConfiguration configuration =
                invocation.GetConfiguration<AtlasPipelineBuildConfiguration>();
            if (configuration == null)
            {
                errors.Add(
                    $"Atlas Pipeline invocation '{invocation.InvocationId}': " +
                    "no AtlasPipelineBuildConfiguration asset is assigned. " +
                    "Create one from the invocation and assign it.");
                return errors;
            }

            if (configuration.Mode == AtlasPipelineBuildMode.Disabled)
            {
                return errors;
            }

            if (configuration.Mode != AtlasPipelineBuildMode.ValidateOnly
                && configuration.Mode != AtlasPipelineBuildMode.Generate)
            {
                errors.Add(
                    $"Atlas Pipeline invocation '{invocation.InvocationId}': " +
                    $"mode value {(int)configuration.Mode} is not a defined " +
                    "AtlasPipelineBuildMode. Select ValidateOnly, Generate, or Disabled.");
                return errors;
            }

            string providerId = configuration.ProviderId?.Trim();
            if (string.IsNullOrWhiteSpace(providerId))
            {
                errors.Add(
                    $"Atlas Pipeline invocation '{invocation.InvocationId}': " +
                    "the configuration returns an empty provider id. Set ProviderId " +
                    "on the configuration asset.");
                return errors;
            }

            try
            {
                BuildIdentityPolicy.ValidateBuildIdentifier(
                    providerId,
                    "Atlas Pipeline provider identifier");
            }
            catch (ArgumentException exception)
            {
                errors.Add(exception.Message);
                return errors;
            }

            IAtlasPipelineBuildAdapter adapter;
            try
            {
                adapter = context.ResolveAtlasPipelineAdapter(invocation);
            }
            catch (Exception exception)
            {
                errors.Add(exception.Message);
                return errors;
            }

            if (adapter == null)
            {
                errors.Add(
                    $"No compatible '{providerId}' Atlas Pipeline adapter is "
                    + "available. Install a supported provider or select another "
                    + "configuration asset.");
                return errors;
            }

            AtlasPipelineBuildRequest request = CreateRequest(
                context,
                invocation,
                configuration);
            try
            {
                IReadOnlyList<string> providerErrors = adapter.Validate(request)
                    ?? Array.Empty<string>();
                for (int index = 0; index < providerErrors.Count; index++)
                {
                    if (!string.IsNullOrWhiteSpace(providerErrors[index]))
                    {
                        errors.Add(providerErrors[index]);
                    }
                }
            }
            catch (Exception exception)
            {
                errors.Add(
                    $"Atlas Pipeline provider '{providerId}' validation failed: "
                    + exception.Message);
            }

            if (errors.Count == 0
                && adapter is IAtlasPipelineBuildOutputClaimProvider claimProvider)
            {
                try
                {
                    context.RegisterExclusiveOutputPaths(
                        invocation.InvocationId,
                        claimProvider.GetExclusiveOutputPaths(request));
                }
                catch (Exception exception)
                {
                    errors.Add(
                        "Atlas Pipeline output claim validation failed: "
                        + exception.Message);
                }
            }

            return errors;
        }

        public void Execute(
            BuildExecutionContext context,
            BuildStepInvocation invocation)
        {
            AtlasPipelineBuildConfiguration configuration =
                invocation.GetRequiredConfiguration<AtlasPipelineBuildConfiguration>();
            switch (configuration.Mode)
            {
                case AtlasPipelineBuildMode.Disabled:
                    Debug.Log(
                        "[Atlas Pipeline] The build step is disabled by its "
                        + "configuration asset.");
                    return;
                case AtlasPipelineBuildMode.ValidateOnly:
                    Debug.Log(
                        "[Atlas Pipeline] Validation completed; no files were "
                        + "generated.");
                    return;
                case AtlasPipelineBuildMode.Generate:
                    IAtlasPipelineBuildAdapter adapter = RequireAdapter(
                        context,
                        invocation,
                        configuration);
                    adapter.Execute(CreateRequest(
                        context,
                        invocation,
                        configuration));
                    return;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(configuration.Mode),
                        configuration.Mode,
                        "Unsupported Atlas Pipeline build mode.");
            }
        }

        private static IAtlasPipelineBuildAdapter RequireAdapter(
            BuildExecutionContext context,
            BuildStepInvocation invocation,
            AtlasPipelineBuildConfiguration configuration)
        {
            IAtlasPipelineBuildAdapter adapter =
                context.ResolveAtlasPipelineAdapter(invocation);
            if (adapter != null)
            {
                return adapter;
            }

            throw new BuildFailedException(
                $"No compatible '{configuration.ProviderId}' Atlas Pipeline "
                + "adapter is available.");
        }

        private static AtlasPipelineBuildRequest CreateRequest(
            BuildExecutionContext context,
            BuildStepInvocation invocation,
            AtlasPipelineBuildConfiguration configuration)
        {
            return new AtlasPipelineBuildRequest(
                context,
                invocation,
                configuration);
        }
    }
}
