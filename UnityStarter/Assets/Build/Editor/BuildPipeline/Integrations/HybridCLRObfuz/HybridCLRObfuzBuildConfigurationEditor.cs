using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    public sealed partial class HybridCLRBuildConfigurationEditor
    {
        private SerializedProperty obfuzBuildPolicy;
        private bool showObfuzPolicy = true;

        partial void InitializeProviderEditor()
        {
            if (!(target is HybridCLRObfuzBuildConfiguration))
            {
                return;
            }

            ExplicitlyDrawnProperties.Add(
                HybridCLRObfuzBuildConfiguration
                    .ObfuzBuildPolicyPropertyName);
            obfuzBuildPolicy = Find(
                HybridCLRObfuzBuildConfiguration
                    .ObfuzBuildPolicyPropertyName);
            providerDisplayName = "HybridCLR + Obfuz";
            providerMode = "HybridCLR + Obfuz";
            providerDetailsStatus = "OBFUZ";
            providerDescription =
                "Runs HybridCLR compilation with Obfuz4HybridCLR " +
                "hot-update processing and baseline validation.";
        }

        partial void DrawProviderConfiguration()
        {
            if (obfuzBuildPolicy == null)
            {
                return;
            }

            bool assigned =
                obfuzBuildPolicy.objectReferenceValue != null;
            showObfuzPolicy = BuildInspectorUi.DrawFoldoutHeader(
                "Obfuz Build Policy",
                showObfuzPolicy,
                BuildInspectorUi.SafetyColor,
                new BuildInspectorStatus(
                    assigned
                        ? BuildInspectorTone.Ready
                        : BuildInspectorTone.Warning,
                    assigned ? "ASSIGNED" : "REQUIRED"),
                "Policy source for HybridCLR + Obfuz.");
            if (!showObfuzPolicy)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            using (BuildInspectorUi.BeginResponsiveLabelWidth())
            {
                EditorGUILayout.PropertyField(
                    obfuzBuildPolicy,
                    new GUIContent("Obfuz Build Policy"));
            }

            BuildInspectorUi.DrawMutedText(
                "A selected Obfuz Player extension must use the same " +
                "policy asset.");
            BuildInspectorUi.EndPanel();
        }

        partial void AppendProviderValidationIssues(
            HybridCLRBuildConfiguration configuration,
            ICollection<string> issues)
        {
            HybridCLRObfuzBuildConfiguration obfuz =
                configuration as HybridCLRObfuzBuildConfiguration;
            if (obfuz == null)
            {
                return;
            }

            ObfuzBuildPolicy policy = obfuz.ObfuzPolicy;
            if (policy == null)
            {
                issues.Add(
                    "HybridCLR + Obfuz requires an ObfuzBuildPolicy.");
            }
            else
            {
                IReadOnlyList<string> policyIssues =
                    policy.ValidateConfiguration();
                for (int index = 0;
                     index < policyIssues.Count;
                     index++)
                {
                    issues.Add(policyIssues[index]);
                }
            }

            if (!ObfuzIntegrator.IsBaseObfuzAvailable()
                || !ObfuzIntegrator.IsHybridCLRObfuzAvailable())
            {
                issues.Add(
                    "HybridCLR + Obfuz requires compatible HybridCLR, " +
                    "Obfuz, and Obfuz4HybridCLR packages.");
            }
            else if (!ObfuzIntegrator.VerifyEncryptionVMCompiled())
            {
                issues.Add("Obfuz Encryption VM is not compiled.");
            }
        }
    }
}
