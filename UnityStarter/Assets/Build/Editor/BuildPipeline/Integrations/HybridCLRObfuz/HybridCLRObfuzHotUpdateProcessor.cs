using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    internal sealed class HybridCLRObfuzHotUpdateProcessor :
        IHybridCLRHotUpdateProcessor
    {
        private const string DebugFlag = "<color=cyan>[Obfuz]</color>";

        private readonly ObfuzPassPreset passPreset;
        private readonly ObfuzHotUpdateAssemblyScope hotUpdateScope;

        internal HybridCLRObfuzHotUpdateProcessor(
            ObfuzPassPreset passPreset,
            ObfuzHotUpdateAssemblyScope hotUpdateScope)
        {
            this.passPreset = passPreset;
            this.hotUpdateScope = hotUpdateScope
                ?? throw new ArgumentNullException(nameof(hotUpdateScope));
        }

        internal ObfuzPassPreset PassPreset => passPreset;
        internal ObfuzHotUpdateAssemblyScope HotUpdateScope =>
            hotUpdateScope;

        public void ConfigureGenerationPlan(
            HybridCLRGenerationPlan plan,
            string projectRoot,
            BuildTarget target,
            bool fullGeneration)
        {
            plan.AddReplaceDirectory(
                HybridCLRGenerationPlanFactory.ResolveProjectPath(
                    projectRoot,
                    ObfuzIntegrator
                        .GetObfuscatedHotUpdateAssemblyOutputPath(target)));

            Type settingsType =
                HybridCLRGenerationPlanFactory.RequireType(
                    "Obfuz.Settings.ObfuzSettings");
            PropertyInfo instanceProperty =
                HybridCLRGenerationPlanFactory.RequireProperty(
                    settingsType,
                    "Instance",
                    HybridCLRGenerationPlanFactory.PublicStatic);
            object settings = instanceProperty.GetValue(null)
                ?? throw new InvalidOperationException(
                    "ObfuzSettings.Instance returned null.");
            AddSymbolMappingFiles(
                plan,
                projectRoot,
                settingsType,
                settings);
            MethodInfo getTempOutput = ReflectionCache.GetMethod(
                settingsType,
                "GetObfuscatedAssemblyTempOutputPath",
                HybridCLRGenerationPlanFactory.PublicInstance,
                new[] { typeof(BuildTarget) });
            if (getTempOutput == null
                || getTempOutput.ReturnType != typeof(string))
            {
                throw new MissingMethodException(
                    settingsType.FullName,
                    "GetObfuscatedAssemblyTempOutputPath(BuildTarget)");
            }

            string tempOutput =
                HybridCLRGenerationPlanFactory.InvokeString(
                    getTempOutput,
                    settings,
                    new object[] { target },
                    "Obfuz temporary output path");
            plan.AddReplaceDirectory(
                HybridCLRGenerationPlanFactory.ResolveProjectPath(
                    projectRoot,
                    tempOutput));

            if (!fullGeneration)
            {
                string generatedCppDirectory =
                    HybridCLRGenerationPlanFactory.ResolveProjectPath(
                        projectRoot,
                        HybridCLRGenerationPlanFactory
                            .GetSettingsUtilStringProperty(
                                "GeneratedCppDir"));
                plan.AddGeneratedAssetFile(
                    HybridCLRGenerationPlanFactory
                        .GetConfiguredGeneratedAssetFile(
                            projectRoot,
                            "outputAOTGenericReferenceFile"));
                plan.AddSnapshotFile(Path.Combine(
                    generatedCppDirectory,
                    "MethodBridge.cpp"));
                string strippedAotDirectory =
                    HybridCLRGenerationPlanFactory
                        .GetHybridCLRTargetDirectory(
                            target,
                            "GetAssembliesPostIl2CppStripDir");
                plan.AddMirrorDirectory(
                    HybridCLRGenerationPlanFactory
                        .ResolveProjectPath(
                            projectRoot,
                            strippedAotDirectory));
                plan.AddSnapshotFile(Path.Combine(
                    generatedCppDirectory,
                    "MethodBridge.inc"));
                return;
            }

            string localIl2CppDirectory =
                HybridCLRGenerationPlanFactory
                    .ResolveProjectPath(
                        projectRoot,
                        HybridCLRGenerationPlanFactory
                            .GetSettingsUtilStringProperty(
                                "LocalIl2CppDir"));
            string metadataDirectory = Path.Combine(
                localIl2CppDirectory,
                "libil2cpp",
                "hybridclr",
                "metadata");
            string[] polymorphicOverlayFiles =
            {
                "MetadataReader.h",
                "PolymorphicDefs.h",
                "PolymorphicDatas.h",
                "PolymorphicRawImage.h",
                "PolymorphicRawImage.cpp",
                "Image.cpp"
            };
            for (int index = 0;
                 index < polymorphicOverlayFiles.Length;
                 index++)
            {
                plan.AddSnapshotFile(Path.Combine(
                    metadataDirectory,
                    polymorphicOverlayFiles[index]));
            }
        }

        private static string ResolveHotUpdateAssemblySourceDirectory(
            BuildTarget target)
        {
            return ObfuzIntegrator.GetObfuscatedHotUpdateAssemblyOutputPath(
                target);
        }

        public string ProcessCleanGeneration(
            BuildRequest request,
            BuildTarget target)
        {
            EnsureAvailable();
            LogScope();
            string outputDirectory =
                ResolveHotUpdateAssemblySourceDirectory(target);
            RunObfuzPass(target, outputDirectory);
            return outputDirectory;
        }

        public string ProcessIncrementalGeneration(
            BuildRequest request,
            BuildTarget target,
            HybridCLRReleaseBaseline baseline,
            HybridCLRIncrementalExecutionTrace trace)
        {
            EnsureAvailable();
            LogScope();
            string outputDirectory =
                ResolveHotUpdateAssemblySourceDirectory(target);
            string projectRoot = Path.GetFullPath(request.ProjectRoot);
            string symbolMappingPath = ResolveSymbolMappingPath(projectRoot);
            HybridCLRReleaseBaselineStore.RestoreSymbolMapping(
                baseline,
                symbolMappingPath);
            trace.Add("RestoreSymbolMapping");
            HybridCLRBuilder.CompileDllOnly(target);
            trace.Add("CompileDll");
            RunObfuzPass(target, outputDirectory, trace);

            ObfuzReleaseBaselineEvidence
                .ValidateIncrementalCompatibility(
                    baseline.ProviderEvidence,
                    projectRoot,
                    HybridCLRObfuzReleaseBaselineEvidenceSource
                        .ResolveMethodBridgePath(),
                    HybridCLRObfuzReleaseBaselineEvidenceSource
                        .ResolveAOTGenericReferencesPath(projectRoot));
            trace.Add("VerifyBaselineCompatibility");
            return outputDirectory;
        }

        public string GetReleaseBaselineSymbolMappingPath(string projectRoot)
        {
            return ResolveSymbolMappingPath(projectRoot);
        }

        private static string ResolveSymbolMappingPath(string projectRoot)
        {
            string root = Path.GetFullPath(projectRoot);
            Type settingsType =
                HybridCLRGenerationPlanFactory.RequireType(
                    "Obfuz.Settings.ObfuzSettings");
            PropertyInfo instanceProperty =
                HybridCLRGenerationPlanFactory.RequireProperty(
                    settingsType,
                    "Instance",
                    HybridCLRGenerationPlanFactory.PublicStatic);
            object settings = instanceProperty.GetValue(null)
                ?? throw new InvalidOperationException(
                    "ObfuzSettings.Instance returned null.");
            object symbolSettings = RequireField(
                    settingsType,
                    settings,
                    "symbolObfusSettings")
                ?? throw new InvalidOperationException(
                    "Obfuz symbol obfuscation settings are unavailable.");
            FieldInfo mappingField = ReflectionCache.GetField(
                symbolSettings.GetType(),
                "symbolMappingFile",
                HybridCLRGenerationPlanFactory.PublicInstance);
            if (mappingField == null
                || mappingField.FieldType != typeof(string))
            {
                throw new MissingFieldException(
                    symbolSettings.GetType().FullName,
                    "symbolMappingFile");
            }

            string configured =
                mappingField.GetValue(symbolSettings) as string;
            if (string.IsNullOrWhiteSpace(configured))
            {
                throw new InvalidOperationException(
                    "Obfuz symbolMappingFile is not configured.");
            }

            return HybridCLRGenerationPlanFactory.ResolveProjectPath(
                root,
                configured);
        }

        private static void EnsureAvailable()
        {
            if (!ObfuzIntegrator.IsBaseObfuzAvailable()
                || !ObfuzIntegrator.IsHybridCLRObfuzAvailable())
            {
                throw new InvalidOperationException(
                    "HybridCLR Obfuz requires compatible Obfuz and " +
                    "Obfuz4HybridCLR packages.");
            }

            if (!ObfuzIntegrator.VerifyEncryptionVMCompiled())
            {
                throw new InvalidOperationException(
                    "Obfuz prerequisites are not compiled. Generate them " +
                    "in a separate provisioning step before building " +
                    "HybridCLR content.");
            }
        }

        private static void AddSymbolMappingFiles(
            HybridCLRGenerationPlan plan,
            string projectRoot,
            Type settingsType,
            object settings)
        {
            object symbolSettings = RequireField(
                    settingsType,
                    settings,
                    "symbolObfusSettings")
                ?? throw new InvalidOperationException(
                    "Obfuz symbol obfuscation settings are unavailable.");
            Type symbolSettingsType = symbolSettings.GetType();
            AddConfiguredSnapshotFile(
                plan,
                projectRoot,
                symbolSettingsType,
                symbolSettings,
                "symbolMappingFile");
            AddConfiguredSnapshotFile(
                plan,
                projectRoot,
                symbolSettingsType,
                symbolSettings,
                "debugSymbolMappingFile");
        }

        private static void AddConfiguredSnapshotFile(
            HybridCLRGenerationPlan plan,
            string projectRoot,
            Type settingsType,
            object settings,
            string fieldName)
        {
            FieldInfo field = ReflectionCache.GetField(
                settingsType,
                fieldName,
                HybridCLRGenerationPlanFactory.PublicInstance);
            if (field == null || field.FieldType != typeof(string))
            {
                throw new MissingFieldException(
                    settingsType.FullName,
                    fieldName);
            }

            string configured = field.GetValue(settings) as string;
            if (string.IsNullOrWhiteSpace(configured))
            {
                return;
            }

            plan.AddSnapshotFile(
                HybridCLRGenerationPlanFactory.ResolveProjectPath(
                    projectRoot,
                    configured));
        }

        private static object RequireField(
            Type type,
            object instance,
            string fieldName)
        {
            return ReflectionCache.GetField(
                    type,
                    fieldName,
                    HybridCLRGenerationPlanFactory.PublicInstance)
                ?.GetValue(instance);
        }

        private void LogScope()
        {
            Debug.Log(
                $"{DebugFlag} Hot-update assembly scope: " +
                $"members=[{FormatNames(hotUpdateScope.HotUpdateAssemblyNames)}], " +
                $"obfuscated=[{FormatNames(hotUpdateScope.ObfuscatedAssemblyNames)}], " +
                $"passthrough=[{FormatNames(hotUpdateScope.NonObfuscatedButReferencingObfuscatedAssemblyNames)}].");
        }

        private static string FormatNames(IReadOnlyList<string> names)
        {
            return names == null || names.Count == 0
                ? "none"
                : string.Join(", ", names);
        }

        private void RunObfuzPass(
            BuildTarget target,
            string outputDirectory)
        {
            ObfuzPassContextSnapshot snapshot =
                ObfuzIntegrator.CapturePassContextSnapshot();
            try
            {
                ObfuzIntegrator.ObfuscateHotUpdateAssemblies(
                    target,
                    outputDirectory,
                    passPreset);
                ObfuzIntegrator
                    .GenerateMethodBridgeAndReversePInvokeWrapper(
                        target,
                        outputDirectory);
                ObfuzIntegrator.GenerateAOTGenericReference(
                    target,
                    outputDirectory);
            }
            finally
            {
                ObfuzIntegrator.RestorePassContextSnapshot(snapshot);
            }
        }

        private void RunObfuzPass(
            BuildTarget target,
            string outputDirectory,
            HybridCLRIncrementalExecutionTrace trace)
        {
            ObfuzPassContextSnapshot snapshot =
                ObfuzIntegrator.CapturePassContextSnapshot();
            try
            {
                ObfuzIntegrator.ObfuscateHotUpdateAssemblies(
                    target,
                    outputDirectory,
                    passPreset);
                trace.Add("ObfuscateHotUpdateAssemblies");
                ObfuzIntegrator
                    .GenerateMethodBridgeAndReversePInvokeWrapper(
                        target,
                        outputDirectory);
                trace.Add("GenerateMethodBridge");
                ObfuzIntegrator.GenerateAOTGenericReference(
                    target,
                    outputDirectory);
                trace.Add("GenerateAOTGenericReferences");
            }
            finally
            {
                ObfuzIntegrator.RestorePassContextSnapshot(snapshot);
            }
        }
    }
}
