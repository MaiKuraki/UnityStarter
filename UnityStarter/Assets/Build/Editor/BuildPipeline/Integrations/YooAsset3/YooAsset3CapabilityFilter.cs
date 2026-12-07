using System;
using System.Collections.Generic;
using System.Threading;
using Build.Pipeline.Editor;
using UnityEditor;
using UnityEngine;
using YooAsset.Editor;

namespace Build.Pipeline.Integrations.YooAsset3
{
    /// <summary>
    /// Collector filter that excludes assets when their capability expression
    /// is not satisfied by the active BuildRequest.
    /// </summary>
    [DisplayName("Build Capability Gate")]
    public sealed class BuildCapabilityGateCollector : IAssetFilterRule
    {
        private static readonly HashSet<string> ReportedInvalidExpressions =
            new HashSet<string>(StringComparer.Ordinal);

        public string FindAssetType => EAssetFilterType.All.ToString();

        public bool IsCollectAsset(AssetFilterRuleData data)
        {
            if (!BuildCapabilityGateExpression.TryParse(
                    data.UserData,
                    out BuildCapabilityGate gate,
                    out string error))
            {
                if (ReportedInvalidExpressions.Add(data.UserData ?? string.Empty))
                {
                    Debug.LogError(
                        $"[YooAsset] Capability collector '{data.GroupName}' has invalid UserData: {error}");
                }

                return false;
            }

            if (gate.Mode == BuildCapabilityGateMode.Always)
            {
                return true;
            }

            BuildRequest request = YooAssetBuildCapabilityScope.Current;
            return request != null && gate.IsSatisfied(request);
        }
    }

    internal static class YooAssetBuildCapabilityScope
    {
        private static readonly AsyncLocal<BuildRequest> CurrentRequest =
            new AsyncLocal<BuildRequest>();

        internal static BuildRequest Current => CurrentRequest.Value;

        internal static IDisposable Begin(BuildRequest request)
        {
            BuildRequest previous = CurrentRequest.Value;
            CurrentRequest.Value = request;
            return new Scope(previous);
        }

        private sealed class Scope : IDisposable
        {
            private readonly BuildRequest previous;
            private bool disposed;

            internal Scope(BuildRequest previous)
            {
                this.previous = previous;
            }

            public void Dispose()
            {
                if (disposed)
                {
                    return;
                }

                disposed = true;
                CurrentRequest.Value = previous;
            }
        }
    }

    internal static class YooAsset3CapabilityPolicy
    {
        internal static bool ShouldIncludePackage(
            AssetContentBuildRequest request,
            YooAssetPackageProfile profile,
            ICollection<string> warnings,
            out string error)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            error = string.Empty;
            BuildCapabilityGate gate = profile.capabilityGate;
            if (gate == null || gate.Mode == BuildCapabilityGateMode.Always)
            {
                return true;
            }

            IReadOnlyList<string> gateErrors = gate.ValidateConfiguration(
                $"YooAsset package '{profile.packageName}'");
            if (gateErrors.Count > 0)
            {
                error = gateErrors[0];
                return false;
            }

            if (request.BuildRequest == null)
            {
                error =
                    "A capability-gated YooAsset package requires the active BuildRequest.";
                return false;
            }

            if (gate.IsSatisfied(request.BuildRequest))
            {
                return true;
            }

            warnings?.Add(
                $"Package '{profile.packageName}' was skipped by capability gate: {gate.Describe()}.");
            return false;
        }

        internal static bool ValidateCollectorSettings(
            BundleCollectorSetting setting)
        {
            if (setting == null)
            {
                throw new ArgumentNullException(nameof(setting));
            }

            bool requiresBuildRequest = false;
            if (setting.Packages == null)
            {
                return requiresBuildRequest;
            }

            foreach (BundleCollectorPackage package in setting.Packages)
            {
                if (package?.Groups == null)
                {
                    continue;
                }

                foreach (BundleCollectorGroup group in package.Groups)
                {
                    if (group?.Collectors == null)
                    {
                        continue;
                    }

                    foreach (BundleCollector collector in group.Collectors)
                    {
                        if (collector == null
                            || !string.Equals(
                                collector.FilterRuleName,
                                nameof(BuildCapabilityGateCollector),
                                StringComparison.Ordinal))
                        {
                            continue;
                        }

                        if (!BuildCapabilityGateExpression.TryParse(
                                collector.UserData,
                                out BuildCapabilityGate gate,
                                out string gateError))
                        {
                            throw new InvalidOperationException(
                                $"YooAsset capability collector '{collector.CollectPath}' has invalid UserData: {gateError}");
                        }

                        requiresBuildRequest |=
                            gate.Mode != BuildCapabilityGateMode.Always;
                    }
                }
            }

            return requiresBuildRequest;
        }
    }
}
