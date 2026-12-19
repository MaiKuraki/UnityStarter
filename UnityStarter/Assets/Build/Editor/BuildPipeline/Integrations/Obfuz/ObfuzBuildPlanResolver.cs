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
            HotUpdateBuildConfiguration hotUpdateConfiguration =
                ResolveHotUpdateConfiguration(context, errors);
            if (errors.Count > 0)
            {
                return new ObfuzBuildPlanResolution(null, errors);
            }

            ObfuzBuildPolicy playerPolicy = null;
            if (playerConfiguration != null)
            {
                playerPolicy = playerConfiguration.BuildPolicy;
                if (playerPolicy == null)
                {
                    errors.Add(
                        "The Obfuz Player extension requires an ObfuzBuildPolicy.");
                }
            }

            bool hotUpdateObfuscated =
                hotUpdateConfiguration != null
                && string.Equals(
                    hotUpdateConfiguration.ProviderId,
                    HybridCLRObfuzProviderIds.ProviderId,
                    StringComparison.OrdinalIgnoreCase);
            ObfuzBuildPolicy hotUpdatePolicy = null;
            ObfuzHotUpdateAssemblyScope hotUpdateScope = null;
            if (hotUpdateObfuscated)
            {
                var obfuzConfiguration =
                    hotUpdateConfiguration as HybridCLRObfuzBuildConfiguration;
                if (obfuzConfiguration == null)
                {
                    errors.Add(
                        "The HybridCLR + Obfuz HotUpdate provider requires " +
                        "a HybridCLRObfuzBuildConfiguration.");
                }
                else
                {
                    hotUpdatePolicy = obfuzConfiguration.ObfuzPolicy;
                    if (hotUpdatePolicy == null)
                    {
                        errors.Add(
                            "The HybridCLR + Obfuz HotUpdate provider requires " +
                            "an ObfuzBuildPolicy on its configuration.");
                    }

                    try
                    {
                        hotUpdateScope =
                            ObfuzHotUpdateAssemblyScopeResolver.Resolve(
                                obfuzConfiguration,
                                context.Request);
                    }
                    catch (Exception exception) when (
                        !(exception is OutOfMemoryException))
                    {
                        errors.Add(
                            "HybridCLR + Obfuz hot-update assembly scope is invalid: "
                            + exception.Message);
                    }
                }
            }

            if (playerPolicy != null
                && hotUpdatePolicy != null
                && !ReferenceEquals(playerPolicy, hotUpdatePolicy))
            {
                errors.Add(
                    "The Obfuz Player extension and the HybridCLR + Obfuz " +
                    "HotUpdate provider must reference the same " +
                    "ObfuzBuildPolicy asset.");
            }

            if (errors.Count > 0)
            {
                return new ObfuzBuildPlanResolution(null, errors);
            }

            ObfuzBuildPolicy policy = playerPolicy ?? hotUpdatePolicy;
            if (policy == null)
            {
                return new ObfuzBuildPlanResolution(
                    null,
                    Array.Empty<string>());
            }

            return ResolvePolicy(
                policy,
                hotUpdateObfuscated,
                context.Request.Purpose,
                hotUpdateScope);
        }

        internal static ObfuzBuildPlanResolution ResolvePolicy(
            ObfuzBuildPolicy policy,
            bool hotUpdateObfuscated,
            BuildPurpose purpose,
            ObfuzHotUpdateAssemblyScope hotUpdateScope = null)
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
                effectiveHotUpdateObfuscation,
                effectiveHotUpdateObfuscation
                    ? hotUpdateScope
                    : ObfuzHotUpdateAssemblyScope.Empty);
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

        private static HotUpdateBuildConfiguration ResolveHotUpdateConfiguration(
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
                    return selected;
                }

                selected = configuration;
            }

            return selected;
        }
    }
}
