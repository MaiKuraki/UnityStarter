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

    /// <summary>
    /// Separates active hot-update members from the explicit Obfuz obfuscation
    /// set and validates that non-obfuscated members referencing obfuscated
    /// assemblies are explicitly configured as Obfuz passthrough assemblies.
    /// </summary>
    internal sealed class ObfuzHotUpdateAssemblyScope
    {
        internal ObfuzHotUpdateAssemblyScope(
            IReadOnlyList<string> hotUpdateAssemblyNames,
            IReadOnlyList<string> obfuscatedAssemblyNames,
            IReadOnlyList<string> nonObfuscatedButReferencingObfuscatedAssemblyNames)
        {
            HotUpdateAssemblyNames = hotUpdateAssemblyNames
                ?? throw new ArgumentNullException(nameof(hotUpdateAssemblyNames));
            ObfuscatedAssemblyNames = obfuscatedAssemblyNames
                ?? throw new ArgumentNullException(nameof(obfuscatedAssemblyNames));
            NonObfuscatedButReferencingObfuscatedAssemblyNames =
                nonObfuscatedButReferencingObfuscatedAssemblyNames
                ?? throw new ArgumentNullException(
                    nameof(nonObfuscatedButReferencingObfuscatedAssemblyNames));
        }

        internal static ObfuzHotUpdateAssemblyScope Empty { get; } =
            new ObfuzHotUpdateAssemblyScope(
                Array.Empty<string>(),
                Array.Empty<string>(),
                Array.Empty<string>());

        internal IReadOnlyList<string> HotUpdateAssemblyNames { get; }
        internal IReadOnlyList<string> ObfuscatedAssemblyNames { get; }
        internal IReadOnlyList<string>
            NonObfuscatedButReferencingObfuscatedAssemblyNames { get; }
    }

    internal static class ObfuzHotUpdateAssemblyScopeResolver
    {
        internal static ObfuzHotUpdateAssemblyScope Resolve(
            HybridCLRBuildConfiguration configuration,
            BuildRequest request)
        {
            if (configuration == null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            var assemblies = new List<ResolvedHotUpdateAssembly>();
            var seenNames = new HashSet<string>(StringComparer.Ordinal);
            var seenPaths = new HashSet<string>(StringComparer.Ordinal);
            IReadOnlyList<HybridCLRAssemblyOutputGroup> activeGroups =
                configuration.GetActiveAssemblyOutputGroups(request);
            for (int groupIndex = 0; groupIndex < activeGroups.Count; groupIndex++)
            {
                HybridCLRAssemblyOutputGroup group = activeGroups[groupIndex];
                HotUpdateAssemblyGraph graph = group.ResolveAssemblies();
                for (int assemblyIndex = 0;
                     assemblyIndex < graph.OrderedAssemblies.Count;
                     assemblyIndex++)
                {
                    ResolvedHotUpdateAssembly assembly =
                        graph.OrderedAssemblies[assemblyIndex];
                    if (!seenNames.Add(assembly.Name))
                    {
                        throw new InvalidOperationException(
                            $"Hot-update assembly '{assembly.Name}' is declared " +
                            "by more than one active assembly output group.");
                    }

                    if (!seenPaths.Add(assembly.AssetPath))
                    {
                        throw new InvalidOperationException(
                            "Hot-update assembly definition path is listed " +
                            $"more than once across active groups: '{assembly.AssetPath}'.");
                    }

                    assemblies.Add(assembly);
                }
            }

            IReadOnlyList<string> explicitObfuscationSet =
                ObfuzIntegrator.GetEffectiveObfuscatedAssemblyNames();
            IReadOnlyList<string> obfuscationRelativeSet =
                ObfuzIntegrator.GetEffectiveObfuscationRelativeAssemblyNames();
            return Resolve(
                assemblies,
                explicitObfuscationSet,
                obfuscationRelativeSet);
        }

        internal static ObfuzHotUpdateAssemblyScope Resolve(
            IReadOnlyList<ResolvedHotUpdateAssembly> hotUpdateAssemblies,
            IEnumerable<string> explicitObfuscatedAssemblyNames,
            IEnumerable<string> obfuscationRelativeAssemblyNames)
        {
            if (hotUpdateAssemblies == null)
            {
                throw new ArgumentNullException(nameof(hotUpdateAssemblies));
            }

            IReadOnlyList<string> obfuscationSet =
                ObfuzAssemblySelection.Snapshot(
                    explicitObfuscatedAssemblyNames,
                    nameof(explicitObfuscatedAssemblyNames));
            IReadOnlyList<string> obfuscationRelativeSet =
                ObfuzAssemblySelection.Snapshot(
                    obfuscationRelativeAssemblyNames,
                    nameof(obfuscationRelativeAssemblyNames));
            var obfuscationSetLookup = new HashSet<string>(
                obfuscationSet,
                StringComparer.Ordinal);
            var obfuscationRelativeLookup = new HashSet<string>(
                obfuscationRelativeSet,
                StringComparer.Ordinal);
            for (int index = 0; index < obfuscationSet.Count; index++)
            {
                if (!obfuscationRelativeLookup.Contains(obfuscationSet[index]))
                {
                    throw new InvalidOperationException(
                        $"Obfuz obfuscated assembly '{obfuscationSet[index]}' is " +
                        "missing from the Obfuz obfuscation-relative assembly list.");
                }
            }

            var configuredPassthrough = new HashSet<string>(
                obfuscationRelativeLookup,
                StringComparer.Ordinal);
            configuredPassthrough.ExceptWith(obfuscationSetLookup);

            var memberNames = new List<string>(hotUpdateAssemblies.Count);
            var obfuscatedNames = new List<string>();
            var passthroughNames = new List<string>();
            var missingPassthrough = new List<string>();
            var seenNames = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < hotUpdateAssemblies.Count; index++)
            {
                ResolvedHotUpdateAssembly assembly = hotUpdateAssemblies[index];
                if (assembly == null)
                {
                    throw new ArgumentException(
                        "Hot-update assembly scope may not contain null entries.",
                        nameof(hotUpdateAssemblies));
                }

                if (string.IsNullOrWhiteSpace(assembly.Name)
                    || !string.Equals(
                        assembly.Name,
                        assembly.Name.Trim(),
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "Hot-update assembly has an empty or untrimmed name: " +
                        $"'{assembly.AssetPath}'.");
                }

                if (!seenNames.Add(assembly.Name))
                {
                    throw new InvalidOperationException(
                        $"Hot-update assembly '{assembly.Name}' is listed more than once in the active scope.");
                }

                memberNames.Add(assembly.Name);
                if (obfuscationSetLookup.Contains(assembly.Name))
                {
                    obfuscatedNames.Add(assembly.Name);
                    continue;
                }

                string obfuscatedReference = null;
                for (int referenceIndex = 0;
                     referenceIndex < assembly.References.Count;
                     referenceIndex++)
                {
                    string reference = assembly.References[referenceIndex];
                    if (obfuscationSetLookup.Contains(reference))
                    {
                        obfuscatedReference = reference;
                        break;
                    }
                }

                if (obfuscatedReference == null)
                {
                    continue;
                }

                passthroughNames.Add(assembly.Name);
                if (!configuredPassthrough.Contains(assembly.Name))
                {
                    missingPassthrough.Add(
                        $"'{assembly.Name}' (references '{obfuscatedReference}')");
                }
            }

            if (missingPassthrough.Count > 0)
            {
                missingPassthrough.Sort(StringComparer.Ordinal);
                throw new InvalidOperationException(
                    "Hot-update assemblies that are not obfuscated but reference " +
                    "an obfuscated assembly must be explicitly configured in " +
                    "ProjectSettings/Obfuz.asset under Non Obfuscated But " +
                    "Referencing Obfuscated Assemblies (or explicitly listed in " +
                    "Assemblies To Obfuscate): " +
                    string.Join(", ", missingPassthrough) + ".");
            }

            memberNames.Sort(StringComparer.Ordinal);
            obfuscatedNames.Sort(StringComparer.Ordinal);
            passthroughNames.Sort(StringComparer.Ordinal);
            return new ObfuzHotUpdateAssemblyScope(
                new ReadOnlyCollection<string>(memberNames),
                new ReadOnlyCollection<string>(obfuscatedNames),
                new ReadOnlyCollection<string>(passthroughNames));
        }
    }

    internal sealed class ObfuzBuildPlan
    {
        private readonly ObfuzBuildPolicy policy;

        internal ObfuzBuildPlan(
            ObfuzBuildPolicy policy,
            bool hotUpdateObfuscationEnabled,
            ObfuzHotUpdateAssemblyScope hotUpdateScope = null)
        {
            this.policy = policy
                ?? throw new ArgumentNullException(nameof(policy));
            HotUpdateObfuscationEnabled = hotUpdateObfuscationEnabled;
            HotUpdateScope =
                hotUpdateScope ?? ObfuzHotUpdateAssemblyScope.Empty;
        }

        internal ObfuzBuildPolicy Policy => policy;
        internal string PolicyId => policy.PolicyId;
        internal ObfuzProvisioningProfile ProvisioningProfile =>
            policy.ProvisioningProfile;
        internal bool PlayerObfuscationEnabled =>
            policy.EnablePlayerObfuscation;
        internal bool HotUpdateObfuscationEnabled { get; }
        internal ObfuzHotUpdateAssemblyScope HotUpdateScope { get; }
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
