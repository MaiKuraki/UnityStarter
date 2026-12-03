using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    // Unmatched environments resolve to Passive. Missing qualification follows
    // the project's batch or interactive enforcement policy.
    public static class IntegrationCompatibilityRegistry
    {
        public const string UnauditedContractId = "unaudited";
        public const string PassiveFallbackRuleId = "fallback-passive";
        public const string BlockedProbeRuleId = "probe-failed";

        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        // One build captures the environment once; global Player
        // callbacks reuse the resolved decisions instead of rescanning packages.
        private static IntegrationCompatibilityDecision[] cachedDecisions;
        private static BuildEnvironmentSnapshot cachedEnvironment;

        static IntegrationCompatibilityRegistry()
        {
            AssemblyReloadEvents.afterAssemblyReload += Invalidate;
        }

        public static void Invalidate()
        {
            cachedDecisions = null;
            cachedEnvironment = null;
            IntegrationQualificationCatalog.Reset();
        }

        public static IReadOnlyList<IntegrationCompatibilityDecision> BeginBuildEnvironment()
        {
            return BeginBuildEnvironment(
                IntegrationQualificationPolicy.RequireQualifiedInBatch);
        }

        public static IReadOnlyList<IntegrationCompatibilityDecision> BeginBuildEnvironment(
            IntegrationQualificationPolicy qualificationPolicy)
        {
            cachedEnvironment = BuildEnvironmentSnapshot.Capture(qualificationPolicy);
            cachedDecisions = EvaluateAll(cachedEnvironment);
            return cachedDecisions;
        }

        public static IReadOnlyList<IntegrationContractProbeRegistrationAttribute> DescribeProbes()
        {
            return TypeCache.GetTypesWithAttribute<IntegrationContractProbeRegistrationAttribute>()
                .Select(type => (IntegrationContractProbeRegistrationAttribute)
                    Attribute.GetCustomAttribute(
                        type,
                        typeof(IntegrationContractProbeRegistrationAttribute),
                        inherit: false))
                .Where(attribute => attribute != null)
                .OrderBy(attribute => attribute.ProbeId, StringComparer.Ordinal)
                .ToArray();
        }

        public static IReadOnlyList<IntegrationCompatibilityDecision> ResolveAll(
            BuildEnvironmentSnapshot environment = null)
        {
            if (environment != null)
            {
                return EvaluateAll(environment);
            }

            if (cachedDecisions != null && cachedEnvironment != null)
            {
                return cachedDecisions;
            }

            cachedEnvironment = BuildEnvironmentSnapshot.Capture();
            cachedDecisions = EvaluateAll(cachedEnvironment);
            return cachedDecisions;
        }

        private static IntegrationCompatibilityDecision[] EvaluateAll(
            BuildEnvironmentSnapshot snapshot)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var decisions = new List<IntegrationCompatibilityDecision>();

            foreach (Type type in
                     TypeCache.GetTypesWithAttribute<IntegrationContractProbeRegistrationAttribute>())
            {
                IntegrationContractProbeRegistrationAttribute registration =
                    (IntegrationContractProbeRegistrationAttribute)Attribute.GetCustomAttribute(
                        type,
                        typeof(IntegrationContractProbeRegistrationAttribute),
                        inherit: false);
                if (registration == null)
                {
                    continue;
                }

                if (!seen.Add(registration.ProbeId))
                {
                    throw new InvalidOperationException(
                        $"Integration compatibility probe id '{registration.ProbeId}' is registered more than once.");
                }

                decisions.Add(ResolveProbe(type, registration, snapshot));
            }

            return decisions
                .OrderBy(decision => decision.ProbeId, StringComparer.Ordinal)
                .ToArray();
        }

        public static IntegrationCompatibilityDecision Resolve(
            string probeId,
            BuildEnvironmentSnapshot environment = null)
        {
            if (string.IsNullOrWhiteSpace(probeId))
            {
                throw new ArgumentException("A probe id is required.", nameof(probeId));
            }

            BuildEnvironmentSnapshot snapshot = environment
                ?? cachedEnvironment
                ?? BuildEnvironmentSnapshot.Capture();
            foreach (Type type in
                     TypeCache.GetTypesWithAttribute<IntegrationContractProbeRegistrationAttribute>())
            {
                IntegrationContractProbeRegistrationAttribute registration =
                    (IntegrationContractProbeRegistrationAttribute)Attribute.GetCustomAttribute(
                        type,
                        typeof(IntegrationContractProbeRegistrationAttribute),
                        inherit: false);
                if (registration == null
                    || !string.Equals(registration.ProbeId, probeId, StringComparison.Ordinal))
                {
                    continue;
                }

                return ResolveProbe(type, registration, snapshot);
            }

            throw new InvalidOperationException(
                $"No integration compatibility probe is registered for '{probeId}'.");
        }

        public static IntegrationCompatibilityDecision Resolve(
            IIntegrationContractProbe probe,
            BuildEnvironmentSnapshot environment)
        {
            if (probe == null)
            {
                throw new ArgumentNullException(nameof(probe));
            }

            if (environment == null)
            {
                throw new ArgumentNullException(nameof(environment));
            }

            return Evaluate(probe, environment);
        }

        public static IntegrationCompatibilityDecision CreateBlockedDecision(
            string probeId,
            string reason)
        {
            BuildEnvironmentSnapshot environment;
            try
            {
                environment = BuildEnvironmentSnapshot.Capture();
            }
            catch (Exception)
            {
                environment = BuildEnvironmentSnapshot.Create(
                    Application.unityVersion ?? "0.0.0", string.Empty);
            }

            return Blocked(probeId, environment, reason);
        }

        private static IntegrationCompatibilityDecision ResolveProbe(
            Type type,
            IntegrationContractProbeRegistrationAttribute registration,
            BuildEnvironmentSnapshot environment)
        {
            if (!typeof(IIntegrationContractProbe).IsAssignableFrom(type))
            {
                return Blocked(registration.ProbeId, environment,
                    $"Probe '{type.FullName}' does not implement IIntegrationContractProbe.");
            }

            IIntegrationContractProbe probe;
            try
            {
                probe = (IIntegrationContractProbe)Activator.CreateInstance(type);
            }
            catch (Exception exception)
            {
                return Blocked(registration.ProbeId, environment,
                    $"Probe '{type.FullName}' could not be created: {exception.Message}");
            }

            if (!string.Equals(probe.ProbeId, registration.ProbeId, StringComparison.Ordinal))
            {
                return Blocked(registration.ProbeId, environment,
                    $"Probe '{type.FullName}' returned id '{probe.ProbeId}' " +
                    $"but is registered as '{registration.ProbeId}'.");
            }

            return Evaluate(probe, environment);
        }

        private static IntegrationCompatibilityDecision Evaluate(
            IIntegrationContractProbe probe,
            BuildEnvironmentSnapshot environment)
        {
            IntegrationCapabilityEvidence evidence;
            try
            {
                evidence = probe.Probe(environment);
            }
            catch (Exception exception)
            {
                return Blocked(probe.ProbeId, environment,
                    $"Probe '{probe.ProbeId}' failed: {exception.Message}");
            }

            if (evidence == null)
            {
                return Blocked(probe.ProbeId, environment,
                    $"Probe '{probe.ProbeId}' returned no evidence.");
            }

            evidence.ProbeId = probe.ProbeId;
            evidence.BatchMode = environment.BatchMode;
            evidence.QualificationPolicy = environment.QualificationPolicy;
            IReadOnlyList<IntegrationCompatibilityRule> rules = probe.Rules;
            for (int index = 0; index < (rules?.Count ?? 0); index++)
            {
                IntegrationCompatibilityRule rule = rules[index];
                if (rule == null || !rule.Matches(evidence))
                {
                    continue;
                }

                IntegrationCompatibilityPolicy policy = rule.Policy;
                IntegrationQualificationStatus qualification = rule.Qualification;
                string reason = rule.Reason;

                // Active requires agent-owned qualification evidence.
                if (policy == IntegrationCompatibilityPolicy.Active
                    && (qualification != IntegrationQualificationStatus.Qualified
                        || !IntegrationQualificationCatalog.IsQualified(
                            rule.ContractId,
                            evidence.UnityStream,
                            evidence.PackageVersion)))
                {
                    policy = RequiresQualifiedIntegration(evidence)
                        ? IntegrationCompatibilityPolicy.Blocked
                        : IntegrationCompatibilityPolicy.Passive;
                    qualification = IntegrationQualificationStatus.Unqualified;
                    reason = $"Rule '{rule.RuleId}' has no qualification evidence for Unity " +
                             $"{evidence.UnityStream} with package {evidence.PackageVersion}. " +
                             (policy == IntegrationCompatibilityPolicy.Blocked
                                 ? "The integration is known to mutate project state. Configure " +
                                   $"{IntegrationQualificationCatalog.AgentPathEnvironmentVariable} " +
                                   "on the build agent or change the integration qualification policy."
                                 : evidence.BatchMode
                                     ? "The build profile allows Passive batch builds without a qualification catalog. " +
                                       "The integration guard remains disabled for this build."
                                     : "Interactive Editor builds use Passive without a qualification catalog. " +
                                       "The integration guard remains disabled for this local build.");
                }

                return Create(
                    probe.ProbeId,
                    rule.ContractId,
                    rule.RuleId,
                    policy,
                    qualification,
                    reason,
                    evidence);
            }

            return Create(
                probe.ProbeId,
                UnauditedContractId,
                PassiveFallbackRuleId,
                IntegrationCompatibilityPolicy.Passive,
                IntegrationQualificationStatus.Unqualified,
                $"No qualification rule matches Unity {evidence.UnityStream} with " +
                $"{evidence.PackageName} {evidence.PackageVersion} ({evidence.PackageSource}). " +
                "The guard is disabled for this build; add and qualify a rule before enabling it.",
                evidence);
        }

        private static IntegrationCompatibilityDecision Blocked(
            string probeId,
            BuildEnvironmentSnapshot environment,
            string reason)
        {
            var evidence = new IntegrationCapabilityEvidence
            {
                ProbeId = probeId,
                UnityVersion = environment.UnityVersion,
                UnityStream = environment.UnityStream,
                ActiveBuildTarget = environment.ActiveBuildTarget
            };

            return Create(
                probeId,
                UnauditedContractId,
                BlockedProbeRuleId,
                IntegrationCompatibilityPolicy.Blocked,
                IntegrationQualificationStatus.Unqualified,
                reason,
                evidence);
        }

        private static IntegrationCompatibilityDecision Create(
            string probeId,
            string contractId,
            string ruleId,
            IntegrationCompatibilityPolicy policy,
            IntegrationQualificationStatus qualification,
            string reason,
            IntegrationCapabilityEvidence evidence)
        {
            string fingerprint = ComputeFingerprint(
                probeId,
                contractId,
                ruleId,
                policy,
                qualification,
                evidence);

            return new IntegrationCompatibilityDecision(
                probeId,
                contractId,
                ruleId,
                policy,
                qualification,
                reason,
                evidence,
                fingerprint);
        }

        public static string ComputeFingerprint(
            string probeId,
            string contractId,
            string ruleId,
            IntegrationCompatibilityPolicy policy,
            IntegrationQualificationStatus qualification,
            IntegrationCapabilityEvidence evidence)
        {
            string[] capabilities = evidence.Capabilities ?? Array.Empty<string>();
            string canonical = string.Join("\n", new[]
            {
                probeId ?? string.Empty,
                contractId ?? string.Empty,
                ruleId ?? string.Empty,
                policy.ToString(),
                qualification.ToString(),
                evidence.UnityVersion ?? string.Empty,
                evidence.UnityStream ?? string.Empty,
                evidence.ActiveBuildTarget ?? string.Empty,
                evidence.BatchMode ? "batch" : "interactive",
                evidence.QualificationPolicy.ToString(),
                evidence.PackageName ?? string.Empty,
                evidence.PackageVersion ?? string.Empty,
                evidence.PackageSource ?? string.Empty,
                evidence.PackageRegistered ? "registered" : "absent",
                evidence.VendorEditorApiPresent ? "api-present" : "api-absent",
                string.Join(",", capabilities)
            });

            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(StrictUtf8.GetBytes(canonical));
                var builder = new StringBuilder(hash.Length * 2);
                for (int index = 0; index < hash.Length; index++)
                {
                    builder.Append(hash[index].ToString("x2", CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }

        private static bool RequiresQualifiedIntegration(
            IntegrationCapabilityEvidence evidence)
        {
            if (evidence == null)
            {
                return true;
            }

            switch (evidence.QualificationPolicy)
            {
                case IntegrationQualificationPolicy.AllowPassive:
                    return false;
                case IntegrationQualificationPolicy.RequireQualifiedAlways:
                    return true;
                case IntegrationQualificationPolicy.RequireQualifiedInBatch:
                    return evidence.BatchMode;
                default:
                    return true;
            }
        }
    }
}
