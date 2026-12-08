using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    internal static class HybridCLRBuilder
    {
        /// <summary>
        /// Serializable wrapper for AOT assembly list.
        /// </summary>
        [Serializable]
        private class AOTAssemblyList
        {
            public List<string> assemblies;
        }

        /// <summary>
        /// Serializable wrapper for the HybridCLR hot-update assembly list.
        /// </summary>
        [Serializable]
        private class HotUpdateAssemblyList
        {
            public List<string> assemblies;
        }

        private const string DEBUG_FLAG = "<color=cyan>[HybridCLR]</color>";
        internal const string AOTOutputRole =
            HybridCLROutputRolePolicy.AOTOutputRole;
        internal const string AssemblyOutputRolePrefix =
            HybridCLROutputRolePolicy.AssemblyOutputRolePrefix;

        internal static string GetAssemblyOutputRole(string groupId)
        {
            return HybridCLROutputRolePolicy.GetAssemblyOutputRole(groupId);
        }

        internal static bool IsAssemblyOutputRole(string role)
        {
            return HybridCLROutputRolePolicy.IsAssemblyOutputRole(role);
        }
        private static void Build(BuildTarget target)
        {
            Debug.Log($"{DEBUG_FLAG} Checking availability for platform: {target}...");

            // Reflection avoids compilation errors when HybridCLR is not installed.
            Type prebuildCommandType = HybridCLRPackageApi.PrebuildCommand;
            Type installerControllerType = HybridCLRPackageApi.InstallerController;

            if (prebuildCommandType == null)
            {
                throw new InvalidOperationException("HybridCLR package is not installed. Provision HybridCLR before running the build pipeline.");
            }

            if (installerControllerType != null)
            {
                try
                {
                    object installer = Activator.CreateInstance(installerControllerType);
                    MethodInfo hasInstalledMethod = ReflectionCache.GetMethod(installerControllerType, "HasInstalledHybridCLR", BindingFlags.Public | BindingFlags.Instance);

                    bool isInstalled = false;
                    if (hasInstalledMethod != null)
                    {
                        isInstalled = (bool)hasInstalledMethod.Invoke(installer, null);
                    }

                    if (!isInstalled)
                    {
                        throw new InvalidOperationException(
                            "HybridCLR is installed but not initialized. Run the HybridCLR installer as a separate provisioning step before building.");
                    }
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException("Failed to validate the HybridCLR installation.", ex);
                }
            }

            BuildTarget currentTarget = EditorUserBuildSettings.activeBuildTarget;
            if (currentTarget != target)
            {
                throw new InvalidOperationException(
                    $"HybridCLR GenerateAll uses the active build target. Active target '{currentTarget}' does not match requested target '{target}'.");
            }

            Debug.Log($"{DEBUG_FLAG} Start generating all for platform: {target}...");
            try
            {
                MethodInfo generateAllMethod = ReflectionCache.GetMethod(prebuildCommandType, "GenerateAll", BindingFlags.Public | BindingFlags.Static);
                if (generateAllMethod != null)
                {
                    generateAllMethod.Invoke(null, null);
                    Debug.Log($"{DEBUG_FLAG} Generation success for platform: {target}.");
                }
                else
                {
                    throw new MissingMethodException(prebuildCommandType.FullName, "GenerateAll");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"{DEBUG_FLAG} Generation failed for platform {target}: {e.Message}");
                throw;
            }
        }

        internal static void CompileDllOnly(BuildTarget target)
        {
            Debug.Log($"{DEBUG_FLAG} Start compiling DLLs for platform: {target}...");
            Type compileDllCommandType = HybridCLRPackageApi.CompileDllCommand;
            if (compileDllCommandType == null)
            {
                throw new InvalidOperationException("HybridCLR package is not installed. Provision HybridCLR before running the build pipeline.");
            }

            try
            {
                MethodInfo compileDllMethod = compileDllCommandType.GetMethod("CompileDll", new Type[] { typeof(BuildTarget) });
                if (compileDllMethod != null)
                {
                    compileDllMethod.Invoke(null, new object[] { target });
                    Debug.Log($"{DEBUG_FLAG} Compile DLL success for platform: {target}.");
                }
                else
                {
                    throw new MissingMethodException(compileDllCommandType.FullName, "CompileDll");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"{DEBUG_FLAG} Compile DLL failed for platform {target}: {e.Message}");
                throw;
            }
        }

        internal static IBuildDownstreamInputPublication GenerateAllAndCopy(
            BuildRequest request,
            BuildTarget target,
            HybridCLRBuildConfiguration config,
            HybridCLRReleaseBaselineExpectation baselineExpectation,
            HybridCLRReleaseBaselineEvidenceSource baselineEvidenceSource,
            string playerInvocationId,
            BuildVersionContext sourceVersion,
            out IBuildDeferredPublication baselinePublication)
        {
            baselinePublication = null;
            bool obfuscateHotUpdateAssemblies = ValidateRequest(request, config);
            HybridCLRGenerationTransaction generation =
                HybridCLRGenerationTransaction.Begin(
                    HybridCLRGenerationPlanFactory.Create(
                        target,
                        fullGeneration: true,
                        includeObfuz: obfuscateHotUpdateAssemblies));
            try
            {
                Build(target);
                if (obfuscateHotUpdateAssemblies)
                {
                    RunObfuzPostProcessing(target);
                }

                string aotSourceDirectory = GetAOTDllSourceDir(target);
                IBuildDownstreamInputPublication publication = CopyHotUpdateDlls(
                    request,
                    target,
                    config,
                    generation,
                    aotSourceDirectory);
                generation = null;
                if (baselineExpectation != null)
                {
                    try
                    {
                        if (baselineEvidenceSource == null)
                        {
                            throw new InvalidOperationException(
                                "A release baseline expectation requires its provider evidence source.");
                        }

                        baselineExpectation = baselineExpectation.WithProviderEvidence(
                            baselineEvidenceSource.Capture());
                        baselinePublication = HybridCLRReleaseBaselineTransaction.Stage(
                            baselineExpectation,
                            playerInvocationId,
                            aotSourceDirectory,
                            sourceVersion);
                    }
                    catch
                    {
                        publication.Dispose();
                        throw;
                    }
                }

                return publication;
            }
            catch (Exception generationFailure)
            {
                RollbackGenerationAndRethrow(generationFailure, generation);
                throw;
            }
        }

        internal static IBuildDownstreamInputPublication CompileDllAndCopy(
            BuildRequest request,
            BuildTarget target,
            HybridCLRBuildConfiguration config,
            HybridCLRReleaseBaseline baseline)
        {
            if (baseline == null)
            {
                throw new ArgumentNullException(nameof(baseline));
            }

            bool obfuscateHotUpdateAssemblies = ValidateRequest(request, config);
            if (obfuscateHotUpdateAssemblies)
            {
                throw new InvalidOperationException(
                    "Incremental HybridCLR + Obfuz is fail-closed because the installed Obfuz4HybridCLR API cannot consume an explicit release-baseline AOT directory.");
            }

            HybridCLRGenerationTransaction generation =
                HybridCLRGenerationTransaction.Begin(
                    HybridCLRGenerationPlanFactory.Create(
                        target,
                        fullGeneration: false,
                        includeObfuz: obfuscateHotUpdateAssemblies));
            try
            {
                CompileDllOnly(target);
                if (obfuscateHotUpdateAssemblies)
                {
                    RunObfuzPostProcessing(target);
                }

                IBuildDownstreamInputPublication publication = CopyHotUpdateDlls(
                    request,
                    target,
                    config,
                    generation,
                    baseline.AOTDirectory);
                generation = null;
                return publication;
            }
            catch (Exception generationFailure)
            {
                RollbackGenerationAndRethrow(generationFailure, generation);
                throw;
            }
        }

        internal static IBuildDownstreamInputPublication
            CompileObfuzDllWithBaselineAndCopy(
                BuildRequest request,
                BuildTarget target,
                HybridCLRBuildConfiguration config,
                HybridCLRReleaseBaseline baseline)
        {
            if (baseline == null)
            {
                throw new ArgumentNullException(nameof(baseline));
            }

            if (!ValidateRequest(request, config))
            {
                throw new InvalidOperationException(
                    "The validated AOT baseline path requires the HybridCLR + Obfuz provider.");
            }

            var trace = new HybridCLRObfuzIncrementalExecutionTrace();
            HybridCLRGenerationTransaction generation =
                HybridCLRGenerationTransaction.Begin(
                    HybridCLRGenerationPlanFactory.Create(
                        target,
                        fullGeneration: false,
                        includeObfuz: true,
                        includeObfuzAotBinding: true));
            try
            {
                CompileDllOnly(target);
                trace.Add("CompileDll");
                string outputDirectory =
                    ObfuzIntegrator.GetObfuscatedHotUpdateAssemblyOutputPath(
                        target);
                ObfuzPassContextSnapshot passContextSnapshot =
                    ObfuzIntegrator.CapturePassContextSnapshot();
                try
                {
                    ObfuzIntegrator.ObfuscateHotUpdateAssemblies(
                        target,
                        outputDirectory);
                    trace.Add("ObfuscateHotUpdateAssemblies");

                    string implicitAotDirectory =
                        GetAOTDllSourceDir(target);
                    using (HybridCLRObfuzVendorAotScope scope =
                           HybridCLRObfuzVendorAotScope.Bind(
                               generation,
                               implicitAotDirectory,
                               baseline))
                    {
                        trace.Add("BindAotBaseline");
                        ObfuzIntegrator
                            .GenerateMethodBridgeAndReversePInvokeWrapper(
                                target,
                                outputDirectory);
                        trace.Add("GenerateMethodBridge");
                        ObfuzIntegrator.GenerateAOTGenericReference(
                            target,
                            outputDirectory);
                        trace.Add("GenerateAOTGenericReferences");
                        string projectRoot = Path.GetFullPath(
                            request.ProjectRoot);
                        ObfuzReleaseBaselineEvidence
                            .ValidateIncrementalCompatibilityFingerprints(
                                baseline.ProviderEvidence,
                                projectRoot,
                                HybridCLRObfuzReleaseBaselineEvidenceSource
                                    .ResolveMethodBridgePath(),
                                HybridCLRObfuzReleaseBaselineEvidenceSource
                                    .ResolveAOTGenericReferencesPath(
                                        projectRoot));
                        trace.Add("VerifyBaselineFingerprints");
                    }
                }
                finally
                {
                    ObfuzIntegrator.RestorePassContextSnapshot(
                        passContextSnapshot);
                }

                trace.Add("RestoreImplicitAotDirectory");
                IBuildDownstreamInputPublication publication =
                    CopyHotUpdateDlls(
                        request,
                        target,
                        config,
                        generation,
                        baseline.AOTDirectory);
                trace.Add("StageHotUpdateOutputs");
                generation = null;
                trace.LogCompleted();
                return publication;
            }
            catch (Exception generationFailure)
            {
                trace.LogUnchangedBinding();
                RollbackGenerationAndRethrow(
                    generationFailure,
                    generation);
                throw;
            }
        }

        private static void RollbackGenerationAndRethrow(
            Exception generationFailure,
            HybridCLRGenerationTransaction generation)
        {
            Exception failure = generationFailure;
            if (generation != null)
            {
                try
                {
                    generation.Dispose();
                    if (generation.RestoredAssets)
                    {
                        AssetDatabase.Refresh();
                    }
                }
                catch (Exception rollbackFailure)
                {
                    failure = new AggregateException(
                        "HybridCLR generation failed and durable generation rollback did not complete.",
                        generationFailure,
                        rollbackFailure);
                }
            }

            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static bool ValidateRequest(
            BuildRequest request,
            HybridCLRBuildConfiguration config)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            ValidateHybridCLRSettings(request, config);

            if (config.Variant != HybridCLRBuildVariant.Obfuz)
            {
                return false;
            }

            if (!ObfuzIntegrator.IsBaseObfuzAvailable() || !ObfuzIntegrator.IsHybridCLRObfuzAvailable())
            {
                throw new InvalidOperationException(
                    "HybridCLR Obfuz requires compatible Obfuz and Obfuz4HybridCLR packages.");
            }

            if (!ObfuzIntegrator.VerifyEncryptionVMCompiled())
            {
                throw new InvalidOperationException(
                    "Obfuz prerequisites are not compiled. Generate them in a separate provisioning step before building HybridCLR content.");
            }

            return true;
        }

        private static void RunObfuzPostProcessing(BuildTarget target)
        {
            ObfuzPassContextSnapshot snapshot =
                ObfuzIntegrator.CapturePassContextSnapshot();
            try
            {
                string outputDirectory =
                    ObfuzIntegrator.GetObfuscatedHotUpdateAssemblyOutputPath(
                        target);
                ObfuzIntegrator.ObfuscateHotUpdateAssemblies(
                    target,
                    outputDirectory);
                ObfuzIntegrator.GenerateMethodBridgeAndReversePInvokeWrapper(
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

        private static IBuildDownstreamInputPublication CopyHotUpdateDlls(
            BuildRequest request,
            BuildTarget target,
            HybridCLRBuildConfiguration config,
            HybridCLRGenerationTransaction generation,
            string aotSourceDirectory)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (generation == null)
            {
                throw new ArgumentNullException(nameof(generation));
            }

            generation.ValidateActive();
            string sourceDirectory = GetHybridCLROutputDir(target);
            if (config.Variant == HybridCLRBuildVariant.Obfuz)
            {
                sourceDirectory = ObfuzIntegrator.GetObfuscatedHotUpdateAssemblyOutputPath(target);
                if (string.IsNullOrWhiteSpace(sourceDirectory) || !Directory.Exists(sourceDirectory))
                {
                    throw new DirectoryNotFoundException(
                        $"HybridCLR hot-update obfuscation is enabled, but its output directory was not found: '{sourceDirectory}'.");
                }

                Debug.Log($"{DEBUG_FLAG} Using obfuscated assemblies from: {sourceDirectory}");
            }

            if (string.IsNullOrWhiteSpace(sourceDirectory) || !Directory.Exists(sourceDirectory))
            {
                throw new DirectoryNotFoundException(
                    $"HybridCLR output directory was not found after generation: '{sourceDirectory}'.");
            }

            if (string.IsNullOrWhiteSpace(aotSourceDirectory)
                || !Directory.Exists(aotSourceDirectory))
            {
                throw new DirectoryNotFoundException(
                    $"Validated HybridCLR AOT input directory was not found: '{aotSourceDirectory}'.");
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            IReadOnlyList<HybridCLRAssemblyOutputGroup> groups =
                config.GetActiveAssemblyOutputGroups(request);
            IReadOnlyList<HybridCLROutputTarget> outputTargets =
                CreateManagedOutputTargets(groups, config, projectRoot);
            generation.ValidateNoOutputTargetOverlap(outputTargets);
            HybridCLROutputTransaction transaction = HybridCLROutputTransaction.Begin(projectRoot, outputTargets);
            try
            {
                foreach (HybridCLRAssemblyOutputGroup group in groups)
                {
                    StageConfiguredAssemblies(
                        projectRoot,
                        sourceDirectory,
                        group.AssemblyNames,
                        GetAssemblyOutputRole(group.DeploymentGroupId),
                        HybridCLRArtifactContracts.HotUpdateManifestFileName,
                        transaction);
                }

                StageAOTAssemblies(projectRoot, aotSourceDirectory, transaction);
                return new HybridCLROutputPublication(transaction, generation);
            }
            catch (Exception stagingException)
            {
                Exception failure = stagingException;
                try
                {
                    transaction.Dispose();
                }
                catch (Exception rollbackException)
                {
                    failure = new AggregateException(
                        "HybridCLR output staging failed and durable cleanup did not complete.",
                        stagingException,
                        rollbackException);
                }

                ExceptionDispatchInfo.Capture(failure).Throw();
                throw;
            }
        }

        private sealed class HybridCLROutputPublication : IBuildSourceQualificationPublication
        {
            private sealed class SourceQualificationSuspension : IDisposable
            {
                private IDisposable outputSuspension;
                private IDisposable generationSuspension;

                internal SourceQualificationSuspension(
                    IDisposable outputSuspension,
                    IDisposable generationSuspension)
                {
                    this.outputSuspension = outputSuspension;
                    this.generationSuspension = generationSuspension;
                }

                public void Dispose()
                {
                    IDisposable currentGeneration = generationSuspension;
                    IDisposable currentOutput = outputSuspension;
                    generationSuspension = null;
                    outputSuspension = null;

                    // Generation produced the staged output inputs, so it must return to
                    // publication-ready state before those outputs are installed again.
                    // If it cannot resume, leave the output transaction suspended. The
                    // publication owner will then roll both transactions back in dependency
                    // order instead of exposing an output whose generation state is unknown.
                    currentGeneration?.Dispose();
                    currentOutput?.Dispose();
                }
            }

            private HybridCLROutputTransaction transaction;
            private HybridCLRGenerationTransaction generation;
            private bool activated;

            public HybridCLROutputPublication(
                HybridCLROutputTransaction transaction,
                HybridCLRGenerationTransaction generation)
            {
                this.transaction = transaction
                    ?? throw new ArgumentNullException(nameof(transaction));
                this.generation = generation
                    ?? throw new ArgumentNullException(nameof(generation));
            }

            public string Id => HybridCLROutputTransaction.PublicationId;
            public string RecoveryStateRelativePath =>
                HybridCLROutputTransaction.StateRelativePath;

            public void ActivateForDownstream()
            {
                ThrowIfDisposed();
                if (activated)
                {
                    throw new InvalidOperationException(
                        "HybridCLR outputs have already been activated for downstream steps.");
                }

                generation.ValidateActive();
                transaction.ActivateForDownstream();
                activated = true;
                AssetDatabase.Refresh();
            }

            public IDisposable SuspendForSourceQualification()
            {
                ThrowIfDisposed();
                if (!activated)
                {
                    throw new InvalidOperationException(
                        "HybridCLR outputs must be activated before source qualification can suspend them.");
                }

                generation.ValidateActive();
                IDisposable outputSuspension =
                    transaction.SuspendForSourceQualification();
                try
                {
                    IDisposable generationSuspension =
                        generation.SuspendForSourceQualification();
                    return new SourceQualificationSuspension(
                        outputSuspension,
                        generationSuspension);
                }
                catch
                {
                    // The generation transaction may have stopped at any durable suspension
                    // checkpoint. Do not reinstall downstream outputs against that unknown
                    // state. Publication disposal owns the fail-closed output -> generation
                    // rollback and retains either journal if recovery cannot complete.
                    throw;
                }
            }

            public void Publish()
            {
                ThrowIfDisposed();
                generation.ValidateActive();
                transaction.Publish();
            }

            public void Complete()
            {
                ThrowIfDisposed();
                // Generation commits first. If the process terminates before the final output
                // transaction completes, the shared terminal decision still directs output
                // recovery to commit rather than roll back.
                generation.Commit();
                transaction.Complete();
            }

            public void Dispose()
            {
                if (transaction == null && generation == null)
                {
                    return;
                }

                Exception failure = null;
                try
                {
                    transaction?.Dispose();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
                    transaction = null;
                }

                try
                {
                    generation?.Dispose();
                }
                catch (Exception exception)
                {
                    failure = failure == null
                        ? exception
                        : new AggregateException(
                            "HybridCLR output and generation cleanup both failed.",
                            failure,
                            exception);
                }
                finally
                {
                    if (generation != null && generation.RestoredAssets)
                    {
                        try
                        {
                            AssetDatabase.Refresh();
                        }
                        catch (Exception exception)
                        {
                            failure = failure == null
                                ? exception
                                : new AggregateException(
                                    "HybridCLR cleanup and generation AssetDatabase refresh both failed.",
                                    failure,
                                    exception);
                        }
                    }

                    generation = null;
                }

                if (activated)
                {
                    try
                    {
                        AssetDatabase.Refresh();
                    }
                    catch (Exception exception)
                    {
                        failure = failure == null
                            ? exception
                            : new AggregateException(
                                "HybridCLR rollback and AssetDatabase refresh both failed.",
                                failure,
                                exception);
                    }
                }

                if (failure != null)
                {
                    ExceptionDispatchInfo.Capture(failure).Throw();
                }
            }

            private void ThrowIfDisposed()
            {
                if (transaction == null || generation == null)
                {
                    throw new ObjectDisposedException(nameof(HybridCLROutputPublication));
                }
            }
        }

        internal static void ValidateManagedOutputOwnership(
            BuildRequest request,
            HybridCLRBuildConfiguration config,
            string projectRoot)
        {
            ValidateManagedOutputOwnershipCore(
                request,
                config,
                projectRoot,
                ensureNoPendingRecovery: true);
        }

        internal static void ValidateActiveManagedOutputOwnership(
            BuildRequest request,
            HybridCLRBuildConfiguration config,
            string projectRoot)
        {
            ValidateManagedOutputOwnershipCore(
                request,
                config,
                projectRoot,
                ensureNoPendingRecovery: false);
        }

        private static void ValidateManagedOutputOwnershipCore(
            BuildRequest request,
            HybridCLRBuildConfiguration config,
            string projectRoot,
            bool ensureNoPendingRecovery)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (ensureNoPendingRecovery)
            {
                HybridCLROutputTransaction.EnsureNoPendingRecovery(projectRoot);
            }

            IReadOnlyList<HybridCLRAssemblyOutputGroup> groups =
                config.GetActiveAssemblyOutputGroups(request);
            IReadOnlyList<HybridCLROutputTarget> targets =
                CreateManagedOutputTargets(groups, config, projectRoot);
            HybridCLROutputTransaction.ValidateExistingOutputs(targets);
        }

        internal static void RecoverPendingManagedOutputs(string projectRoot)
        {
            // Recovery is intentionally independent of feature applicability and the current
            // configuration. The central journal owns every path from the interrupted run.
            bool recovered = HybridCLROutputTransaction.RecoverPending(projectRoot);
            if (recovered)
            {
                // Recovery is itself atomic. Refresh only after it has restored the complete
                // pre-transaction output set or finished committed-state cleanup.
                AssetDatabase.Refresh();
            }
        }

        internal static void RecoverPendingGenerationInputs(string projectRoot)
        {
            bool recovered = HybridCLRGenerationTransaction.RecoverPending(
                projectRoot,
                out bool assetsChanged);
            if (recovered && assetsChanged)
            {
                AssetDatabase.Refresh();
            }
        }

        private static IReadOnlyList<HybridCLROutputTarget> CreateManagedOutputTargets(
            IReadOnlyList<HybridCLRAssemblyOutputGroup> groups,
            HybridCLRBuildConfiguration config,
            string projectRoot)
        {
            if (groups.Count == 0)
            {
                throw new InvalidOperationException(
                    "HybridCLR requires at least one enabled assembly output group.");
            }

            var targets = new List<HybridCLROutputTarget>(groups.Count + 1);
            foreach (HybridCLRAssemblyOutputGroup group in groups)
            {
                targets.Add(new HybridCLROutputTarget(
                    GetAssemblyOutputRole(group.DeploymentGroupId),
                    BuildPathPolicy.ResolveGeneratedAssetsDirectory(
                        projectRoot,
                        group.DllOutputDirectoryPath)));
            }

            string aotPath = config.AOTDllOutputDirectoryPath;
            if (string.IsNullOrWhiteSpace(aotPath))
            {
                throw new InvalidOperationException("HybridCLR AOT DLL output directory is required.");
            }

            targets.Add(new HybridCLROutputTarget(
                AOTOutputRole,
                BuildPathPolicy.ResolveGeneratedAssetsDirectory(projectRoot, aotPath)));

            // Validation also rejects parent/child overlap and portable casing aliases.
            HybridCLROutputTransaction.ValidateTargets(targets);
            return targets;
        }

        private static void StageConfiguredAssemblies(
            string projectRoot,
            string sourceDirectory,
            IReadOnlyList<string> assemblyNames,
            string outputRole,
            string listFileName,
            HybridCLROutputTransaction transaction)
        {
            if (IsAssemblyOutputRole(outputRole) && assemblyNames.Count == 0)
            {
                throw new InvalidOperationException(
                    $"HybridCLR assembly output '{outputRole}' has no configured assemblies.");
            }

            var artifacts = new List<string>(assemblyNames.Count + 1);
            var assetPaths = new List<string>(assemblyNames.Count);
            foreach (string assemblyName in assemblyNames)
            {
                string artifactName =
                    assemblyName + HybridCLRArtifactContracts.ManagedAssemblyArtifactSuffix;
                string sourcePath = BuildPathPolicy.EnsureSafeReadableFile(
                    sourceDirectory,
                    Path.Combine(sourceDirectory, assemblyName + ".dll"));
                string stagingPath = transaction.GetStagingFilePath(outputRole, artifactName);
                CopyGeneratedFile(sourcePath, stagingPath);
                artifacts.Add(artifactName);
                assetPaths.Add(GetProjectAssetPath(
                    projectRoot,
                    transaction.GetFinalFilePath(outputRole, artifactName)));
            }

            if (assetPaths.Count > 0)
            {
                string listPath = transaction.GetStagingFilePath(outputRole, listFileName);
                GenerateAssemblyList(listPath, assetPaths);
                artifacts.Add(listFileName);
            }

            transaction.CompleteStaging(outputRole, artifacts);
            Debug.Log(
                $"{DEBUG_FLAG} Staged {assemblyNames.Count} {outputRole} assemblies for transactional publication.");
        }

        private static void StageAOTAssemblies(
            string projectRoot,
            string sourceDirectory,
            HybridCLROutputTransaction transaction)
        {
            string[] sourceFiles = Directory.GetFiles(sourceDirectory, "*.dll", SearchOption.TopDirectoryOnly);
            Array.Sort(sourceFiles, StringComparer.Ordinal);
            if (sourceFiles.Length == 0)
            {
                throw new FileNotFoundException(
                    $"HybridCLR stripped-AOT directory contains no DLL assemblies: '{sourceDirectory}'.");
            }

            var artifacts = new List<string>(sourceFiles.Length + 1);
            var assetPaths = new List<string>(sourceFiles.Length);
            foreach (string sourceFile in sourceFiles)
            {
                string readableSource = BuildPathPolicy.EnsureSafeReadableFile(sourceDirectory, sourceFile);
                string artifactName = Path.GetFileName(sourceFile) + ".bytes";
                string stagingPath = transaction.GetStagingFilePath(AOTOutputRole, artifactName);
                CopyGeneratedFile(readableSource, stagingPath);
                artifacts.Add(artifactName);
                assetPaths.Add(GetProjectAssetPath(
                    projectRoot,
                    transaction.GetFinalFilePath(AOTOutputRole, artifactName)));
            }

            const string listFileName =
                HybridCLRArtifactContracts.AOTManifestFileName;
            GenerateAOTAssemblyList(
                transaction.GetStagingFilePath(AOTOutputRole, listFileName),
                assetPaths);
            artifacts.Add(listFileName);
            transaction.CompleteStaging(AOTOutputRole, artifacts);
            Debug.Log(
                $"{DEBUG_FLAG} Staged {sourceFiles.Length} AOT assemblies for transactional publication.");
        }

        private static void ValidateHybridCLRSettings(
            BuildRequest request,
            HybridCLRBuildConfiguration config)
        {
            Type settingsUtilType = HybridCLRPackageApi.SettingsUtil;
            if (settingsUtilType == null)
            {
                throw new InvalidOperationException(
                    "HybridCLR SettingsUtil API is unavailable. "
                    + HybridCLRPackageApi.DescribeResolution());
            }

            PropertyInfo namesProperty = ReflectionCache.GetProperty(
                settingsUtilType,
                "HotUpdateAssemblyNamesExcludePreserved",
                BindingFlags.Public | BindingFlags.Static);
            if (namesProperty == null)
            {
                throw new MissingMemberException(settingsUtilType.FullName, "HotUpdateAssemblyNamesExcludePreserved");
            }

            object value = namesProperty.GetValue(null);
            if (!(value is IEnumerable<string> hybridAssemblyNames))
            {
                throw new InvalidOperationException(
                    "HybridCLR SettingsUtil returned an incompatible hot-update assembly collection.");
            }

            IReadOnlyList<string> configuredNames =
                config.GetActiveAssemblyNames(request);
            var uniqueConfiguredNames = new HashSet<string>(StringComparer.Ordinal);
            var duplicateNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (string assemblyName in configuredNames)
            {
                if (!uniqueConfiguredNames.Add(assemblyName))
                {
                    duplicateNames.Add(assemblyName);
                }
            }

            if (duplicateNames.Count > 0)
            {
                throw new InvalidOperationException(
                    $"HybridCLRBuildConfiguration contains duplicate assembly entries: {string.Join(", ", duplicateNames)}.");
            }

            var hybridNames = new HashSet<string>(hybridAssemblyNames, StringComparer.Ordinal);
            var missingNames = uniqueConfiguredNames.Where(name => !hybridNames.Contains(name)).ToArray();
            if (missingNames.Length > 0)
            {
                throw new InvalidOperationException(
                    "HybridCLRBuildConfiguration contains assemblies that are absent from HybridCLR Settings > " +
                    $"Hot Update Assembly Definitions: {string.Join(", ", missingNames)}.");
            }
        }

        private static string GetHybridCLROutputDir(BuildTarget target)
        {
            return GetRequiredHybridCLRDirectory(target, "GetHotUpdateDllsOutputDirByTarget");
        }

        private static string GetAOTDllSourceDir(BuildTarget target)
        {
            return GetRequiredHybridCLRDirectory(target, "GetAssembliesPostIl2CppStripDir");
        }

        private static string GetRequiredHybridCLRDirectory(BuildTarget target, string methodName)
        {
            Type settingsUtilType = HybridCLRPackageApi.SettingsUtil;
            if (settingsUtilType == null)
            {
                throw new InvalidOperationException(
                    "HybridCLR SettingsUtil API is unavailable. "
                    + HybridCLRPackageApi.DescribeResolution());
            }

            MethodInfo getDirectoryMethod = ReflectionCache.GetMethod(
                settingsUtilType,
                methodName,
                BindingFlags.Public | BindingFlags.Static,
                new[] { typeof(BuildTarget) });
            if (getDirectoryMethod == null)
            {
                throw new MissingMethodException(settingsUtilType.FullName, methodName);
            }

            string directory = getDirectoryMethod.Invoke(null, new object[] { target }) as string;
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new InvalidOperationException(
                    $"HybridCLR '{methodName}' returned an empty directory for build target '{target}'.");
            }

            return directory;
        }

        private static void GenerateAssemblyList(string outputPath, List<string> assemblyPaths)
        {
            if (assemblyPaths == null || assemblyPaths.Count == 0)
            {
                throw new ArgumentException("At least one assembly is required for an assembly list.", nameof(assemblyPaths));
            }

            var list = new HotUpdateAssemblyList { assemblies = assemblyPaths };
            WriteAssemblyList(outputPath, JsonUtility.ToJson(list, true), assemblyPaths.Count);
        }

        private static void GenerateAOTAssemblyList(string outputPath, List<string> assemblyPaths)
        {
            if (assemblyPaths == null || assemblyPaths.Count == 0)
            {
                throw new ArgumentException("At least one AOT assembly is required for an assembly list.", nameof(assemblyPaths));
            }

            var list = new AOTAssemblyList { assemblies = assemblyPaths };
            WriteAssemblyList(outputPath, JsonUtility.ToJson(list, true), assemblyPaths.Count);
        }

        private static void WriteAssemblyList(string outputPath, string json, int assemblyCount)
        {
            HybridCLROutputOwnership.WriteFileDurably(
                outputPath,
                new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(json));
            Debug.Log($"{DEBUG_FLAG} Assembly list staged: {outputPath} ({assemblyCount} assemblies)");
        }

        private static string GetProjectAssetPath(string projectRoot, string fullPath)
        {
            string assetsRoot = Path.GetFullPath(Path.Combine(projectRoot, "Assets"));
            string normalizedFullPath = Path.GetFullPath(fullPath);
            if (!BuildPathPolicy.IsStrictDescendant(assetsRoot, normalizedFullPath))
            {
                throw new InvalidOperationException(
                    $"HybridCLR generated artifact must remain inside Assets: '{normalizedFullPath}'.");
            }

            string normalizedAssetsRoot = assetsRoot.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);
            string relativeToAssets = normalizedFullPath.Substring(normalizedAssetsRoot.Length + 1);
            return ("Assets/" + relativeToAssets).Replace('\\', '/');
        }

        private static void CopyGeneratedFile(string sourcePath, string destinationPath)
        {
            if (string.IsNullOrWhiteSpace(sourcePath))
            {
                throw new ArgumentException("Generated source file is required.", nameof(sourcePath));
            }

            if (!File.Exists(sourcePath))
            {
                throw new FileNotFoundException(
                    $"HybridCLR generated source file was not found: '{sourcePath}'.",
                    sourcePath);
            }

            if (string.IsNullOrWhiteSpace(destinationPath))
            {
                throw new ArgumentException("Generated destination file is required.", nameof(destinationPath));
            }

            try
            {
                HybridCLRFileIdentity identity =
                    HybridCLROutputOwnership.CaptureRequiredFileIdentity(
                        sourcePath,
                        "generated source artifact");
                HybridCLROutputOwnership.CopyFileAndVerify(
                    sourcePath,
                    destinationPath,
                    identity,
                    "generated artifact staging");
            }
            catch (Exception exception) when (IsExpectedFileSystemException(exception))
            {
                throw new IOException(
                    $"Failed to copy HybridCLR generated file from '{sourcePath}' to '{destinationPath}'.",
                    exception);
            }
        }

        private static bool IsExpectedFileSystemException(Exception exception)
        {
            return exception is IOException
                || exception is UnauthorizedAccessException
                || exception is ArgumentException
                || exception is NotSupportedException
                || exception is System.Security.SecurityException;
        }

    }
}
