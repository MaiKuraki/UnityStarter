using System;
using System.Collections.Generic;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Keeps installed HybridCLR package callbacks quiet when a Player recipe
    /// does not select a hot-update invocation.
    /// </summary>
    [PlayerBuildEnvironmentGuardRegistration(GuardIdentifier)]
    public sealed class HybridCLRPlayerBuildEnvironmentGuard :
        IPlayerBuildEnvironmentGuard
    {
        internal const string GuardIdentifier = "hybridclr-player-hook";

        private readonly Action<ICollection<string>> silencePackageCallbacks;

        public HybridCLRPlayerBuildEnvironmentGuard()
            : this(SilencePackageCallbacks)
        {
        }

        internal HybridCLRPlayerBuildEnvironmentGuard(
            Action<ICollection<string>> silencePackageCallbacks)
        {
            this.silencePackageCallbacks = silencePackageCallbacks
                ?? throw new ArgumentNullException(nameof(silencePackageCallbacks));
        }

        public string GuardId => GuardIdentifier;

        public IReadOnlyList<string> ValidateEnvironment(
            PlayerBuildEnvironmentRequest request)
        {
            if (request == null)
            {
                return new[] { "HybridCLR Player environment request is required." };
            }

            if (request.BuildRequest.HasStepType(BuildStepTypeIds.HotUpdate))
            {
                return Array.Empty<string>();
            }

            var errors = new List<string>();
            silencePackageCallbacks(errors);
            return errors;
        }

        public IDisposable BeginEnvironment(
            PlayerBuildEnvironmentRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            return null;
        }

        private static void SilencePackageCallbacks(
            ICollection<string> errors)
        {
            HybridCLRFeatureGate.ApplyState(false, false, errors);
        }
    }
}
