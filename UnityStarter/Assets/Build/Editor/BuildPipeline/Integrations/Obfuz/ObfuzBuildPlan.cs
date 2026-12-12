using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Build.Pipeline.Editor
{
    internal static class ObfuzAssemblySelection
    {
        internal static IReadOnlyList<string> Snapshot(
            IEnumerable<string> assemblyNames,
            string parameterName)
        {
            if (assemblyNames == null)
            {
                return Array.Empty<string>();
            }

            var names = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string assemblyName in assemblyNames)
            {
                if (string.IsNullOrWhiteSpace(assemblyName))
                {
                    throw new ArgumentException(
                        "Obfuz assembly names may not be empty.",
                        parameterName);
                }

                if (!string.Equals(
                        assemblyName,
                        assemblyName.Trim(),
                        StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        $"Obfuz assembly name '{assemblyName}' has surrounding whitespace.",
                        parameterName);
                }

                if (seen.Add(assemblyName))
                {
                    names.Add(assemblyName);
                }
            }

            names.Sort(StringComparer.Ordinal);
            return new ReadOnlyCollection<string>(names);
        }
    }

    internal sealed class ObfuzBuildPlan
    {
        private readonly ObfuzBuildPolicy policy;

        internal ObfuzBuildPlan(
            ObfuzBuildPolicy policy,
            bool hotUpdateObfuscationEnabled,
            IEnumerable<string> hotUpdateAssemblyNames = null)
        {
            this.policy = policy
                ?? throw new ArgumentNullException(nameof(policy));
            HotUpdateObfuscationEnabled = hotUpdateObfuscationEnabled;
            HotUpdateAssemblyNames = ObfuzAssemblySelection.Snapshot(
                hotUpdateAssemblyNames,
                nameof(hotUpdateAssemblyNames));
        }

        internal ObfuzBuildPolicy Policy => policy;
        internal string PolicyId => policy.PolicyId;
        internal ObfuzProvisioningProfile ProvisioningProfile =>
            policy.ProvisioningProfile;
        internal bool PlayerObfuscationEnabled =>
            policy.EnablePlayerObfuscation;
        internal bool HotUpdateObfuscationEnabled { get; }
        internal IReadOnlyList<string> HotUpdateAssemblyNames { get; }
        internal ObfuzPassPreset PassPreset => policy.PassPreset;
        internal bool EligibleForRelease => policy.EligibleForRelease;
        internal bool AllowReleaseWithoutObfuscation =>
            policy.AllowReleaseWithoutObfuscation;

        internal bool RequiresAnyObfuscation =>
            PlayerObfuscationEnabled || HotUpdateObfuscationEnabled;

        internal bool RequiresProvisioning =>
            RequiresAnyObfuscation && ProvisioningProfile != null;
    }

    internal sealed class ObfuzBuildPlanResolution
    {
        internal ObfuzBuildPlanResolution(
            ObfuzBuildPlan plan,
            IReadOnlyList<string> errors)
        {
            Plan = plan;
            Errors = errors ?? Array.Empty<string>();
        }

        internal ObfuzBuildPlan Plan { get; }
        internal IReadOnlyList<string> Errors { get; }
    }
}
