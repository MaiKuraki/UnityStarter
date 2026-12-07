using System;
using System.Collections.Generic;

namespace Build.Pipeline.Editor
{
    internal static class ObfuzBuildPlanResolver
    {
        internal static ObfuzBuildPlanResolution Resolve(
            BuildExecutionContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            var errors = new List<string>();
            ObfuzPlayerBuildExtensionConfiguration playerConfiguration =
                ResolvePlayerConfiguration(context, errors);
            bool? hotUpdateObfuscated =
                ResolveHotUpdateObfuscation(context, errors);
            if (errors.Count > 0)
            {
                return new ObfuzBuildPlanResolution(null, errors);
            }

            if (playerConfiguration == null)
            {
                if (hotUpdateObfuscated != true)
                {
                    return new ObfuzBuildPlanResolution(
                        null,
                        Array.Empty<string>());
                }

                return new ObfuzBuildPlanResolution(
                    null,
                    new[]
                    {
                        "The HotUpdate provider uses HybridCLR + Obfuz, but no Obfuz Player policy is selected. Add an Obfuz Player extension with an ObfuzBuildPolicy."
                    });
            }

            ObfuzBuildPolicy policy = playerConfiguration.BuildPolicy;
            if (policy == null)
            {
                return new ObfuzBuildPlanResolution(
                    null,
                    new[]
                    {
                        "The Obfuz Player extension requires an ObfuzBuildPolicy."
                    });
            }

            return ResolvePolicy(
                policy,
                hotUpdateObfuscated == true,
                context.Request.Purpose);
        }

        internal static ObfuzBuildPlanResolution ResolvePolicy(
            ObfuzBuildPolicy policy,
            bool hotUpdateObfuscated,
            BuildPurpose purpose)
        {
            if (policy == null)
            {
                throw new ArgumentNullException(nameof(policy));
            }

            var errors = new List<string>();
            errors.AddRange(policy.ValidateConfiguration());

            bool effectiveHotUpdateObfuscation;
            switch (policy.HotUpdatePolicy)
            {
                case ObfuzHotUpdatePolicy.Inherit:
                    effectiveHotUpdateObfuscation = hotUpdateObfuscated;
                    break;
                case ObfuzHotUpdatePolicy.Required:
                    effectiveHotUpdateObfuscation = hotUpdateObfuscated;
                    if (!hotUpdateObfuscated)
                    {
                        errors.Add(
                            $"Obfuz build policy '{policy.PolicyId}' requires the " +
                            "HotUpdate invocation to use HybridCLR + Obfuz.");
                    }

                    break;
                case ObfuzHotUpdatePolicy.Forbidden:
                    effectiveHotUpdateObfuscation = false;
                    if (hotUpdateObfuscated)
                    {
                        errors.Add(
                            $"Obfuz build policy '{policy.PolicyId}' forbids " +
                            "HotUpdate obfuscation, but the selected provider is " +
                            "HybridCLR + Obfuz.");
                    }

                    break;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(policy),
                        policy.HotUpdatePolicy,
                        "Unsupported Obfuz HotUpdate policy.");
            }

            if (policy.PassPreset == ObfuzPassPreset.Disabled
                && (policy.EnablePlayerObfuscation
                    || effectiveHotUpdateObfuscation))
            {
                errors.Add(
                    "Obfuz Pass Preset Disabled requires both Player and " +
                    "HotUpdate obfuscation to be disabled.");
            }

            bool fullObfuscation =
                policy.EnablePlayerObfuscation
                && effectiveHotUpdateObfuscation;
            if (purpose == BuildPurpose.Release
                && !policy.EligibleForRelease)
            {
                errors.Add(
                    $"Obfuz build policy '{policy.PolicyId}' is not eligible " +
                    "for a Release build.");
            }
            else if (purpose == BuildPurpose.Release
                && !fullObfuscation
                && !policy.AllowReleaseWithoutObfuscation)
            {
                errors.Add(
                    $"Obfuz build policy '{policy.PolicyId}' is not valid for " +
                    "a Release build. Enable Player and HotUpdate obfuscation, " +
                    "or explicitly allow a release without Obfuz.");
            }

            ObfuzBuildPlan plan = new ObfuzBuildPlan(
                policy,
                effectiveHotUpdateObfuscation);
            return new ObfuzBuildPlanResolution(plan, errors);
        }

        private static ObfuzPlayerBuildExtensionConfiguration
            ResolvePlayerConfiguration(
                BuildExecutionContext context,
                ICollection<string> errors)
        {
            ObfuzPlayerBuildExtensionConfiguration selected = null;
            IReadOnlyList<CompiledBuildStep> plan = context.Plan;
            for (int index = 0; index < plan.Count; index++)
            {
                CompiledBuildStep compiled = plan[index];
                if (!compiled.IsApplicable
                    || !string.Equals(
                        compiled.Invocation.StepTypeId,
                        BuildStepTypeIds.Player,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var selection =
                    compiled.Invocation.Configuration as PlayerBuildExtensionSelection;
                if (selection == null)
                {
                    continue;
                }

                IReadOnlyList<PlayerBuildExtensionConfiguration> extensions =
                    selection.Extensions;
                for (int extensionIndex = 0;
                     extensionIndex < extensions.Count;
                     extensionIndex++)
                {
                    if (!(extensions[extensionIndex]
                          is ObfuzPlayerBuildExtensionConfiguration obfuz))
                    {
                        continue;
                    }

                    if (selected != null)
                    {
                        errors.Add(
                            "The build plan selects more than one Obfuz Player " +
                            "extension configuration.");
                        return selected;
                    }

                    selected = obfuz;
                }
            }

            return selected;
        }

        private static bool? ResolveHotUpdateObfuscation(
            BuildExecutionContext context,
            ICollection<string> errors)
        {
            HotUpdateBuildConfiguration selected = null;
            IReadOnlyList<CompiledBuildStep> plan = context.Plan;
            for (int index = 0; index < plan.Count; index++)
            {
                CompiledBuildStep compiled = plan[index];
                if (!compiled.IsApplicable
                    || !string.Equals(
                        compiled.Invocation.StepTypeId,
                        BuildStepTypeIds.HotUpdate,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!(compiled.Invocation.Configuration
                      is HotUpdateBuildConfiguration configuration))
                {
                    continue;
                }

                if (selected != null)
                {
                    errors.Add(
                        "The build plan selects more than one applicable " +
                        "HotUpdate provider configuration.");
                    return null;
                }

                selected = configuration;
            }

            return selected != null
                && string.Equals(
                    selected.ProviderId,
                    HybridCLRHotUpdateProviderIds.Obfuz,
                    StringComparison.OrdinalIgnoreCase);
        }
    }
}
