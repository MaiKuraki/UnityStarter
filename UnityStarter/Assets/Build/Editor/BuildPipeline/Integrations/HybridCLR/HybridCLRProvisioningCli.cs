using System;
using System.Collections.Generic;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    // Batch entry: Unity.exe -batchmode -projectPath <UnityProject>
    //   -executeMethod Build.Pipeline.Editor.HybridCLRProvisioningCli.EnsureInstalled
    // Idempotent; repository URLs come from ProjectSettings/HybridCLRSettings.asset.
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
