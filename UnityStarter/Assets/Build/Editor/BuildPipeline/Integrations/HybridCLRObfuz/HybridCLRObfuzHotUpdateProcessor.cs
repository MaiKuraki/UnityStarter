using System;
using System.IO;
using System.Reflection;
using UnityEditor;

namespace Build.Pipeline.Editor
{
    internal sealed class HybridCLRObfuzHotUpdateProcessor :
        IHybridCLRHotUpdateProcessor
    {
        private const int AotReferenceClosurePassCount = 2;

        public bool IncludeVendorOutputPaths => true;
        public bool IncludeVendorAotBinding => true;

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

        public string ResolveHotUpdateAssemblySourceDirectory(
            BuildTarget target)
        {
            return ObfuzIntegrator.GetObfuscatedHotUpdateAssemblyOutputPath(
                target);
        }

        public void ProcessCleanGeneration(
            BuildRequest request,
            BuildTarget target)
        {
            EnsureAvailable();
            string outputDirectory =
                ResolveHotUpdateAssemblySourceDirectory(target);
            RunObfuzPass(target, outputDirectory);
        }

        public void ProcessIncrementalGeneration(
            BuildRequest request,
            BuildTarget target,
            HybridCLRReleaseBaseline baseline,
            HybridCLRIncrementalExecutionTrace trace)
        {
            EnsureAvailable();
            string outputDirectory =
                ResolveHotUpdateAssemblySourceDirectory(target);
            for (int passIndex = 1;
                 passIndex <= AotReferenceClosurePassCount;
                 passIndex++)
            {
                HybridCLRBuilder.CompileDllOnly(target);
                trace.Add(
                    passIndex == 1
                        ? "CompileDll"
                        : "CompileDllForAotReferenceClosure");
                RunObfuzPass(
                    target,
                    outputDirectory,
                    trace,
                    passIndex);
                if (passIndex < AotReferenceClosurePassCount)
                {
                    AssetDatabase.Refresh(
                        ImportAssetOptions.ForceSynchronousImport);
                }
            }

            string projectRoot = Path.GetFullPath(request.ProjectRoot);
            ObfuzReleaseBaselineEvidence
                .ValidateIncrementalCompatibilityFingerprints(
                    baseline.ProviderEvidence,
                    projectRoot,
                    HybridCLRObfuzReleaseBaselineEvidenceSource
                        .ResolveMethodBridgePath(),
                    HybridCLRObfuzReleaseBaselineEvidenceSource
                        .ResolveAOTGenericReferencesPath(projectRoot));
            trace.Add("VerifyBaselineFingerprints");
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

        private static void RunObfuzPass(
            BuildTarget target,
            string outputDirectory)
        {
            ObfuzPassContextSnapshot snapshot =
                ObfuzIntegrator.CapturePassContextSnapshot();
            try
            {
                ObfuzIntegrator.ObfuscateHotUpdateAssemblies(
                    target,
                    outputDirectory);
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

        private static void RunObfuzPass(
            BuildTarget target,
            string outputDirectory,
            HybridCLRIncrementalExecutionTrace trace,
            int passIndex)
        {
            ObfuzPassContextSnapshot snapshot =
                ObfuzIntegrator.CapturePassContextSnapshot();
            try
            {
                ObfuzIntegrator.ObfuscateHotUpdateAssemblies(
                    target,
                    outputDirectory);
                trace.Add(
                    passIndex == 1
                        ? "ObfuscateHotUpdateAssemblies"
                        : "ObfuscateForAotReferenceClosure");
                ObfuzIntegrator
                    .GenerateMethodBridgeAndReversePInvokeWrapper(
                        target,
                        outputDirectory);
                trace.Add(
                    passIndex == 1
                        ? "GenerateMethodBridge"
                        : "GenerateMethodBridgeForAotReferenceClosure");
                ObfuzIntegrator.GenerateAOTGenericReference(
                    target,
                    outputDirectory);
                trace.Add(
                    passIndex == 1
                        ? "GenerateAOTGenericReferences"
                        : "GenerateAOTGenericReferencesClosure");
            }
            finally
            {
                ObfuzIntegrator.RestorePassContextSnapshot(snapshot);
            }
        }
    }
}
