using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using PackageManagerInfo = UnityEditor.PackageManager.PackageInfo;

namespace Build.Pipeline.Editor
{
    public enum IntegrationCompatibilityPolicy
    {
        Active,

        Inert,

        Passive,

        Blocked
    }

    public enum IntegrationQualificationStatus
    {
        Qualified,
        Unqualified
    }

    public sealed class InstalledPackageSnapshot
    {
        public InstalledPackageSnapshot(string name, string version, string source)
        {
            Name = name ?? string.Empty;
            Version = version ?? string.Empty;
            Source = source ?? string.Empty;
        }

        public string Name { get; }
        public string Version { get; }
        public string Source { get; }
    }

    public sealed class BuildEnvironmentSnapshot
    {
        private readonly Dictionary<string, InstalledPackageSnapshot> packages;

        private BuildEnvironmentSnapshot(
            string unityVersion,
            string unityStream,
            string activeBuildTarget,
            bool batchMode,
            IntegrationQualificationPolicy qualificationPolicy,
            Dictionary<string, InstalledPackageSnapshot> packages)
        {
            UnityVersion = unityVersion;
            UnityStream = unityStream;
            ActiveBuildTarget = activeBuildTarget;
            BatchMode = batchMode;
            QualificationPolicy = qualificationPolicy;
            this.packages = packages;
        }

        public string UnityVersion { get; }
        public string UnityStream { get; }
        public string ActiveBuildTarget { get; }
        public bool BatchMode { get; }
        public IntegrationQualificationPolicy QualificationPolicy { get; }

        public static BuildEnvironmentSnapshot Capture()
        {
            return Capture(IntegrationQualificationPolicy.RequireQualifiedInBatch);
        }

        public static BuildEnvironmentSnapshot Capture(
            IntegrationQualificationPolicy qualificationPolicy)
        {
            string unityVersion = Application.unityVersion ?? string.Empty;
            var registered = new Dictionary<string, InstalledPackageSnapshot>(
                StringComparer.Ordinal);
            PackageManagerInfo[] all = PackageManagerInfo.GetAllRegisteredPackages();
            if (all != null)
            {
                for (int index = 0; index < all.Length; index++)
                {
                    PackageManagerInfo package = all[index];
                    if (package == null || string.IsNullOrWhiteSpace(package.name))
                    {
                        continue;
                    }

                    registered[package.name] = new InstalledPackageSnapshot(
                        package.name,
                        package.version ?? string.Empty,
                        package.source.ToString());
                }
            }

            return new BuildEnvironmentSnapshot(
                unityVersion,
                IntegrationCompatibilityRange.ParseUnityStream(unityVersion),
                EditorUserBuildSettings.activeBuildTarget.ToString(),
                Application.isBatchMode,
                qualificationPolicy,
                registered);
        }

        internal static BuildEnvironmentSnapshot Create(
            string unityVersion,
            string activeBuildTarget,
            params InstalledPackageSnapshot[] installedPackages)
        {
            return Create(
                unityVersion,
                activeBuildTarget,
                batchMode: true,
                qualificationPolicy: IntegrationQualificationPolicy.RequireQualifiedInBatch,
                installedPackages: installedPackages);
        }

        internal static BuildEnvironmentSnapshot Create(
            string unityVersion,
            string activeBuildTarget,
            bool batchMode,
            params InstalledPackageSnapshot[] installedPackages)
        {
            return Create(
                unityVersion,
                activeBuildTarget,
                batchMode,
                IntegrationQualificationPolicy.RequireQualifiedInBatch,
                installedPackages);
        }

        internal static BuildEnvironmentSnapshot Create(
            string unityVersion,
            string activeBuildTarget,
            bool batchMode,
            IntegrationQualificationPolicy qualificationPolicy,
            params InstalledPackageSnapshot[] installedPackages)
        {
            if (string.IsNullOrWhiteSpace(unityVersion))
            {
                throw new ArgumentException("A Unity version is required.", nameof(unityVersion));
            }

            if (qualificationPolicy != IntegrationQualificationPolicy.RequireQualifiedInBatch
                && qualificationPolicy != IntegrationQualificationPolicy.AllowPassive
                && qualificationPolicy != IntegrationQualificationPolicy.RequireQualifiedAlways)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(qualificationPolicy),
                    qualificationPolicy,
                    "Unsupported integration qualification policy.");
            }

            var registered = new Dictionary<string, InstalledPackageSnapshot>(
                StringComparer.Ordinal);
            if (installedPackages != null)
            {
                for (int index = 0; index < installedPackages.Length; index++)
                {
                    InstalledPackageSnapshot package = installedPackages[index];
                    if (package == null || string.IsNullOrWhiteSpace(package.Name))
                    {
                        continue;
                    }

                    registered[package.Name] = package;
                }
            }

            return new BuildEnvironmentSnapshot(
                unityVersion,
                IntegrationCompatibilityRange.ParseUnityStream(unityVersion),
                activeBuildTarget ?? string.Empty,
                batchMode,
                qualificationPolicy,
                registered);
        }

        public bool TryGetPackage(string packageName, out InstalledPackageSnapshot package)
        {
            return packages.TryGetValue(packageName ?? string.Empty, out package);
        }

        // Resolves by name across loaded assemblies; no vendor type is instantiated.
        public bool HasEditorType(string typeName)
        {
            return ReflectionCache.GetType(typeName) != null;
        }
    }

    public sealed class IntegrationCapabilityEvidence
    {
        public string ProbeId { get; internal set; } = string.Empty;
        public string PackageName { get; internal set; } = string.Empty;
        public bool PackageRegistered { get; internal set; }
        public string PackageVersion { get; internal set; } = string.Empty;
        public string PackageSource { get; internal set; } = string.Empty;
        public string UnityVersion { get; internal set; } = string.Empty;
        public string UnityStream { get; internal set; } = string.Empty;
        public string ActiveBuildTarget { get; internal set; } = string.Empty;
        public bool BatchMode { get; internal set; }
        public IntegrationQualificationPolicy QualificationPolicy { get; internal set; }
        public bool VendorEditorApiPresent { get; internal set; }
        public string[] Capabilities { get; internal set; } = Array.Empty<string>();
    }

    public sealed class IntegrationCompatibilityRule
    {
        public IntegrationCompatibilityRule(
            string ruleId,
            string contractId,
            IntegrationCompatibilityPolicy policy,
            IntegrationQualificationStatus qualification,
            string reason)
        {
            if (string.IsNullOrWhiteSpace(ruleId))
            {
                throw new ArgumentException("A rule id is required.", nameof(ruleId));
            }

            if (string.IsNullOrWhiteSpace(contractId))
            {
                throw new ArgumentException("A contract id is required.", nameof(contractId));
            }

            RuleId = ruleId;
            ContractId = contractId;
            Policy = policy;
            Qualification = qualification;
            Reason = reason ?? string.Empty;
        }

        public string RuleId { get; }
        public string ContractId { get; }
        public IntegrationCompatibilityPolicy Policy { get; }
        public IntegrationQualificationStatus Qualification { get; }
        public string Reason { get; }

        public string PackageVersionFrom { get; internal set; }

        public string PackageVersionBefore { get; internal set; }

        public string UnityStreamFrom { get; internal set; }

        public string UnityStreamBefore { get; internal set; }

        // Matches only when the package is absent; range checks do not apply.
        public bool AppliesWhenPackageMissing { get; internal set; }

        public bool Matches(IntegrationCapabilityEvidence evidence)
        {
            if (evidence == null)
            {
                return false;
            }

            if (AppliesWhenPackageMissing)
            {
                return !evidence.PackageRegistered;
            }

            if (!evidence.PackageRegistered)
            {
                return false;
            }

            return IntegrationCompatibilityRange.IsInRange(
                       evidence.PackageVersion,
                       PackageVersionFrom,
                       PackageVersionBefore)
                   && IntegrationCompatibilityRange.IsInRange(
                       evidence.UnityStream,
                       UnityStreamFrom,
                       UnityStreamBefore);
        }
    }

    public sealed class IntegrationCompatibilityDecision
    {
        internal IntegrationCompatibilityDecision(
            string probeId,
            string contractId,
            string ruleId,
            IntegrationCompatibilityPolicy policy,
            IntegrationQualificationStatus qualification,
            string reason,
            IntegrationCapabilityEvidence evidence,
            string fingerprint)
        {
            ProbeId = probeId ?? string.Empty;
            ContractId = contractId ?? string.Empty;
            RuleId = ruleId ?? string.Empty;
            Policy = policy;
            Qualification = qualification;
            Reason = reason ?? string.Empty;
            Evidence = evidence;
            Fingerprint = fingerprint ?? string.Empty;
        }

        public string ProbeId { get; }
        public string ContractId { get; }
        public string RuleId { get; }
        public IntegrationCompatibilityPolicy Policy { get; }
        public IntegrationQualificationStatus Qualification { get; }
        public string Reason { get; }
        public IntegrationCapabilityEvidence Evidence { get; }
        public string Fingerprint { get; }

        public bool AllowsStateMutation =>
            Policy == IntegrationCompatibilityPolicy.Active;

        public bool BlocksBuild =>
            Policy == IntegrationCompatibilityPolicy.Blocked;
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class IntegrationContractProbeRegistrationAttribute : Attribute
    {
        public IntegrationContractProbeRegistrationAttribute(
            string probeId,
            string packageName)
        {
            if (string.IsNullOrWhiteSpace(probeId))
            {
                throw new ArgumentException("A probe id is required.", nameof(probeId));
            }

            if (string.IsNullOrWhiteSpace(packageName))
            {
                throw new ArgumentException("A package name is required.", nameof(packageName));
            }

            BuildIdentityPolicy.ValidateBuildIdentifier(probeId, "Integration probe id");
            ProbeId = probeId;
            PackageName = packageName;
        }

        public string ProbeId { get; }
        public string PackageName { get; }
        public string Description { get; set; }
    }

    public interface IIntegrationContractProbe
    {
        string ProbeId { get; }
        string PackageName { get; }
        IReadOnlyList<IntegrationCompatibilityRule> Rules { get; }
        IntegrationCapabilityEvidence Probe(BuildEnvironmentSnapshot environment);
    }
}
