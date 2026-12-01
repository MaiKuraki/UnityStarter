using System;
using System.Collections.Generic;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Headless provisioning entry point for CI:
    /// <code>
    /// Unity.exe -batchmode -projectPath NEGame
    ///   -executeMethod Build.Pipeline.Editor.HybridCLRProvisioningCli.EnsureInstalled
    ///   -quit -logFile -
    /// </code>
    /// Idempotent. Repositories are cloned from the URLs in
    /// ProjectSettings/HybridCLRSettings.asset. Alternatively set
    /// <c>autoProvisionToolchain</c> on a HybridCLR hot-update configuration and
    /// the pipeline provisions during preflight.
    /// </summary>
    public static class HybridCLRProvisioningCli
    {
        public static void EnsureInstalled()
        {
            var errors = new List<string>();
            HybridCLRFeatureGate.EnsureToolchainProvisioned(
                autoProvisionToolchain: true,
                errors);
            if (errors.Count > 0)
            {
                throw new InvalidOperationException(
                    string.Join(Environment.NewLine, errors));
            }

            Debug.Log("<color=cyan>[HybridCLR]</color> Provisioning CLI completed.");
        }
    }
}
