using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Build.Pipeline.Editor
{
    [HotUpdateAdapterRegistration(
        HybridCLRObfuzProviderIds.ProviderId,
        typeof(HybridCLRObfuzBuildConfiguration))]
    public sealed class HybridCLRObfuzBuildAdapter : HybridCLRBuildAdapter
    {
        private bool incrementalCapabilityResolved;
        private bool incrementalFallbackLogged;
        private HybridCLRObfuzIncrementalCapability incrementalCapability;

        public override string ProviderId =>
            HybridCLRObfuzProviderIds.ProviderId;

        public override Type ConfigurationType =>
            typeof(HybridCLRObfuzBuildConfiguration);

        protected override void ValidateProvider(
            HotUpdateBuildRequest request,
            HybridCLRBuildConfiguration configuration,
            ICollection<string> errors)
        {
            base.ValidateProvider(request, configuration, errors);

            if (!ObfuzIntegrator.IsBaseObfuzAvailable()
                || !ObfuzIntegrator.IsHybridCLRObfuzAvailable())
            {
                errors.Add(
                    "The HybridCLR + Obfuz provider requires compatible HybridCLR, Obfuz, and Obfuz4HybridCLR packages.");
            }
            else if (!ObfuzIntegrator.VerifyEncryptionVMCompiled())
            {
                errors.Add(
                    "Obfuz Encryption VM is not compiled. Run provisioning before the build.");
            }
            else
            {
                try
                {
                    IReadOnlyList<string> missing =
                        ObfuzIntegrator.GetMissingObfuscationAssemblies(
                            configuration.GetActiveAssemblyNames(
                                request.Context.Request));
                    if (missing.Count > 0)
                    {
                        errors.Add(
                            "ObfuzSettings.AssemblySettings.assembliesToObfuscate is missing "
                            + $"configured hot-update assemblies: [{string.Join(", ", missing)}].");
                    }
                }
                catch (Exception exception)
                {
                    errors.Add(
                        "Failed to validate Obfuz assembly settings: "
                        + exception.Message);
                }
            }

        }

        internal override HybridCLRReleaseBaselineEvidenceSource
            CreateReleaseBaselineEvidenceSource(
                HotUpdateBuildRequest request,
                HybridCLRBuildConfiguration configuration)
        {
            return new HybridCLRObfuzReleaseBaselineEvidenceSource(
                request,
                configuration);
        }

        internal override BuildIncrementality ResolveEffectiveIncrementality(
            HotUpdateBuildRequest request,
            HybridCLRBuildConfiguration configuration)
        {
            if (request.Invocation.Incrementality
                == BuildIncrementality.Clean)
            {
                return BuildIncrementality.Clean;
            }

            HybridCLRObfuzIncrementalCapability capability =
                GetIncrementalCapability();
            if (!capability.IsSupported && !incrementalFallbackLogged)
            {
                Debug.LogWarning($"[Obfuz] {capability.Reason}");
                incrementalFallbackLogged = true;
            }

            return capability.IsSupported
                ? BuildIncrementality.Incremental
                : BuildIncrementality.Clean;
        }

        internal override void ValidateIncrementalReleaseBaseline(
            HotUpdateBuildRequest request,
            HybridCLRBuildConfiguration configuration,
            HybridCLRReleaseBaselineExpectation expectation)
        {
            var obfuzConfiguration = configuration
                as HybridCLRObfuzBuildConfiguration;
            if (obfuzConfiguration == null)
            {
                throw new InvalidOperationException(
                    "HybridCLR + Obfuz incremental validation requires " +
                    "HybridCLRObfuzBuildConfiguration.");
            }

            HybridCLRObfuzReleaseBaselineEvidenceSource source =
                CreateReleaseBaselineEvidenceSource(
                    request,
                    obfuzConfiguration)
                as HybridCLRObfuzReleaseBaselineEvidenceSource
                ?? throw new InvalidOperationException(
                    "HybridCLR + Obfuz baseline validation requires its " +
                    "provider evidence source.");
            HybridCLRObfuzReleaseBaselinePreflight.Resolve(
                request,
                obfuzConfiguration,
                source);
        }

        public override void Execute(HotUpdateBuildRequest request)
        {
            var configuration = RequireConfiguration(request)
                as HybridCLRObfuzBuildConfiguration
                ?? throw new InvalidOperationException(
                    "The HybridCLR + Obfuz provider requires " +
                    "HybridCLRObfuzBuildConfiguration.");
            HybridCLRObfuzReleaseBaselineEvidenceSource evidenceSource =
                CreateReleaseBaselineEvidenceSource(
                    request,
                    configuration)
                as HybridCLRObfuzReleaseBaselineEvidenceSource
                ?? throw new InvalidOperationException(
                    "The HybridCLR + Obfuz provider requires its " +
                    "provider evidence source.");
            HybridCLRObfuzIncrementalCapability capability =
                request.Invocation.Incrementality
                    == BuildIncrementality.Incremental
                    ? GetIncrementalCapability()
                    : HybridCLRObfuzIncrementalCapability.Supported();
            IHybridCLRObfuzHotUpdateStrategy strategy =
                HybridCLRObfuzHotUpdateStrategyFactory.Create(
                    request,
                    capability);
            Debug.Log(
                $"[Obfuz] Invocation '{request.Invocation.InvocationId}' " +
                $"selected {strategy.Kind} strategy.");

            HybridCLRObfuzBuildOutcome outcome = strategy.Execute(
                request,
                configuration,
                evidenceSource);
            IBuildDownstreamInputPublication publication =
                outcome.Publication;
            IBuildDeferredPublication baselinePublication =
                outcome.BaselinePublication;
            try
            {
                request.Context.RegisterDeferredPublication(publication);
                publication = null;
                if (baselinePublication != null)
                {
                    request.Context.RegisterDeferredPublication(
                        baselinePublication);
                    baselinePublication = null;
                }

                outcome.Publication.ActivateForDownstream();
                VerifyOutputs(
                    request.Context.Request,
                    configuration);
            }
            finally
            {
                baselinePublication?.Dispose();
                publication?.Dispose();
            }
        }

        private HybridCLRObfuzIncrementalCapability
            GetIncrementalCapability()
        {
            if (!incrementalCapabilityResolved)
            {
                incrementalCapability =
                    HybridCLRObfuzIncrementalSupport.Probe();
                incrementalCapabilityResolved = true;
            }

            return incrementalCapability;
        }
    }

    internal sealed class HybridCLRObfuzReleaseBaselineEvidenceSource :
        HybridCLRReleaseBaselineEvidenceSource
    {
        private readonly HotUpdateBuildRequest request;
        private readonly HybridCLRBuildConfiguration configuration;
        private readonly ObfuzBuildSettingsSnapshot buildSettings;

        internal HybridCLRObfuzReleaseBaselineEvidenceSource(
            HotUpdateBuildRequest request,
            HybridCLRBuildConfiguration configuration)
        {
            this.request = request
                ?? throw new ArgumentNullException(nameof(request));
            this.configuration = configuration
                ?? throw new ArgumentNullException(nameof(configuration));
            buildSettings = ObfuzIntegrator.CaptureBuildSettingsSnapshot();
        }

        internal override IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence>
            Capture()
        {
            return new[]
            {
                ObfuzReleaseBaselineEvidence.Capture(CreateInput())
            };
        }

        internal ObfuzReleaseBaselineEvidenceInput CreateInput()
        {
            ObfuzBuildPlanResolution resolution =
                ObfuzBuildPlanResolver.Resolve(request.Context);
            if (resolution.Errors.Count > 0)
            {
                throw new InvalidOperationException(
                    string.Join(Environment.NewLine, resolution.Errors));
            }

            ObfuzBuildPlan plan = resolution.Plan
                ?? throw new InvalidOperationException(
                    "Obfuz baseline evidence requires an effective Obfuz build plan.");
            if (!plan.HotUpdateObfuscationEnabled)
            {
                throw new InvalidOperationException(
                    "Obfuz baseline evidence requires HotUpdate obfuscation to be enabled.");
            }

            ObfuzSecretSettingsSnapshot secrets =
                ObfuzIntegrator.CaptureSecretSettingsSnapshot();
            string projectRoot = Path.GetFullPath(request.Context.Request.ProjectRoot);
            CapturePackageIdentity(
                "Obfuz.Settings.ObfuzSettings",
                out string obfuzVersion,
                out string obfuzIdentity);
            CapturePackageIdentity(
                "Obfuz4HybridCLR.PrebuildCommandExt",
                out string obfuz4HybridCLRVersion,
                out string obfuz4HybridCLRIdentity);

            var input = new ObfuzReleaseBaselineEvidenceInput
            {
                ProjectRoot = projectRoot,
                Policy = plan.Policy,
                PolicyIdentity = ResolveAssetIdentity(plan.Policy),
                ProvisioningProfileIdentity = ResolveAssetIdentity(
                    plan.Policy.ProvisioningProfile),
                HotUpdateObfuscationEnabled = plan.HotUpdateObfuscationEnabled,
                ObfuzPackageVersion = obfuzVersion,
                ObfuzPackageAssemblyIdentity = obfuzIdentity,
                Obfuz4HybridCLRVersion = obfuz4HybridCLRVersion,
                Obfuz4HybridCLRAssemblyIdentity = obfuz4HybridCLRIdentity,
                ActiveAssemblyIds = configuration.GetActiveAssemblyNames(
                    request.Context.Request),
                EncryptionVirtualMachinePath = ResolveProjectPath(
                    projectRoot,
                    secrets.CodeOutputPath,
                    "Obfuz Encryption VM"),
                StaticKeyPath = ResolveProjectPath(
                    projectRoot,
                    secrets.StaticSecretOutputPath,
                    "Obfuz static key"),
                DynamicKeyPath = string.IsNullOrWhiteSpace(
                    secrets.DynamicSecretOutputPath)
                    ? null
                    : ResolveProjectPath(
                        projectRoot,
                        secrets.DynamicSecretOutputPath,
                        "Obfuz dynamic key"),
                DynamicAssemblyIds = secrets.AssembliesUsingDynamicSecretKeys,
                MethodBridgePath = ResolveMethodBridgePath(),
                AOTGenericReferencesPath = ResolveAOTGenericReferencesPath(
                    projectRoot),
                ObfuzSettingsPath = Path.Combine(
                    projectRoot,
                    "ProjectSettings",
                    "Obfuz.asset"),
                Target = request.Context.Request.Target.ToString(),
                ScriptingBackend =
                    request.Context.Request.ScriptingBackend.ToString(),
                BuildSettings = buildSettings
            };
            return input;
        }

        private static void CapturePackageIdentity(
            string typeName,
            out string version,
            out string assemblyIdentity)
        {
            Type type = ReflectionCache.GetType(typeName)
                ?? throw new InvalidOperationException(
                    $"Required Obfuz package type is unavailable: '{typeName}'.");
            PackageInfo package = PackageInfo.FindForAssembly(type.Assembly);
            if (package == null || string.IsNullOrWhiteSpace(package.version))
            {
                throw new InvalidOperationException(
                    $"Obfuz package identity is unavailable for '{typeName}'.");
            }

            AssemblyName name = type.Assembly.GetName();
            version = package.version.Trim();
            assemblyIdentity = string.Join("|", new[]
            {
                package.name ?? string.Empty,
                version,
                name.Name ?? string.Empty,
                name.Version?.ToString() ?? string.Empty,
                type.Assembly.ManifestModule.ModuleVersionId.ToString("D")
            });
        }

        private static string ResolveProjectPath(
            string projectRoot,
            string configuredPath,
            string displayName)
        {
            if (string.IsNullOrWhiteSpace(configuredPath))
            {
                throw new InvalidOperationException(
                    $"{displayName} output path is empty.");
            }

            string normalized = configuredPath.Replace('\\', '/');
            BuildPathPolicy.ValidatePortableProjectRelativePath(
                normalized,
                displayName);
            return Path.Combine(
                projectRoot,
                normalized.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ResolveAssetIdentity(UnityEngine.Object asset)
        {
            if (asset == null)
            {
                return null;
            }

            string assetPath = AssetDatabase.GetAssetPath(asset)?.Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(assetPath))
            {
                return null;
            }

            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            return string.IsNullOrWhiteSpace(guid)
                ? assetPath
                : assetPath + "|" + guid;
        }

        internal static string ResolveMethodBridgePath()
        {
            Type settingsUtilType = HybridCLRPackageApi.SettingsUtil
                ?? throw new InvalidOperationException(
                    "HybridCLR SettingsUtil is unavailable.");
            PropertyInfo property = ReflectionCache.GetProperty(
                settingsUtilType,
                "GeneratedCppDir",
                BindingFlags.Public | BindingFlags.Static);
            string generatedCppDirectory = property?.GetValue(null) as string;
            if (string.IsNullOrWhiteSpace(generatedCppDirectory))
            {
                throw new InvalidOperationException(
                    "HybridCLR GeneratedCppDir is unavailable.");
            }

            return Path.Combine(generatedCppDirectory, "MethodBridge.inc");
        }

        internal static string ResolveAOTGenericReferencesPath(string projectRoot)
        {
            if (!HybridCLRPackageApi.TryGetSettingsInstance(
                    out object settingsInstance))
            {
                throw new InvalidOperationException(
                    "HybridCLR settings are unavailable.");
            }

            FieldInfo field = settingsInstance.GetType().GetField(
                "outputAOTGenericReferenceFile",
                BindingFlags.Public | BindingFlags.Instance);
            string configured = field?.GetValue(settingsInstance) as string;
            if (string.IsNullOrWhiteSpace(configured))
            {
                throw new InvalidOperationException(
                    "HybridCLR AOTGenericReferences output path is unavailable.");
            }

            string normalized = configured.Replace('\\', '/');
            string projectRelative = normalized.StartsWith(
                "Assets/",
                StringComparison.Ordinal)
                ? normalized
                : "Assets/" + normalized;
            BuildPathPolicy.ValidatePortableProjectRelativePath(
                projectRelative,
                "HybridCLR AOTGenericReferences");
            return Path.Combine(
                projectRoot,
                projectRelative.Replace('/', Path.DirectorySeparatorChar));
        }
    }

    internal sealed class ObfuzReleaseBaselineEvidenceInput
    {
        internal string ProjectRoot { get; set; }
        internal ObfuzBuildPolicy Policy { get; set; }
        internal string PolicyIdentity { get; set; }
        internal string ProvisioningProfileIdentity { get; set; }
        internal bool HotUpdateObfuscationEnabled { get; set; }
        internal string ObfuzPackageVersion { get; set; }
        internal string ObfuzPackageAssemblyIdentity { get; set; }
        internal string Obfuz4HybridCLRVersion { get; set; }
        internal string Obfuz4HybridCLRAssemblyIdentity { get; set; }
        internal IReadOnlyList<string> ActiveAssemblyIds { get; set; }
        internal string EncryptionVirtualMachinePath { get; set; }
        internal string StaticKeyPath { get; set; }
        internal string DynamicKeyPath { get; set; }
        internal IReadOnlyList<string> DynamicAssemblyIds { get; set; }
        internal string MethodBridgePath { get; set; }
        internal string AOTGenericReferencesPath { get; set; }
        internal string ObfuzSettingsPath { get; set; }
        internal string Target { get; set; }
        internal string ScriptingBackend { get; set; }
        internal ObfuzBuildSettingsSnapshot BuildSettings { get; set; }
    }

    internal static class ObfuzReleaseBaselineEvidence
    {
        internal const string ProviderId = "hybridclr-obfuz";
        internal const string PolicyKind = "policy";
        internal const string ObfuzPackageKind = "package-obfuz";
        internal const string Obfuz4HybridCLRPackageKind =
            "package-obfuz4hybridclr";
        internal const string ActiveAssemblyKind = "active-assembly";
        internal const string EncryptionVirtualMachineKind = "encryption-vm";
        internal const string StaticKeyKind = "static-key";
        internal const string DynamicKeyIdKind = "dynamic-key-id";
        internal const string DynamicKeyCompatibilityKind =
            "dynamic-key-compatibility";
        internal const string MethodBridgeKind = "method-bridge";
        internal const string AOTGenericReferencesKind =
            "aot-generic-references";
        internal const string ObfuscationConfigurationKind =
            "obfuscation-configuration";

        private const int ExpectedSecretKeyLength = 1024;
        private const int HashBufferSize = 128 * 1024;

        internal static HybridCLRReleaseBaselineProviderEvidence Capture(
            ObfuzReleaseBaselineEvidenceInput input)
        {
            ValidateInput(input);
            string projectRoot = Path.GetFullPath(input.ProjectRoot);
            string[] activeAssemblyIds = NormalizeIdentities(
                input.ActiveAssemblyIds,
                "active hot-update assembly");
            string[] dynamicAssemblyIds = NormalizeIdentities(
                input.DynamicAssemblyIds,
                "dynamic-key assembly");

            using (IncrementalHash digest = IncrementalHash.CreateHash(
                       HashAlgorithmName.SHA256))
            {
                byte[] buffer = new byte[HashBufferSize];
                var entries =
                    new List<HybridCLRReleaseBaselineEvidenceEntry>(
                        activeAssemblyIds.Length + 11);
                AppendStableEntries(
                    entries,
                    input,
                    projectRoot,
                    digest,
                    buffer,
                    activeAssemblyIds,
                    dynamicAssemblyIds);
                CaptureFile(
                    projectRoot,
                    input.MethodBridgePath,
                    "HybridCLR MethodBridge",
                    digest,
                    buffer,
                    out string methodBridgePath,
                    out long methodBridgeLength,
                    out string methodBridgeFingerprint);
                AddFileEntry(
                    entries,
                    MethodBridgeKind,
                    methodBridgePath,
                    methodBridgeLength,
                    methodBridgeFingerprint);
                CaptureFile(
                    projectRoot,
                    input.AOTGenericReferencesPath,
                    "HybridCLR AOTGenericReferences",
                    digest,
                    buffer,
                    out string aotReferencesPath,
                    out long aotReferencesLength,
                    out string aotReferencesFingerprint);
                AddFileEntry(
                    entries,
                    AOTGenericReferencesKind,
                    aotReferencesPath,
                    aotReferencesLength,
                    aotReferencesFingerprint);
                return HybridCLRReleaseBaselineStore.CreateProviderEvidence(
                    ProviderId,
                    CreateRequiredEvidenceKinds(),
                    entries);
            }
        }

        internal static void ValidateIncrementalInputs(
            IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> evidence,
            ObfuzReleaseBaselineEvidenceInput input)
        {
            ValidateInput(input);
            HybridCLRReleaseBaselineProviderEvidence obfuz =
                RequireObfuzProviderEvidence(evidence);
            RequireRequiredEvidenceKinds(obfuz);
            string projectRoot = Path.GetFullPath(input.ProjectRoot);
            string[] activeAssemblyIds = NormalizeIdentities(
                input.ActiveAssemblyIds,
                "active hot-update assembly");
            string[] dynamicAssemblyIds = NormalizeIdentities(
                input.DynamicAssemblyIds,
                "dynamic-key assembly");
            using (IncrementalHash digest = IncrementalHash.CreateHash(
                       HashAlgorithmName.SHA256))
            {
                byte[] buffer = new byte[HashBufferSize];
                var current =
                    new List<HybridCLRReleaseBaselineEvidenceEntry>(
                        activeAssemblyIds.Length + 8);
                AppendStableEntries(
                    current,
                    input,
                    projectRoot,
                    digest,
                    buffer,
                    activeAssemblyIds,
                    dynamicAssemblyIds);
                for (int index = 0; index < current.Count; index++)
                {
                    HybridCLRReleaseBaselineEvidenceEntry entry =
                        current[index];
                    HybridCLRReleaseBaselineEvidenceEntry expected =
                        RequireEvidenceEntry(
                            obfuz,
                            entry.kind,
                            entry.identity);
                    if (expected.byteLength != entry.byteLength
                        || !string.Equals(
                            expected.sha256,
                            entry.sha256,
                            StringComparison.Ordinal))
                    {
                        throw new InvalidDataException(
                            $"Obfuz incremental baseline input " +
                            $"'{entry.kind}:{entry.identity}' changed. " +
                            "Full Player rebuild required.");
                    }
                }

                RequireEvidenceEntry(
                    obfuz,
                    MethodBridgeKind,
                    null);
                RequireEvidenceEntry(
                    obfuz,
                    AOTGenericReferencesKind,
                    null);
            }
        }

        internal static void ValidateIncrementalCompatibilityFingerprints(
            IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> evidence,
            string projectRoot,
            string methodBridgePath,
            string aotGenericReferencesPath)
        {
            HybridCLRReleaseBaselineProviderEvidence obfuz =
                RequireObfuzProviderEvidence(evidence);
            string normalizedProjectRoot = Path.GetFullPath(projectRoot);
            ValidateGeneratedFingerprint(
                obfuz,
                normalizedProjectRoot,
                MethodBridgeKind,
                methodBridgePath,
                "HybridCLR MethodBridge");
            ValidateGeneratedFingerprint(
                obfuz,
                normalizedProjectRoot,
                AOTGenericReferencesKind,
                aotGenericReferencesPath,
                "HybridCLR AOTGenericReferences");
        }

        private static void AppendStableEntries(
            ICollection<HybridCLRReleaseBaselineEvidenceEntry> entries,
            ObfuzReleaseBaselineEvidenceInput input,
            string projectRoot,
            IncrementalHash digest,
            byte[] buffer,
            IReadOnlyList<string> activeAssemblyIds,
            IReadOnlyList<string> dynamicAssemblyIds)
        {
            string policyIdentity = string.IsNullOrWhiteSpace(
                input.PolicyIdentity)
                ? input.Policy.PolicyId
                : input.PolicyIdentity.Trim();
            string policyHash = ComputePolicyHash(
                input.Policy,
                policyIdentity,
                input.ProvisioningProfileIdentity);
            CaptureFile(
                projectRoot,
                input.EncryptionVirtualMachinePath,
                "Obfuz Encryption VM",
                digest,
                buffer,
                out string encryptionPath,
                out long encryptionLength,
                out string encryptionFingerprint);
            CaptureFile(
                projectRoot,
                input.StaticKeyPath,
                "Obfuz static key",
                digest,
                buffer,
                out string staticPath,
                out long staticLength,
                out string staticFingerprint);
            if (staticLength != ExpectedSecretKeyLength)
            {
                throw new InvalidDataException(
                    $"Obfuz static key must contain exactly {ExpectedSecretKeyLength} bytes.");
            }

            CreateDynamicKeyEvidence(
                projectRoot,
                input.DynamicKeyPath,
                input.Target,
                input.ScriptingBackend,
                dynamicAssemblyIds,
                digest,
                buffer,
                out string dynamicKeyId,
                out string dynamicKeyCompatibility);
            CaptureFile(
                projectRoot,
                input.ObfuzSettingsPath,
                "Obfuz settings",
                digest,
                buffer,
                out _,
                out _,
                out string settingsFingerprint);
            string obfuscationConfigurationFingerprint =
                ComputeObfuscationConfigurationFingerprint(
                    policyHash,
                    settingsFingerprint,
                    input.BuildSettings);
            AddDerivedEntry(
                entries,
                PolicyKind,
                policyIdentity,
                policyHash);
            AddDerivedEntry(
                entries,
                ObfuzPackageKind,
                input.ObfuzPackageVersion,
                HybridCLRReleaseBaselineStore.ComputeTextSha256(
                    input.ObfuzPackageAssemblyIdentity));
            AddDerivedEntry(
                entries,
                Obfuz4HybridCLRPackageKind,
                input.Obfuz4HybridCLRVersion,
                HybridCLRReleaseBaselineStore.ComputeTextSha256(
                    input.Obfuz4HybridCLRAssemblyIdentity));
            for (int index = 0; index < activeAssemblyIds.Count; index++)
            {
                AddDerivedEntry(
                    entries,
                    ActiveAssemblyKind,
                    activeAssemblyIds[index],
                    HybridCLRReleaseBaselineStore.ComputeTextSha256(
                        "active-assembly\n" + activeAssemblyIds[index]));
            }

            AddFileEntry(
                entries,
                EncryptionVirtualMachineKind,
                encryptionPath,
                encryptionLength,
                encryptionFingerprint);
            AddFileEntry(
                entries,
                StaticKeyKind,
                staticPath,
                staticLength,
                staticFingerprint);
            AddDerivedEntry(
                entries,
                DynamicKeyIdKind,
                dynamicKeyId,
                HybridCLRReleaseBaselineStore.ComputeTextSha256(
                    "dynamic-key-id\n" + dynamicKeyId));
            AddDerivedEntry(
                entries,
                DynamicKeyCompatibilityKind,
                "effective",
                HybridCLRReleaseBaselineStore.ComputeTextSha256(
                    "dynamic-key-compatibility\n" +
                    dynamicKeyCompatibility));
            AddDerivedEntry(
                entries,
                ObfuscationConfigurationKind,
                "effective",
                obfuscationConfigurationFingerprint);
        }

        private static void ValidateInput(
            ObfuzReleaseBaselineEvidenceInput input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (input.Policy == null)
            {
                throw new ArgumentException(
                    "An Obfuz policy is required for baseline evidence.",
                    nameof(input));
            }

            if (!input.HotUpdateObfuscationEnabled)
            {
                throw new ArgumentException(
                    "HotUpdate obfuscation must be enabled for Obfuz baseline evidence.",
                    nameof(input));
            }

            if (input.BuildSettings == null)
            {
                throw new ArgumentException(
                    "Obfuz build settings are required for baseline evidence.",
                    nameof(input));
            }
        }

        private static HybridCLRReleaseBaselineProviderEvidence
            RequireObfuzProviderEvidence(
                IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> evidence)
        {
            if (evidence == null)
            {
                throw new ArgumentNullException(nameof(evidence));
            }

            HybridCLRReleaseBaselineProviderEvidence selected = null;
            for (int index = 0; index < evidence.Count; index++)
            {
                HybridCLRReleaseBaselineProviderEvidence candidate =
                    evidence[index];
                HybridCLRReleaseBaselineStore.ValidateProviderEvidence(
                    candidate);
                if (!string.Equals(
                        candidate.providerId,
                        ProviderId,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                if (selected != null)
                {
                    throw new InvalidDataException(
                        "HybridCLR release baseline contains duplicate Obfuz provider evidence.");
                }

                selected = candidate;
            }

            return selected
                ?? throw new InvalidDataException(
                    "HybridCLR release baseline has no Obfuz provider evidence.");
        }

        private static void RequireRequiredEvidenceKinds(
            HybridCLRReleaseBaselineProviderEvidence evidence)
        {
            string[] required = CreateRequiredEvidenceKinds();
            for (int requiredIndex = 0;
                 requiredIndex < required.Length;
                 requiredIndex++)
            {
                bool found = false;
                for (int evidenceIndex = 0;
                     evidenceIndex < evidence.requiredKinds.Length;
                     evidenceIndex++)
                {
                    if (string.Equals(
                            evidence.requiredKinds[evidenceIndex],
                            required[requiredIndex],
                            StringComparison.Ordinal))
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    throw new InvalidDataException(
                        $"Obfuz baseline evidence does not require " +
                        $"'{required[requiredIndex]}'. Full Player rebuild required.");
                }
            }
        }

        private static HybridCLRReleaseBaselineEvidenceEntry
            RequireEvidenceEntry(
                HybridCLRReleaseBaselineProviderEvidence evidence,
                string kind,
                string identity)
        {
            HybridCLRReleaseBaselineEvidenceEntry selected = null;
            for (int index = 0; index < evidence.entries.Length; index++)
            {
                HybridCLRReleaseBaselineEvidenceEntry candidate =
                    evidence.entries[index];
                if (!string.Equals(
                        candidate.kind,
                        kind,
                        StringComparison.Ordinal)
                    || (identity != null
                        && !string.Equals(
                            candidate.identity,
                            identity,
                            StringComparison.Ordinal)))
                {
                    continue;
                }

                if (selected != null)
                {
                    throw new InvalidDataException(
                        $"Obfuz baseline evidence contains more than one " +
                        $"'{kind}' entry for identity '{identity ?? "*"}'.");
                }

                selected = candidate;
            }

            return selected
                ?? throw new InvalidDataException(
                    identity == null
                        ? $"Obfuz baseline evidence is missing required kind '{kind}'. Full Player rebuild required."
                        : $"Obfuz baseline evidence is missing '{kind}:{identity}'. Full Player rebuild required.");
        }

        private static void ValidateGeneratedFingerprint(
            HybridCLRReleaseBaselineProviderEvidence evidence,
            string projectRoot,
            string kind,
            string path,
            string displayName)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new FileNotFoundException(
                    $"{displayName} output path is empty.");
            }

            string fullPath = Path.GetFullPath(path);
            string readable = BuildPathPolicy.EnsureSafeReadableFile(
                projectRoot,
                fullPath);
            HybridCLRReleaseBaselineStore.RejectReparsePoint(
                readable,
                displayName);
            var info = new FileInfo(readable);
            if (info.Length <= 0
                || info.Length
                > HybridCLRReleaseBaselineStore.MaximumProviderEvidenceArtifactBytes)
            {
                throw new InvalidDataException(
                    $"{displayName} is outside the allowed baseline evidence size range.");
            }

            string identity = ToProjectRelativePath(
                projectRoot,
                readable,
                displayName);
            HybridCLRReleaseBaselineEvidenceEntry expected =
                RequireEvidenceEntry(evidence, kind, identity);
            string sha256 =
                HybridCLRReleaseBaselineStore.ComputeFileSha256(readable);
            if (expected.byteLength != info.Length
                || !string.Equals(
                    expected.sha256,
                    sha256,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"Obfuz incremental compatibility fingerprint changed for " +
                    $"'{displayName}' ({identity}). " +
                    $"Expected byteLength={expected.byteLength}, sha256={expected.sha256}; " +
                    $"actual byteLength={info.Length}, sha256={sha256}. " +
                    "Full Player rebuild required.");
            }
        }

        internal static void Validate(
            HybridCLRReleaseBaselineProviderEvidence evidence,
            IReadOnlyList<string> expectedActiveAssemblyIds)
        {
            HybridCLRReleaseBaselineStore.ValidateProviderEvidence(evidence);
            if (!string.Equals(
                    evidence.providerId,
                    ProviderId,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"Expected Obfuz baseline evidence, found '{evidence.providerId}'.");
            }

            string[] expected = NormalizeIdentities(
                expectedActiveAssemblyIds,
                "active hot-update assembly");
            var active = new List<string>(expected.Length);
            for (int index = 0; index < evidence.entries.Length; index++)
            {
                HybridCLRReleaseBaselineEvidenceEntry entry =
                    evidence.entries[index];
                if (string.Equals(
                        entry.kind,
                        ActiveAssemblyKind,
                        StringComparison.Ordinal))
                {
                    active.Add(entry.identity);
                }
            }

            if (active.Count != expected.Length)
            {
                throw new InvalidDataException(
                    "Obfuz baseline active assembly inventory has an unexpected count.");
            }

            for (int index = 0; index < expected.Length; index++)
            {
                if (!string.Equals(
                        active[index],
                        expected[index],
                        StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        "Obfuz baseline active assembly inventory does not match the current configuration.");
                }
            }
        }

        private static void CreateDynamicKeyEvidence(
            string projectRoot,
            string dynamicKeyPath,
            string target,
            string scriptingBackend,
            IReadOnlyList<string> dynamicAssemblyIds,
            IncrementalHash digest,
            byte[] buffer,
            out string dynamicKeyId,
            out string dynamicKeyCompatibility)
        {
            if (dynamicAssemblyIds.Count == 0)
            {
                dynamicKeyId = "none";
                dynamicKeyCompatibility = "none";
                return;
            }

            CaptureFile(
                projectRoot,
                dynamicKeyPath,
                "Obfuz dynamic key",
                digest,
                buffer,
                out _,
                out long dynamicLength,
                out string dynamicFingerprint);
            if (dynamicLength != ExpectedSecretKeyLength)
            {
                throw new InvalidDataException(
                    $"Obfuz dynamic key must contain exactly {ExpectedSecretKeyLength} bytes.");
            }

            dynamicKeyId = dynamicFingerprint;
            var builder = new StringBuilder(512);
            Append(builder, "obfuz-dynamic-key-v1");
            Append(builder, target);
            Append(builder, scriptingBackend);
            Append(builder, dynamicFingerprint);
            for (int index = 0; index < dynamicAssemblyIds.Count; index++)
            {
                Append(builder, dynamicAssemblyIds[index]);
            }

            dynamicKeyCompatibility =
                HybridCLRReleaseBaselineStore.ComputeTextSha256(
                    builder.ToString());
        }

        private static string ComputePolicyHash(
            ObfuzBuildPolicy policy,
            string policyIdentity,
            string provisioningProfileIdentity)
        {
            var builder = new StringBuilder(512);
            Append(builder, "obfuz-policy-v1");
            Append(builder, policyIdentity);
            Append(builder, policy.PolicyId);
            Append(builder, policy.EnablePlayerObfuscation.ToString());
            Append(builder, policy.HotUpdatePolicy.ToString());
            Append(builder, policy.PassPreset.ToString());
            Append(builder, policy.EligibleForRelease.ToString());
            Append(builder, policy.AllowReleaseWithoutObfuscation.ToString());
            ObfuzProvisioningProfile profile = policy.ProvisioningProfile;
            Append(builder, profile?.ProfileId);
            Append(
                builder,
                string.IsNullOrWhiteSpace(provisioningProfileIdentity)
                    ? profile?.ProfileId
                    : provisioningProfileIdentity);
            Append(builder, profile?.ActivationEnvironmentVariable);
            Append(builder, profile?.ActivationValue);
            Append(builder, profile?.StaticSecretEnvironmentVariable);
            Append(builder, profile?.DynamicSecretEnvironmentVariable);
            Append(
                builder,
                profile == null
                    ? "no-profile"
                    : profile.RequireDynamicSecret.ToString());
            return HybridCLRReleaseBaselineStore.ComputeTextSha256(
                builder.ToString());
        }

        private static string ComputeObfuscationConfigurationFingerprint(
            string policyHash,
            string settingsFingerprint,
            ObfuzBuildSettingsSnapshot settings)
        {
            var builder = new StringBuilder(512);
            Append(builder, "obfuz-obfuscation-configuration-v1");
            Append(builder, policyHash);
            Append(builder, settingsFingerprint);
            Append(builder, settings.BuildPipelineEnabled.ToString());
            Append(
                builder,
                settings.EnabledPasses.ToString(CultureInfo.InvariantCulture));
            Append(
                builder,
                settings.ConstEncryptionLevel.ToString(
                    CultureInfo.InvariantCulture));
            Append(
                builder,
                settings.FieldEncryptionLevel.ToString(
                    CultureInfo.InvariantCulture));
            Append(
                builder,
                settings.CallProxyMode.ToString(CultureInfo.InvariantCulture));
            Append(
                builder,
                settings.CallObfuscationLevel.ToString(
                    CultureInfo.InvariantCulture));
            Append(builder, settings.ObfuscateMscorlibCalls.ToString());
            Append(
                builder,
                settings.ControlFlowMinimumInstructionCount.ToString(
                    CultureInfo.InvariantCulture));
            return HybridCLRReleaseBaselineStore.ComputeTextSha256(
                builder.ToString());
        }

        private static void CaptureFile(
            string projectRoot,
            string path,
            string displayName,
            IncrementalHash digest,
            byte[] buffer,
            out string projectRelativePath,
            out long byteLength,
            out string sha256)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new FileNotFoundException(
                    $"{displayName} output path is empty.");
            }

            string fullPath = Path.GetFullPath(path);
            string readable = BuildPathPolicy.EnsureSafeReadableFile(
                projectRoot,
                fullPath);
            HybridCLRReleaseBaselineStore.RejectReparsePoint(
                readable,
                displayName);
            var info = new FileInfo(readable);
            if (info.Length <= 0
                || info.Length
                > HybridCLRReleaseBaselineStore.MaximumProviderEvidenceArtifactBytes)
            {
                throw new InvalidDataException(
                    $"{displayName} is outside the allowed baseline evidence size range.");
            }

            using (var stream = new FileStream(
                       readable,
                       FileMode.Open,
                       FileAccess.Read,
                       FileShare.Read,
                       buffer.Length,
                       FileOptions.SequentialScan))
            {
                int count;
                while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    digest.AppendData(buffer, 0, count);
                }
            }

            byteLength = info.Length;
            sha256 = ToHex(digest.GetHashAndReset());
            projectRelativePath = ToProjectRelativePath(
                projectRoot,
                readable,
                displayName);
        }

        private static string ToProjectRelativePath(
            string projectRoot,
            string path,
            string displayName)
        {
            string relative = Path.GetRelativePath(
                projectRoot,
                path).Replace('\\', '/');
            BuildPathPolicy.ValidatePortableProjectRelativePath(
                relative,
                displayName);
            return relative;
        }

        private static string[] NormalizeIdentities(
            IReadOnlyList<string> values,
            string displayName)
        {
            if (values == null || values.Count == 0)
            {
                return Array.Empty<string>();
            }

            var normalized = new List<string>(values.Count);
            for (int index = 0; index < values.Count; index++)
            {
                string value = values[index]?.Trim();
                if (string.IsNullOrEmpty(value))
                {
                    throw new ArgumentException(
                        $"{displayName} inventory contains an empty identity.");
                }

                normalized.Add(value);
            }

            normalized.Sort(StringComparer.Ordinal);
            for (int index = 1; index < normalized.Count; index++)
            {
                if (string.Equals(
                        normalized[index - 1],
                        normalized[index],
                        StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        $"{displayName} inventory contains duplicate identity '{normalized[index]}'.");
                }
            }

            return normalized.ToArray();
        }

        private static string[] CreateRequiredEvidenceKinds()
        {
            return new[]
            {
                PolicyKind,
                ObfuzPackageKind,
                Obfuz4HybridCLRPackageKind,
                ActiveAssemblyKind,
                EncryptionVirtualMachineKind,
                StaticKeyKind,
                DynamicKeyIdKind,
                DynamicKeyCompatibilityKind,
                MethodBridgeKind,
                AOTGenericReferencesKind,
                ObfuscationConfigurationKind
            };
        }

        private static void AddDerivedEntry(
            ICollection<HybridCLRReleaseBaselineEvidenceEntry> entries,
            string kind,
            string identity,
            string sha256)
        {
            entries.Add(new HybridCLRReleaseBaselineEvidenceEntry
            {
                kind = kind,
                identity = identity,
                byteLength = 0,
                sha256 = sha256
            });
        }

        private static void AddFileEntry(
            ICollection<HybridCLRReleaseBaselineEvidenceEntry> entries,
            string kind,
            string identity,
            long byteLength,
            string sha256)
        {
            entries.Add(new HybridCLRReleaseBaselineEvidenceEntry
            {
                kind = kind,
                identity = identity,
                byteLength = byteLength,
                sha256 = sha256
            });
        }

        private static void Append(StringBuilder builder, string value)
        {
            string normalized = value ?? string.Empty;
            builder.Append(normalized.Length.ToString(
                CultureInfo.InvariantCulture));
            builder.Append(':');
            builder.Append(normalized);
            builder.Append('\n');
        }

        private static string ToHex(byte[] bytes)
        {
            var builder = new StringBuilder(bytes.Length * 2);
            for (int index = 0; index < bytes.Length; index++)
            {
                builder.Append(bytes[index].ToString(
                    "x2",
                    CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }
    }
}
