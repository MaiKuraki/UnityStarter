using System;
using System.Collections.Generic;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Checks authoring conventions that span several assets. Only the
    /// configurations selected by the current recipe are inspected, so a project
    /// that leaves out HybridCLR or YooAsset is unaffected.
    /// </summary>
    internal sealed class BuildConventionValidator : IBuildPreflightProvisioner
    {
        private const string AssetsPrefix = "Assets/";

        public string ProvisionerId => "build-conventions";

        public IReadOnlyList<string> Validate(BuildExecutionContext context)
        {
            var errors = new List<string>();
            if (context?.Plan == null)
            {
                return errors;
            }

            var groupOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var assemblyDirectories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var packageOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (CompiledBuildStep step in context.Plan)
            {
                if (!step.IsApplicable
                    || step.Invocation.Configuration == null)
                {
                    continue;
                }

                if (step.Invocation.Configuration is HybridCLRBuildConfiguration hybrid)
                {
                    ValidateHybridClr(
                        hybrid,
                        step.Invocation,
                        groupOwners,
                        assemblyDirectories,
                        errors);
                }
                else if (step.Invocation.Configuration is YooAssetBuildConfiguration content)
                {
                    ValidateYooAsset(content, step.Invocation, packageOwners, errors);
                }
            }

            return errors;
        }

        public IDisposable Begin(BuildExecutionContext context)
        {
            return null;
        }

        private static void ValidateHybridClr(
            HybridCLRBuildConfiguration configuration,
            BuildStepInvocation invocation,
            IDictionary<string, string> groupOwners,
            IDictionary<string, string> assemblyDirectories,
            ICollection<string> errors)
        {
            string invocationOwner =
                $"Hot-update invocation '{invocation.InvocationId}'";
            IReadOnlyList<HybridCLRAssemblyOutputGroup> groups =
                configuration.AssemblyOutputGroups;
            string aotDirectory = DescribeDirectory(
                configuration.AOTDllOutputDirectoryPath,
                invocationOwner + " AOT metadata output",
                errors);
            foreach (HybridCLRAssemblyOutputGroup group in groups)
            {
                string groupId = group.DeploymentGroupId?.Trim();
                string groupOwner =
                    invocationOwner + " assembly output group '" +
                    (string.IsNullOrEmpty(groupId) ? "<empty>" : groupId) + "'";
                ValidateGate(group.CapabilityGate, groupOwner, errors);

                if (string.IsNullOrEmpty(groupId))
                {
                    errors.Add(groupOwner + " has no deployment group id.");
                }
                else if (groupOwners.TryGetValue(groupId, out string existingOwner))
                {
                    errors.Add(
                        groupOwner + " reuses deployment group id '" + groupId +
                        "' already declared by " + existingOwner + ".");
                }
                else
                {
                    groupOwners[groupId] = groupOwner;
                }

                if (group.AssemblyNames.Count == 0)
                {
                    errors.Add(groupOwner + " declares no assembly definition.");
                }

                string outputDirectory = DescribeDirectory(
                    group.DllOutputDirectoryPath,
                    groupOwner + " DLL output",
                    errors);
                if (outputDirectory == null)
                {
                    continue;
                }

                if (string.Equals(
                        outputDirectory,
                        aotDirectory,
                        StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add(
                        groupOwner + " writes DLLs into the AOT metadata directory.");
                }
                else if (assemblyDirectories.TryGetValue(outputDirectory, out string otherOwner))
                {
                    errors.Add(
                        groupOwner + " shares its DLL output directory with " + otherOwner + ".");
                }
                else
                {
                    assemblyDirectories[outputDirectory] = groupOwner;
                }
            }
        }

        private static void ValidateYooAsset(
            YooAssetBuildConfiguration configuration,
            BuildStepInvocation invocation,
            IDictionary<string, string> packageOwners,
            ICollection<string> errors)
        {
            string invocationOwner =
                $"Asset-content invocation '{invocation.InvocationId}'";
            YooAssetPackageProfile[] packages = configuration.packages;
            if (packages == null)
            {
                return;
            }

            foreach (YooAssetPackageProfile profile in packages)
            {
                if (profile == null || !profile.enabled)
                {
                    continue;
                }

                string packageName = profile.packageName?.Trim();
                string owner = invocationOwner + " package '" +
                    (string.IsNullOrEmpty(packageName) ? "<empty>" : packageName) + "'";
                ValidateGate(profile.capabilityGate, owner, errors);
                if (string.IsNullOrEmpty(packageName))
                {
                    errors.Add(owner + " has no package name.");
                }
                else if (packageOwners.TryGetValue(packageName, out string existingOwner))
                {
                    errors.Add(
                        owner + " reuses package name already declared by " + existingOwner + ".");
                }
                else
                {
                    packageOwners[packageName] = owner;
                }
            }
        }

        private static void ValidateGate(
            BuildCapabilityGate gate,
            string owner,
            ICollection<string> errors)
        {
            if (gate == null)
            {
                return;
            }

            foreach (string error in gate.ValidateConfiguration(owner))
            {
                errors.Add(error);
            }

            if (gate.Mode != BuildCapabilityGateMode.Always
                && !BuildCapabilityIds.IsKnown(gate.CapabilityId))
            {
                errors.Add(
                    owner + " uses capability '" + gate.CapabilityId +
                    "', which no build request can expose. Declared capabilities: " +
                    BuildCapabilityIds.DescribeKnown() + ".");
            }
        }

        private static string DescribeDirectory(
            string path,
            string owner,
            ICollection<string> errors)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                errors.Add(owner + " directory is not set.");
                return null;
            }

            string normalized = path.Replace('\\', '/').TrimEnd('/');
            if (!normalized.StartsWith(AssetsPrefix, StringComparison.Ordinal))
            {
                errors.Add(
                    owner + " directory '" + normalized + "' is outside Assets/.");
                return null;
            }

            return normalized;
        }
    }
}
