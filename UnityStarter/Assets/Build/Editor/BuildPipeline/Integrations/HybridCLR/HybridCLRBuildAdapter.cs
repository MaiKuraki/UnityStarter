using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [HotUpdateAdapterRegistration(
        HybridCLRHotUpdateProviderIds.Standard,
        typeof(HybridCLRBuildConfiguration))]
    public class HybridCLRBuildAdapter :
        IHotUpdateBuildAdapter,
        IHotUpdatePlayerBuildValidator,
        IHotUpdatePlayerBuildArtifactValidator
    {
        public virtual string ProviderId => HybridCLRHotUpdateProviderIds.Standard;
        public virtual Type ConfigurationType => typeof(HybridCLRBuildConfiguration);

        public BuildStepRequirements GetRequirements(HotUpdateBuildRequest request)
        {
            RequireConfiguration(request);
            return BuildStepRequirements.UnityGlobalState;
        }

        public IReadOnlyList<string> Validate(HotUpdateBuildRequest request)
        {
            var errors = new List<string>();
            HybridCLRBuildConfiguration config;
            try
            {
                config = RequireConfiguration(request);
            }
            catch (Exception exception)
            {
                errors.Add(exception.Message);
                return errors;
            }

            ValidateSingleHybridCLRInvocation(request, errors);

            if (request.Context.Request.ScriptingBackend !=
                ScriptingImplementation.IL2CPP)
            {
                errors.Add(
                    "HybridCLR requires the IL2CPP scripting backend. " +
                    "The integration never allows the package to rewrite the backend during a nested Player build.");
            }

            // Gate before ValidateSupport so an auto-provisioned toolchain is
            // picked up in the same run.
            HybridCLRFeatureGate.ApplyState(
                hybridClrEnabledByRecipe: true,
                autoProvisionToolchain: config.AutoProvisionToolchain,
                errors);

            BuildIncrementality effectiveIncrementality =
                ResolveEffectiveIncrementality(request, config);
            string supportFailure = HybridCLRVersionSupport.ValidateSupport(
                effectiveIncrementality);
            if (supportFailure != null)
            {
                errors.Add(
                    "HybridCLR is not installed or its supported editor API is unavailable: " +
                    supportFailure);
            }

            IReadOnlyList<HybridCLRAssemblyOutputGroup> configuredGroups =
                config.AssemblyOutputGroups;
            var groups = new List<HybridCLRAssemblyOutputGroup>(
                configuredGroups.Count);
            for (int index = 0; index < configuredGroups.Count; index++)
            {
                HybridCLRAssemblyOutputGroup group = configuredGroups[index];
                IReadOnlyList<string> gateErrors =
                    group.CapabilityGate?.ValidateConfiguration(
                        $"assembly output group '{group.DeploymentGroupId}'") ??
                    Array.Empty<string>();
                if (gateErrors.Count > 0)
                {
                    errors.AddRange(gateErrors);
                    continue;
                }

                if (group.IsActive(request.Context.Request))
                {
                    groups.Add(group);
                }
                else
                {
                    Debug.Log(
                        $"[HybridCLR] Assembly output group " +
                        $"'{group.DeploymentGroupId}' skipped by capability gate: " +
                        $"{group.CapabilityGate?.Describe() ?? "Always"}.");
                }
            }

            if (groups.Count == 0)
            {
                errors.Add(
                    "HybridCLRBuildConfiguration must contain at least one active assembly output group.");
            }

            if (configuredGroups.Count > HybridCLRBuildConfiguration.MaximumAssemblyOutputGroupCount)
            {
                errors.Add(
                    $"HybridCLRBuildConfiguration supports at most {HybridCLRBuildConfiguration.MaximumAssemblyOutputGroupCount} assembly output groups.");
            }

            var outputPaths = new List<string>(groups.Count + 1);
            var groupIds = new HashSet<string>(StringComparer.Ordinal);
            var assemblyNames = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < groups.Count; index++)
            {
                HybridCLRAssemblyOutputGroup group = groups[index];
                string groupId = group.DeploymentGroupId;
                try
                {
                    BuildIdentityPolicy.ValidateBuildIdentifier(
                        groupId,
                        "assembly output group id");
                    if (!groupIds.Add(groupId))
                    {
                        errors.Add(
                            $"assembly output group id '{groupId}' is configured more than once.");
                    }
                }
                catch (ArgumentException exception)
                {
                    errors.Add(exception.Message);
                }

                IReadOnlyList<string> names = Array.Empty<string>();
                bool assembliesResolved = false;
                try
                {
                    names = group.ResolveAssemblies().AssemblyNames;
                    assembliesResolved = true;
                }
                catch (Exception exception) when (
                    !(exception is OutOfMemoryException))
                {
                    errors.Add(
                        $"assembly output group '{groupId}': " +
                        exception.Message);
                }

                if (assembliesResolved && names.Count == 0)
                {
                    errors.Add(
                        $"assembly output group '{groupId}' requires at least one hot-update assembly.");
                }

                foreach (string assemblyName in names)
                {
                    if (!assemblyNames.Add(assemblyName))
                    {
                        errors.Add(
                            $"Hot-update assembly '{assemblyName}' is assigned to more than one assembly output group.");
                    }
                }

                string outputPath = ValidateGeneratedOutput(
                    request.Context.Request.ProjectRoot,
                    group.DllOutputDirectoryPath,
                    $"assembly output group '{groupId}'",
                    errors);
                if (!string.IsNullOrWhiteSpace(outputPath))
                {
                    outputPaths.Add(outputPath);
                }
            }

            if (string.IsNullOrWhiteSpace(config.AOTDllOutputDirectoryPath))
            {
                errors.Add(
                    "HybridCLRBuildConfiguration must define an AOT DLL output directory.");
            }

            string aotOutput = ValidateGeneratedOutput(
                request.Context.Request.ProjectRoot,
                config.AOTDllOutputDirectoryPath,
                "AOT DLL",
                errors);
            if (!string.IsNullOrWhiteSpace(aotOutput))
            {
                outputPaths.Add(aotOutput);
            }

            EnsureDistinctGeneratedOutputs(outputPaths, errors);
            if (outputPaths.Count == groups.Count + 1)
            {
                try
                {
                    request.Context.RegisterExclusiveOutputPaths(
                        request.Invocation.InvocationId,
                        outputPaths);
                }
                catch (Exception exception)
                {
                    errors.Add(
                        "HybridCLR exclusive output claim validation failed: " +
                        exception.Message);
                }

                try
                {
                    HybridCLRBuilder.ValidateManagedOutputOwnership(
                        request.Context.Request,
                        config,
                        request.Context.Request.ProjectRoot);
                }
                catch (Exception exception)
                {
                    errors.Add(
                        "HybridCLR generated-output ownership validation failed: " +
                        exception.Message);
                }
            }

            ValidateProvider(request, config, errors);

            if (errors.Count == 0)
            {
                try
                {
                    HybridCLRReleaseBaselineTransaction.EnsureNoPendingRecovery(
                        request.Context.Request.ProjectRoot);
                    if (effectiveIncrementality ==
                        BuildIncrementality.Incremental)
                    {
                        HybridCLRReleaseBaselineExpectation expectation =
                            CreateReleaseBaselineExpectation(
                                request.Context,
                                request.Invocation,
                                config);
                        ValidateIncrementalReleaseBaselineWithEvidence(
                            request,
                            config,
                            expectation);
                    }
                    else if (HybridCLRReleaseBaselineEligibility
                             .TryGetExplicitReleasePlayerConsumer(
                                 request.Context,
                                 request.Invocation,
                                 out _,
                                 out _))
                    {
                        HybridCLRReleaseBaselineExpectation expectation =
                            CreateReleaseBaselineExpectation(
                                request.Context,
                                request.Invocation,
                                config);
                        ValidateCleanReleaseBaselineWithEvidence(
                            request.Context,
                            expectation);
                    }
                }
                catch (Exception exception)
                {
                    errors.Add(
                        "HybridCLR release-baseline preflight failed: " +
                        exception.Message);
                }
            }

            return errors;
        }

        public IReadOnlyList<string> ValidatePlayerBuild(
            HotUpdateBuildRequest request)
        {
            RequireConfiguration(request);
            // Hot-update compilation reads PlayerSettings, and the global-state
            // scope normalizes the cheat symbol before any compilation starts,
            // so the hot-update DLLs and the Player observe the same defines.
            return Array.Empty<string>();
        }

        public IReadOnlyList<string> ValidatePlayerBuildArtifacts(
            HotUpdatePlayerBuildArtifactRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            HybridCLRBuildConfiguration configuration =
                RequireConfiguration(request.HotUpdateRequest);
            return HybridCLRPlayerBuildArtifactValidation.Validate(
                request.HotUpdateRequest.Context.Request,
                configuration,
                request.StagedOutputPath,
                request.BuildFilePaths);
        }

        public virtual void Execute(HotUpdateBuildRequest request)
        {
            HybridCLRBuildConfiguration configuration = RequireConfiguration(request);
            BuildIncrementality effectiveIncrementality =
                ResolveEffectiveIncrementality(request, configuration);
            HybridCLRReleaseBaselineEvidenceSource baselineEvidenceSource =
                CreateReleaseBaselineEvidenceSource(request, configuration);
            IBuildDownstreamInputPublication publication = null;
            IBuildDeferredPublication baselinePublication = null;
            try
            {
                if (effectiveIncrementality ==
                    BuildIncrementality.Incremental)
                {
                    HybridCLRReleaseBaselineExpectation expectation =
                        CreateReleaseBaselineExpectation(
                            request.Context,
                            request.Invocation,
                            configuration);
                    HybridCLRReleaseBaseline baseline =
                        ResolveReleaseBaselineWithEvidence(
                            request.Context,
                            expectation);
                    publication = HybridCLRBuilder.CompileDllAndCopy(
                        request.Context.Request,
                        request.Context.Request.Target,
                        configuration,
                        baseline);
                }
                else
                {
                    HybridCLRReleaseBaselineExpectation expectation = null;
                    string playerInvocationId = null;
                    if (HybridCLRReleaseBaselineEligibility
                        .TryGetExplicitReleasePlayerConsumer(
                            request.Context,
                            request.Invocation,
                            out string consumerInvocationId,
                            out string ineligibleReason))
                    {
                        expectation =
                            CreateReleaseBaselineExpectation(
                                request.Context,
                                request.Invocation,
                                configuration);
                        playerInvocationId = consumerInvocationId;
                    }
                    else
                    {
                        Debug.Log(
                            $"[BuildPipeline] Clean HybridCLR invocation '{request.Invocation.InvocationId}' " +
                            $"will not publish a release baseline. {ineligibleReason}");
                    }

                    publication = HybridCLRBuilder.GenerateAllAndCopy(
                        request.Context.Request,
                        request.Context.Request.Target,
                        configuration,
                        new HybridCLRStandardHotUpdateProcessor(),
                        expectation,
                        baselineEvidenceSource,
                        playerInvocationId,
                        request.Context.Version,
                        out baselinePublication);
                }

                IBuildDownstreamInputPublication ownedPublication = publication;
                request.Context.RegisterDeferredPublication(ownedPublication);
                publication = null;
                if (baselinePublication != null)
                {
                    IBuildDeferredPublication ownedBaselinePublication =
                        baselinePublication;
                    request.Context.RegisterDeferredPublication(
                        ownedBaselinePublication);
                    baselinePublication = null;
                }

                ownedPublication.ActivateForDownstream();
                VerifyOutputs(request.Context.Request, configuration);
            }
            finally
            {
                baselinePublication?.Dispose();
                publication?.Dispose();
            }
        }

        protected virtual void ValidateProvider(
            HotUpdateBuildRequest request,
            HybridCLRBuildConfiguration configuration,
            ICollection<string> errors)
        {
        }

        internal virtual BuildIncrementality ResolveEffectiveIncrementality(
            HotUpdateBuildRequest request,
            HybridCLRBuildConfiguration configuration)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            return request.Invocation.Incrementality;
        }

        internal virtual void ValidateIncrementalReleaseBaseline(
            HotUpdateBuildRequest request,
            HybridCLRBuildConfiguration configuration,
            HybridCLRReleaseBaselineExpectation expectation)
        {
            HybridCLRReleaseBaselineStore.ValidateAndResolve(expectation);
        }

        private void ValidateIncrementalReleaseBaselineWithEvidence(
            HotUpdateBuildRequest request,
            HybridCLRBuildConfiguration configuration,
            HybridCLRReleaseBaselineExpectation expectation)
        {
            try
            {
                ValidateIncrementalReleaseBaseline(
                    request,
                    configuration,
                    expectation);
            }
            catch (Exception exception)
            {
                RecordReleaseBaseline(
                    request.Context,
                    expectation,
                    ReleaseBaselineDecision.Rejected,
                    exception.Message);
                throw;
            }

            RecordReleaseBaseline(
                request.Context,
                expectation,
                ReleaseBaselineDecision.Reused,
                "Compatible release baseline resolved for incremental compilation.");
        }

        private static void ValidateCleanReleaseBaselineWithEvidence(
            BuildExecutionContext context,
            HybridCLRReleaseBaselineExpectation expectation)
        {
            try
            {
                HybridCLRReleaseBaselineStore.ValidateForReplacement(
                    expectation);
            }
            catch (Exception exception)
            {
                RecordReleaseBaseline(
                    context,
                    expectation,
                    ReleaseBaselineDecision.Rejected,
                    exception.Message);
                throw;
            }

            RecordReleaseBaseline(
                context,
                expectation,
                ReleaseBaselineDecision.Created,
                "Clean build publishes a new release baseline for its Player consumer.");
        }

        internal static HybridCLRReleaseBaseline ResolveReleaseBaselineWithEvidence(
            BuildExecutionContext context,
            HybridCLRReleaseBaselineExpectation expectation)
        {
            HybridCLRReleaseBaseline baseline;
            try
            {
                baseline = HybridCLRReleaseBaselineStore.ValidateAndResolve(
                    expectation);
            }
            catch (Exception exception)
            {
                RecordReleaseBaseline(
                    context,
                    expectation,
                    ReleaseBaselineDecision.Rejected,
                    exception.Message);
                throw;
            }

            RecordReleaseBaseline(
                context,
                expectation,
                ReleaseBaselineDecision.Reused,
                "Compatible release baseline resolved for incremental compilation.");
            return baseline;
        }

        private static void RecordReleaseBaseline(
            BuildExecutionContext context,
            HybridCLRReleaseBaselineExpectation expectation,
            string decision,
            string reason)
        {
            context.RecordReleaseBaselineEvidence(
                new ReleaseBaselineEvidence(
                    expectation.ReleaseKey,
                    expectation.CompatibilityHash,
                    decision,
                    reason));
        }

        internal virtual HybridCLRReleaseBaselineEvidenceSource
            CreateReleaseBaselineEvidenceSource(
                HotUpdateBuildRequest request,
                HybridCLRBuildConfiguration configuration)
        {
            return new HybridCLRReleaseBaselineStandardEvidenceSource();
        }

        private static HybridCLRReleaseBaselineExpectation
            CreateReleaseBaselineExpectation(
                BuildExecutionContext context,
                BuildStepInvocation invocation,
                HybridCLRBuildConfiguration configuration)
        {
            return HybridCLRReleaseBaselineStore.CreateExpectation(
                context,
                invocation,
                configuration);
        }

        protected HybridCLRBuildConfiguration RequireConfiguration(
            HotUpdateBuildRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (!(request.Configuration is HybridCLRBuildConfiguration configuration)
                || configuration.GetType() != ConfigurationType)
            {
                throw new InvalidOperationException(
                    $"Hot-update provider '{ProviderId}' requires a {ConfigurationType.Name} configuration asset.");
            }

            if (!string.Equals(
                    configuration.ProviderId,
                    ProviderId,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Hot-update configuration provider '{configuration.ProviderId}' does not match adapter '{ProviderId}'.");
            }

            return configuration;
        }

        private static void ValidateSingleHybridCLRInvocation(
            HotUpdateBuildRequest request,
            ICollection<string> errors)
        {
            IReadOnlyList<BuildStepInvocation> invocations =
                request.Context.Request.GetInvocationsByStepType(
                    BuildStepTypeIds.HotUpdate);
            var hybridInvocationIds = new List<string>();
            for (int index = 0; index < invocations.Count; index++)
            {
                if (invocations[index].Configuration is HybridCLRBuildConfiguration)
                {
                    hybridInvocationIds.Add(invocations[index].InvocationId);
                }
            }

            if (hybridInvocationIds.Count > 1)
            {
                errors.Add(
                    "HybridCLR editor generation APIs use process-global output and support one invocation per run. " +
                    $"Conflicting invocations: [{string.Join(", ", hybridInvocationIds)}].");
            }
        }

        internal static void VerifyOutputs(
            BuildRequest request,
            HybridCLRBuildConfiguration config)
        {
            var missing = new List<string>();
            IReadOnlyList<HybridCLRAssemblyOutputGroup> groups =
                config.GetActiveAssemblyOutputGroups(request);
            foreach (HybridCLRAssemblyOutputGroup group in groups)
            {
                string groupDirectory = ResolveProjectAssetPath(
                    request.ProjectRoot,
                    group.DllOutputDirectoryPath);
                foreach (string assemblyName in
                         group.ResolveAssemblies().AssemblyNames)
                {
                    string path = Path.Combine(
                        groupDirectory,
                        assemblyName + HybridCLRArtifactContracts.ManagedAssemblyArtifactSuffix);
                    if (!File.Exists(path))
                    {
                        missing.Add(path);
                    }
                }

                string listPath = Path.Combine(
                    groupDirectory,
                    HybridCLRArtifactContracts.HotUpdateManifestFileName);
                if (!File.Exists(listPath))
                {
                    missing.Add(listPath);
                }
            }

            string aotDirectory = ResolveProjectAssetPath(
                request.ProjectRoot,
                config.AOTDllOutputDirectoryPath);
            string aotListPath = Path.Combine(
                aotDirectory,
                HybridCLRArtifactContracts.AOTManifestFileName);
            if (!File.Exists(aotListPath))
            {
                missing.Add(aotListPath);
            }

            if (missing.Count > 0)
            {
                throw new BuildFailedException(
                    "HybridCLR output verification failed:\n" +
                    string.Join("\n", missing));
            }

            HybridCLRBuilder.ValidateActiveManagedOutputOwnership(
                request,
                config,
                request.ProjectRoot);
        }

        private static string ResolveProjectAssetPath(
            string projectRoot,
            string assetPath)
        {
            try
            {
                return BuildPathPolicy.ResolveGeneratedAssetsDirectory(
                    projectRoot,
                    assetPath);
            }
            catch (Exception exception)
            {
                throw new BuildFailedException(
                    $"HybridCLR output must be a safe project-relative Assets directory: '{assetPath}'. {exception.Message}");
            }
        }

        private static string ValidateGeneratedOutput(
            string projectRoot,
            string assetPath,
            string label,
            ICollection<string> errors)
        {
            if (string.IsNullOrWhiteSpace(assetPath))
            {
                return null;
            }

            try
            {
                return BuildPathPolicy.ResolveGeneratedAssetsDirectory(
                    projectRoot,
                    assetPath);
            }
            catch (Exception exception)
            {
                errors.Add($"{label} output is unsafe: {exception.Message}");
                return null;
            }
        }

        private static void EnsureDistinctGeneratedOutputs(
            IReadOnlyList<string> outputPaths,
            ICollection<string> errors)
        {
            for (int index = 0; index < outputPaths.Count; index++)
            {
                for (int otherIndex = index + 1; otherIndex < outputPaths.Count; otherIndex++)
                {
                    string left = outputPaths[index];
                    string right = outputPaths[otherIndex];
                    if (string.Equals(left, right, StringComparison.OrdinalIgnoreCase)
                        || IsPortableParent(left, right)
                        || IsPortableParent(right, left))
                    {
                        errors.Add(
                            $"HybridCLR output directories must be distinct and non-overlapping: '{left}' and '{right}'.");
                    }
                }
            }
        }

        private static bool IsPortableParent(string parent, string child)
        {
            string normalizedParent = parent
                .Replace('\\', '/')
                .TrimEnd('/')
                + "/";
            string normalizedChild = child.Replace('\\', '/');
            return normalizedChild.StartsWith(
                normalizedParent,
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
