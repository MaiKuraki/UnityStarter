using System;
using System.Collections.Generic;

namespace Build.Pipeline.Editor
{
    [IntegrationContractProbeRegistration(
        PerformanceTestingCompatibility.ProbeId,
        PerformanceTestingCompatibility.PackageName,
        Description = "Guards temporary Resources assets written around Player builds.")]
    public sealed class PerformanceTestingIntegrationContract : IIntegrationContractProbe
    {
        private static readonly IntegrationCompatibilityRule[] QualificationRules =
        {
            new IntegrationCompatibilityRule(
                "package-absent",
                "pt-absent",
                IntegrationCompatibilityPolicy.Inert,
                IntegrationQualificationStatus.Qualified,
                "Performance Testing is not registered; no guard is mounted.")
            {
                AppliesWhenPackageMissing = true
            },

            new IntegrationCompatibilityRule(
                "editorprefs-resources",
                "pt-editorprefs-resources",
                IntegrationCompatibilityPolicy.Active,
                IntegrationQualificationStatus.Qualified,
                "The package writes Resources assets and reads its cleanup flag " +
                "from EditorPrefs; the transaction owns and restores that state.")
            {
                PackageVersionFrom = "3.5.0",
                PackageVersionBefore = "3.6.0"
            },

            new IntegrationCompatibilityRule(
                "sessionstate-cleanup",
                "pt-sessionstate-cleanup",
                IntegrationCompatibilityPolicy.Inert,
                IntegrationQualificationStatus.Qualified,
                "The package owns cleanup state and generated assets; no guard is mounted.")
            {
                PackageVersionFrom = "3.6.0",
                PackageVersionBefore = "4.0.0"
            },

            new IntegrationCompatibilityRule(
                "core-package",
                "pt-core-package",
                IntegrationCompatibilityPolicy.Inert,
                IntegrationQualificationStatus.Qualified,
                "The Editor ships the package with its own cleanup behaviour; " +
                "no guard is mounted.")
            {
                PackageVersionFrom = "6.0.0",
                PackageVersionBefore = "7.0.0"
            },

            new IntegrationCompatibilityRule(
                "unaudited-early",
                "pt-unaudited",
                IntegrationCompatibilityPolicy.Passive,
                IntegrationQualificationStatus.Unqualified,
                "No qualification evidence exists for this package release; " +
                "the guard stays zero-write.")
            {
                PackageVersionFrom = "0.0.0",
                PackageVersionBefore = "3.5.0"
            }
        };

        public string ProbeId => PerformanceTestingCompatibility.ProbeId;
        public string PackageName => PerformanceTestingCompatibility.PackageName;

        public IReadOnlyList<IntegrationCompatibilityRule> Rules => QualificationRules;

        public IntegrationCapabilityEvidence Probe(BuildEnvironmentSnapshot environment)
        {
            if (environment == null)
            {
                throw new ArgumentNullException(nameof(environment));
            }

            bool registered = environment.TryGetPackage(
                PerformanceTestingCompatibility.PackageName,
                out InstalledPackageSnapshot package);
            bool vendorApiPresent = environment.HasEditorType(
                "Unity.PerformanceTesting.Measure");
            var capabilities = new List<string>();
            if (vendorApiPresent)
            {
                capabilities.Add("editor.api.present");
            }

            if (!registered && vendorApiPresent)
            {
                capabilities.Add("core.package.inferred");
            }

            if (registered && string.Equals(
                    package.Source,
                    "BuiltIn",
                    StringComparison.OrdinalIgnoreCase))
            {
                capabilities.Add("package.source.builtin");
            }

            capabilities.Sort(StringComparer.Ordinal);
            return new IntegrationCapabilityEvidence
            {
                PackageName = PerformanceTestingCompatibility.PackageName,
                PackageRegistered = registered,
                PackageVersion = registered ? package.Version : string.Empty,
                PackageSource = registered ? package.Source : string.Empty,
                UnityVersion = environment.UnityVersion,
                UnityStream = environment.UnityStream,
                ActiveBuildTarget = environment.ActiveBuildTarget,
                VendorEditorApiPresent = vendorApiPresent,
                Capabilities = capabilities.ToArray()
            };
        }
    }

    public static class PerformanceTestingCompatibility
    {
        public const string ProbeId = "pt-build-assets";
        public const string PackageName = "com.unity.test-framework.performance";
        public const string GuardedContractId = "pt-editorprefs-resources";

        public static IntegrationCompatibilityDecision ResolveAndRecord(string projectRoot)
        {
            IReadOnlyList<IntegrationCompatibilityDecision> decisions;
            try
            {
                decisions = IntegrationCompatibilityRegistry.ResolveAll();
            }
            catch (Exception exception)
            {
                return IntegrationCompatibilityRegistry.CreateBlockedDecision(
                    ProbeId,
                    "Integration compatibility probes could not be resolved: "
                    + exception.Message);
            }

            try
            {
                IntegrationCompatibilityEvidenceStore.Write(projectRoot, decisions);
            }
            catch (Exception)
            {
                // Diagnostics must not fail a Player build. The resolved decision
                // still controls whether the guarded transaction is allowed to run.
            }

            for (int index = 0; index < decisions.Count; index++)
            {
                if (string.Equals(
                        decisions[index].ProbeId,
                        ProbeId,
                        StringComparison.Ordinal))
                {
                    return decisions[index];
                }
            }

            return IntegrationCompatibilityRegistry.CreateBlockedDecision(
                ProbeId,
                "The Performance Testing compatibility probe is not registered.");
        }
    }
}
