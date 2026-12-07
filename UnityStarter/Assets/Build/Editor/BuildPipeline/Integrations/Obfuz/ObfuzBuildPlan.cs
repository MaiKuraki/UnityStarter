using System;
using System.Collections.Generic;

namespace Build.Pipeline.Editor
{
    internal sealed class ObfuzBuildPlan
    {
        private readonly ObfuzBuildPolicy policy;

        internal ObfuzBuildPlan(
            ObfuzBuildPolicy policy,
            bool hotUpdateObfuscationEnabled)
        {
            this.policy = policy
                ?? throw new ArgumentNullException(nameof(policy));
            HotUpdateObfuscationEnabled = hotUpdateObfuscationEnabled;
        }

        internal ObfuzBuildPolicy Policy => policy;
        internal string PolicyId => policy.PolicyId;
        internal ObfuzProvisioningProfile ProvisioningProfile =>
            policy.ProvisioningProfile;
        internal bool PlayerObfuscationEnabled =>
            policy.EnablePlayerObfuscation;
        internal bool HotUpdateObfuscationEnabled { get; }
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
