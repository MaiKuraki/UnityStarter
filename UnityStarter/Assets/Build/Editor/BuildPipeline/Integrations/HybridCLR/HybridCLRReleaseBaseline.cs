using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Build.Pipeline.Editor
{
    [Serializable]
    internal sealed class HybridCLRReleaseBaselineEvidenceEntry
    {
        public string kind;
        public string identity;
        public long byteLength;
        public string sha256;
    }

    [Serializable]
    internal sealed class HybridCLRReleaseBaselineProviderEvidence
    {
        public string providerId;
        public string[] requiredKinds;
        public HybridCLRReleaseBaselineEvidenceEntry[] entries;
        public string checksum;
    }

    internal abstract class HybridCLRReleaseBaselineEvidenceSource
    {
        internal abstract IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> Capture();
    }

    internal sealed class HybridCLRReleaseBaselineStandardEvidenceSource :
        HybridCLRReleaseBaselineEvidenceSource
    {
        internal override IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> Capture()
        {
            return Array.Empty<HybridCLRReleaseBaselineProviderEvidence>();
        }
    }

    internal sealed class HybridCLRReleaseBaselineExpectation
    {
        internal HybridCLRReleaseBaselineExpectation(
            string projectRoot,
            string buildRoot,
            string finalDirectory,
            string releaseKey,
            string applicationIdentifier,
            string applicationVersion,
            string hotUpdateInvocationId,
            string buildTarget,
            string namedBuildTarget,
            string scriptingBackend,
            string unityVersion,
            string hybridCLRPackageIdentity,
            string providerId,
            IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> providerEvidence,
            string authoringConfigurationHash,
            string hybridCLRSettingsHash,
            string playerConfigurationHash,
            string compatibilityHash,
            IReadOnlyList<string> assemblyDefinitions)
        {
            ProjectRoot = Path.GetFullPath(projectRoot);
            BuildRoot = Path.GetFullPath(buildRoot);
            FinalDirectory = Path.GetFullPath(finalDirectory);
            ReleaseKey = RequireValue(releaseKey, nameof(releaseKey));
            ApplicationIdentifier = RequireValue(
                applicationIdentifier,
                nameof(applicationIdentifier));
            ApplicationVersion = RequireValue(applicationVersion, nameof(applicationVersion));
            HotUpdateInvocationId = RequireValue(
                hotUpdateInvocationId,
                nameof(hotUpdateInvocationId));
            BuildTarget = RequireValue(buildTarget, nameof(buildTarget));
            NamedBuildTarget = RequireValue(namedBuildTarget, nameof(namedBuildTarget));
            ScriptingBackend = RequireValue(scriptingBackend, nameof(scriptingBackend));
            UnityVersion = RequireValue(unityVersion, nameof(unityVersion));
            HybridCLRPackageIdentity = RequireValue(
                hybridCLRPackageIdentity,
                nameof(hybridCLRPackageIdentity));
            ProviderId = RequireValue(providerId, nameof(providerId));
            ProviderEvidence = (providerEvidence
                    ?? throw new ArgumentNullException(nameof(providerEvidence)))
                .ToArray();
            AuthoringConfigurationHash = HybridCLRReleaseBaselineStore.RequireSha256(
                authoringConfigurationHash,
                nameof(authoringConfigurationHash));
            HybridCLRSettingsHash = HybridCLRReleaseBaselineStore.RequireSha256(
                hybridCLRSettingsHash,
                nameof(hybridCLRSettingsHash));
            PlayerConfigurationHash = HybridCLRReleaseBaselineStore.RequireSha256(
                playerConfigurationHash,
                nameof(playerConfigurationHash));
            CompatibilityHash = HybridCLRReleaseBaselineStore.RequireSha256(
                compatibilityHash,
                nameof(compatibilityHash));
            HotUpdateAssemblies = (assemblyDefinitions
                    ?? throw new ArgumentNullException(nameof(assemblyDefinitions)))
                .ToArray();
            if (HotUpdateAssemblies.Count == 0)
            {
                throw new ArgumentException(
                    "At least one hot-update assembly is required for a release baseline.",
                    nameof(assemblyDefinitions));
            }
        }

        internal string ProjectRoot { get; }
        internal string BuildRoot { get; }
        internal string FinalDirectory { get; }
        internal string ReleaseKey { get; }
        internal string ApplicationIdentifier { get; }
        internal string ApplicationVersion { get; }
        internal string HotUpdateInvocationId { get; }
        internal string BuildTarget { get; }
        internal string NamedBuildTarget { get; }
        internal string ScriptingBackend { get; }
        internal string UnityVersion { get; }
        internal string HybridCLRPackageIdentity { get; }
        internal string ProviderId { get; }
        internal IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> ProviderEvidence { get; }
        internal string AuthoringConfigurationHash { get; }
        internal string HybridCLRSettingsHash { get; }
        internal string PlayerConfigurationHash { get; }
        internal string CompatibilityHash { get; }
        internal IReadOnlyList<string> HotUpdateAssemblies { get; }

        internal HybridCLRReleaseBaselineExpectation WithProviderEvidence(
            IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> providerEvidence)
        {
            return new HybridCLRReleaseBaselineExpectation(
                ProjectRoot,
                BuildRoot,
                FinalDirectory,
                ReleaseKey,
                ApplicationIdentifier,
                ApplicationVersion,
                HotUpdateInvocationId,
                BuildTarget,
                NamedBuildTarget,
                ScriptingBackend,
                UnityVersion,
                HybridCLRPackageIdentity,
                ProviderId,
                providerEvidence,
                AuthoringConfigurationHash,
                HybridCLRSettingsHash,
                PlayerConfigurationHash,
                CompatibilityHash,
                HotUpdateAssemblies);
        }

        private static string RequireValue(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "HybridCLR release-baseline identity values are required.",
                    parameterName);
            }

            return value.Trim();
        }
    }

    internal sealed class HybridCLRReleaseBaseline
    {
        internal HybridCLRReleaseBaseline(
            string directory,
            string aotDirectory,
            string symbolMappingPath,
            long symbolMappingByteLength,
            string symbolMappingSha256,
            string manifestHash,
            IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> providerEvidence)
        {
            Directory = directory;
            AOTDirectory = aotDirectory;
            SymbolMappingPath = symbolMappingPath;
            SymbolMappingByteLength = symbolMappingByteLength;
            SymbolMappingSha256 = symbolMappingSha256;
            ManifestHash = manifestHash;
            ProviderEvidence = (providerEvidence
                    ?? throw new ArgumentNullException(nameof(providerEvidence)))
                .ToArray();
        }

        internal string Directory { get; }
        internal string AOTDirectory { get; }
        internal string SymbolMappingPath { get; }
        internal long SymbolMappingByteLength { get; }
        internal string SymbolMappingSha256 { get; }
        internal string ManifestHash { get; }
        internal IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> ProviderEvidence { get; }
    }

    internal static class HybridCLRReleaseBaselineEligibility
    {
        internal static bool TryGetExplicitReleasePlayerConsumer(
            BuildExecutionContext context,
            BuildStepInvocation hotUpdateInvocation,
            out string playerInvocationId,
            out string reason)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (hotUpdateInvocation == null)
            {
                throw new ArgumentNullException(nameof(hotUpdateInvocation));
            }

            playerInvocationId = string.Empty;
            if (!context.Request.CanPublishReleaseBaseline)
            {
                reason = "Only qualified Release builds publish a HybridCLR release baseline. " +
                         "Development and Local Release Preview builds never publish one.";
                return false;
            }

            for (int planIndex = 0; planIndex < context.Plan.Count; planIndex++)
            {
                CompiledBuildStep candidate = context.Plan[planIndex];
                if (!candidate.IsApplicable
                    || !string.Equals(
                        candidate.Invocation.StepTypeId,
                        BuildStepTypeIds.Player,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                for (int dependencyIndex = 0;
                     dependencyIndex < candidate.Invocation.Dependencies.Count;
                     dependencyIndex++)
                {
                    BuildInvocationDependency dependency =
                        candidate.Invocation.Dependencies[dependencyIndex];
                    if (dependency != null
                        && string.Equals(
                            dependency.InvocationId,
                            hotUpdateInvocation.InvocationId,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrEmpty(playerInvocationId))
                        {
                            throw new InvalidOperationException(
                                $"More than one Player invocation directly consumes hot-update invocation " +
                                $"'{hotUpdateInvocation.InvocationId}'. A release baseline requires one unambiguous Player owner.");
                        }

                        playerInvocationId = candidate.Invocation.InvocationId;
                    }
                }
            }

            if (string.IsNullOrEmpty(playerInvocationId))
            {
                reason =
                    "No selected Player invocation directly depends on this hot-update invocation. " +
                    "Transitive consumption and hot-update-only recipes cannot publish a release baseline.";
                return false;
            }

            reason = string.Empty;
            return true;
        }
    }

    internal static class HybridCLRReleaseBaselineStore
    {
        [Serializable]
        internal sealed class Manifest
        {
            public string documentType;
            public string releaseKey;
            public string applicationIdentifier;
            public string applicationVersion;
            public string hotUpdateInvocationId;
            public string playerInvocationId;
            public string buildTarget;
            public string namedBuildTarget;
            public string scriptingBackend;
            public string buildConfiguration;
            public string unityVersion;
            public string hybridCLRPackageIdentity;
            public string providerId;
            public HybridCLRReleaseBaselineProviderEvidence[] providerEvidence;
            public string authoringConfigurationHash;
            public string hybridCLRSettingsHash;
            public string playerConfigurationHash;
            public string compatibilityHash;
            public string[] assemblyDefinitions;
            public AOTAssembly[] aotAssemblies;
            public long symbolMappingByteLength;
            public string symbolMappingSha256;
            public string createdUtc;
            public long sourceBuildNumber;
            public string sourceProvider;
            public string sourceRevision;
            public string sourceBranch;
            public string manifestChecksum;
        }

        [Serializable]
        internal sealed class AOTAssembly
        {
            public string fileName;
            public long byteLength;
            public string sha256;
        }

        internal const string DocumentType = "hybridclr-release-baseline";
        internal const string ManifestFileName = "baseline.json";
        internal const string AOTDirectoryName = "AOT";
        internal const string SymbolMappingFileName = "obfuz-symbol-mapping.xml";
        internal const long MaximumSymbolMappingBytes = 64L * 1024L * 1024L;
        internal const string BaselineRootRelativePath =
            ".buildpipeline/baselines/hybridclr";
        internal const int MaximumAOTAssemblyCount = 4096;
        internal const int MaximumProviderEvidenceCount = 4;
        internal const int MaximumProviderEvidenceEntryCount =
            MaximumAOTAssemblyCount + 16;
        internal const int MaximumProviderEvidenceStringLength = 256;
        internal const long MaximumProviderEvidenceArtifactBytes =
            256L * 1024L * 1024L;
        internal const long MaximumManifestBytes = 4L * 1024L * 1024L;
        internal const long MaximumAOTAssemblyBytes = 1024L * 1024L * 1024L;
        internal const long MaximumTotalAOTBytes = 16L * 1024L * 1024L * 1024L;

        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        internal static HybridCLRReleaseBaselineExpectation CreateExpectation(
            BuildExecutionContext context,
            BuildStepInvocation invocation,
            HybridCLRBuildConfiguration configuration)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (invocation == null)
            {
                throw new ArgumentNullException(nameof(invocation));
            }

            if (configuration == null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            if (context.Version == null)
            {
                throw new InvalidOperationException(
                    "Build version identity must be resolved before validating a HybridCLR release baseline.");
            }

            BuildRequest request = context.Request;
            if (!request.CanConsumeReleaseBaseline)
            {
                throw new InvalidOperationException(
                    "Incremental HybridCLR builds require a qualified Release request " +
                    "or a Local Update Preview request. Development and Local Release " +
                    "Preview builds cannot consume a release baseline.");
            }

            string projectRoot = Path.GetFullPath(request.ProjectRoot);
            string buildRoot = BuildPathPolicy.EnsureSafeBuildRoot(
                projectRoot,
                request.BuildRoot);
            IReadOnlyList<HybridCLRAssemblyOutputGroup> activeGroups =
                configuration.GetActiveAssemblyOutputGroups(request);
            string[] assemblyNames = activeGroups
                .SelectMany(group => group.ResolveAssemblies().AssemblyNames)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(value => value, StringComparer.Ordinal)
                .ToArray();
            if (assemblyNames.Length == 0)
            {
                throw new InvalidOperationException(
                    "HybridCLR release-baseline compatibility requires at least one configured hot-update assembly.");
            }

            string authoringHash = ComputeAuthoringConfigurationHash(
                projectRoot,
                configuration,
                activeGroups,
                assemblyNames);
            string hybridCLRSettingsHash =
                ComputeHybridCLRSettingsHash(request, configuration);
            string packageIdentity = GetHybridCLRPackageIdentity();
            string playerHash = ComputePlayerConfigurationHash(request);
            string compatibilityHash = ComputeTextSha256(
                string.Join("\n", new[]
                {
                    "hybridclr-release-compatibility",
                    request.Target.ToString(),
                    request.NamedTarget.ToString(),
                    request.ScriptingBackend.ToString(),
                    Application.unityVersion,
                    packageIdentity,
                    configuration.ProviderId,
                    authoringHash,
                    hybridCLRSettingsHash,
                    playerHash
                }));

            string releaseKey = ComputeTextSha256(
                string.Join("\n", new[]
                {
                    "hybridclr-release-key",
                    request.ApplicationIdentifier,
                    context.Version.ApplicationVersion,
                    invocation.InvocationId
                }));
            string finalDirectory = Path.Combine(
                buildRoot,
                BaselineRootRelativePath.Replace('/', Path.DirectorySeparatorChar),
                request.Target.ToString(),
                request.ScriptingBackend.ToString(),
                releaseKey);
            finalDirectory = ValidateBaselineDirectory(
                projectRoot,
                buildRoot,
                finalDirectory,
                "HybridCLR release baseline");

            return new HybridCLRReleaseBaselineExpectation(
                projectRoot,
                buildRoot,
                finalDirectory,
                releaseKey,
                request.ApplicationIdentifier,
                context.Version.ApplicationVersion,
                invocation.InvocationId,
                request.Target.ToString(),
                request.NamedTarget.ToString(),
                request.ScriptingBackend.ToString(),
                Application.unityVersion,
                packageIdentity,
                configuration.ProviderId,
                Array.Empty<HybridCLRReleaseBaselineProviderEvidence>(),
                authoringHash,
                hybridCLRSettingsHash,
                playerHash,
                compatibilityHash,
                assemblyNames);
        }

        internal static HybridCLRReleaseBaseline ValidateAndResolve(
            HybridCLRReleaseBaselineExpectation expectation)
        {
            return ValidateAndResolve(
                expectation,
                requireProviderEvidenceMatch: true);
        }

        internal static HybridCLRReleaseBaseline ValidateAndResolve(
            HybridCLRReleaseBaselineExpectation expectation,
            bool requireProviderEvidenceMatch)
        {
            if (expectation == null)
            {
                throw new ArgumentNullException(nameof(expectation));
            }

            return ValidateDirectory(
                expectation.FinalDirectory,
                expectation,
                requireCompatibilityMatch: true,
                requireProviderEvidenceMatch);
        }

        internal static HybridCLRReleaseBaseline ValidateForReplacement(
            HybridCLRReleaseBaselineExpectation expectation)
        {
            if (expectation == null)
            {
                throw new ArgumentNullException(nameof(expectation));
            }

            if (!Directory.Exists(expectation.FinalDirectory))
            {
                return null;
            }

            return ValidateDirectory(
                expectation.FinalDirectory,
                expectation,
                requireCompatibilityMatch: false,
                requireProviderEvidenceMatch: false);
        }

        internal static HybridCLRReleaseBaseline ValidateStagedDirectory(
            string directory,
            HybridCLRReleaseBaselineExpectation expectation)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException(
                    "HybridCLR staged release-baseline directory is required.",
                    nameof(directory));
            }

            if (expectation == null)
            {
                throw new ArgumentNullException(nameof(expectation));
            }

            return ValidateDirectoryContents(
                Path.GetFullPath(directory),
                expectation,
                requireCompatibilityMatch: true,
                requireProviderEvidenceMatch: true);
        }

        internal static HybridCLRReleaseBaseline ValidateReplacementDirectory(
            string directory,
            HybridCLRReleaseBaselineExpectation expectation)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException(
                    "HybridCLR replacement release-baseline directory is required.",
                    nameof(directory));
            }

            if (expectation == null)
            {
                throw new ArgumentNullException(nameof(expectation));
            }

            return ValidateDirectoryContents(
                Path.GetFullPath(directory),
                expectation,
                requireCompatibilityMatch: false,
                requireProviderEvidenceMatch: false);
        }

        internal static Manifest CreateManifest(
            HybridCLRReleaseBaselineExpectation expectation,
            string playerInvocationId,
            IReadOnlyList<AOTAssembly> aotAssemblies,
            long symbolMappingByteLength,
            string symbolMappingSha256,
            BuildVersionContext sourceVersion)
        {
            if (expectation == null)
            {
                throw new ArgumentNullException(nameof(expectation));
            }

            if (string.IsNullOrWhiteSpace(playerInvocationId))
            {
                throw new ArgumentException(
                    "A release baseline requires the explicit Player consumer invocation id.",
                    nameof(playerInvocationId));
            }

            if (sourceVersion == null)
            {
                throw new ArgumentNullException(nameof(sourceVersion));
            }

            var manifest = new Manifest
            {
                documentType = DocumentType,
                releaseKey = expectation.ReleaseKey,
                applicationIdentifier = expectation.ApplicationIdentifier,
                applicationVersion = expectation.ApplicationVersion,
                hotUpdateInvocationId = expectation.HotUpdateInvocationId,
                playerInvocationId = playerInvocationId.Trim(),
                buildTarget = expectation.BuildTarget,
                namedBuildTarget = expectation.NamedBuildTarget,
                scriptingBackend = expectation.ScriptingBackend,
                buildConfiguration = "Release",
                unityVersion = expectation.UnityVersion,
                hybridCLRPackageIdentity = expectation.HybridCLRPackageIdentity,
                providerId = expectation.ProviderId,
                providerEvidence = CopyAndValidateProviderEvidence(
                    expectation.ProviderId,
                    expectation.ProviderEvidence),
                authoringConfigurationHash = expectation.AuthoringConfigurationHash,
                hybridCLRSettingsHash = expectation.HybridCLRSettingsHash,
                playerConfigurationHash = expectation.PlayerConfigurationHash,
                compatibilityHash = expectation.CompatibilityHash,
                assemblyDefinitions = expectation.HotUpdateAssemblies.ToArray(),
                aotAssemblies = (aotAssemblies
                        ?? throw new ArgumentNullException(nameof(aotAssemblies)))
                    .ToArray(),
                symbolMappingByteLength = symbolMappingByteLength,
                symbolMappingSha256 = symbolMappingSha256,
                createdUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                sourceBuildNumber = sourceVersion.BuildNumber,
                sourceProvider = sourceVersion.ProviderId,
                sourceRevision = sourceVersion.CommitHash,
                sourceBranch = sourceVersion.Branch,
                manifestChecksum = string.Empty
            };
            manifest.manifestChecksum = ComputeManifestChecksum(manifest);
            return manifest;
        }

        internal static IReadOnlyList<AOTAssembly> CaptureAOTAssemblies(
            string sourceDirectory)
        {
            if (string.IsNullOrWhiteSpace(sourceDirectory))
            {
                throw new ArgumentException(
                    "HybridCLR stripped-AOT source directory is required.",
                    nameof(sourceDirectory));
            }

            string sourceRoot = Path.GetFullPath(sourceDirectory);
            if (!Directory.Exists(sourceRoot))
            {
                throw new DirectoryNotFoundException(
                    $"HybridCLR stripped-AOT source directory was not found: '{sourceRoot}'.");
            }

            RejectReparsePoint(sourceRoot, "HybridCLR stripped-AOT source directory");
            string[] files = Directory.GetFiles(sourceRoot, "*.dll", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.Ordinal);
            if (files.Length == 0 || files.Length > MaximumAOTAssemblyCount)
            {
                throw new InvalidOperationException(
                    $"HybridCLR stripped-AOT input must contain between 1 and {MaximumAOTAssemblyCount} DLL files.");
            }

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var entries = new List<AOTAssembly>(files.Length);
            long totalBytes = 0;
            foreach (string file in files)
            {
                string readable = BuildPathPolicy.EnsureSafeReadableFile(sourceRoot, file);
                RejectReparsePoint(readable, "HybridCLR stripped-AOT assembly");
                string fileName = Path.GetFileName(readable);
                ValidateAOTFileName(fileName);
                if (!names.Add(fileName))
                {
                    throw new InvalidOperationException(
                        $"HybridCLR stripped-AOT input contains a portable file-name collision: '{fileName}'.");
                }

                var info = new FileInfo(readable);
                if (info.Length <= 0 || info.Length > MaximumAOTAssemblyBytes)
                {
                    throw new InvalidOperationException(
                        $"HybridCLR AOT assembly '{fileName}' exceeds the allowed size range.");
                }

                totalBytes = checked(totalBytes + info.Length);
                if (totalBytes > MaximumTotalAOTBytes)
                {
                    throw new InvalidOperationException(
                        $"HybridCLR stripped-AOT input exceeds the {MaximumTotalAOTBytes}-byte aggregate budget.");
                }

                entries.Add(new AOTAssembly
                {
                    fileName = fileName,
                    byteLength = info.Length,
                    sha256 = ComputeFileSha256(readable)
                });
            }

            return entries;
        }

        internal static string SerializeManifest(Manifest manifest, bool prettyPrint)
        {
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            return JsonUtility.ToJson(manifest, prettyPrint);
        }

        internal static string ComputeManifestChecksum(Manifest manifest)
        {
            string original = manifest.manifestChecksum;
            try
            {
                manifest.manifestChecksum = string.Empty;
                return ComputeTextSha256(JsonUtility.ToJson(manifest, false));
            }
            finally
            {
                manifest.manifestChecksum = original;
            }
        }

        internal static string ComputeFileSha256(string path)
        {
            using (var stream = new FileStream(
                       path,
                       FileMode.Open,
                       FileAccess.Read,
                       FileShare.Read,
                       1024 * 1024,
                       FileOptions.SequentialScan))
            using (SHA256 sha256 = SHA256.Create())
            {
                return ToHex(sha256.ComputeHash(stream));
            }
        }

        internal static string ComputeTextSha256(string value)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                return ToHex(sha256.ComputeHash(StrictUtf8.GetBytes(value ?? string.Empty)));
            }
        }

        internal static string RequireSha256(string value, string parameterName)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 64)
            {
                throw new ArgumentException(
                    "A lowercase SHA-256 value is required.",
                    parameterName);
            }

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                if (!((character >= '0' && character <= '9')
                      || (character >= 'a' && character <= 'f')))
                {
                    throw new ArgumentException(
                        "A lowercase SHA-256 value is required.",
                        parameterName);
                }
            }

            return value;
        }

        internal static HybridCLRReleaseBaselineProviderEvidence CreateProviderEvidence(
            string providerId,
            IReadOnlyList<string> requiredKinds,
            IReadOnlyList<HybridCLRReleaseBaselineEvidenceEntry> entries)
        {
            ValidateEvidenceText(providerId, "provider id");
            if (requiredKinds == null || requiredKinds.Count == 0)
            {
                throw new ArgumentException(
                    "Provider evidence requires at least one evidence kind.",
                    nameof(requiredKinds));
            }

            if (entries == null || entries.Count == 0)
            {
                throw new ArgumentException(
                    "Provider evidence requires at least one evidence entry.",
                    nameof(entries));
            }

            string[] kinds = new string[requiredKinds.Count];
            for (int index = 0; index < requiredKinds.Count; index++)
            {
                string kind = requiredKinds[index]?.Trim();
                ValidateEvidenceText(kind, "required evidence kind");
                kinds[index] = kind;
            }

            Array.Sort(kinds, StringComparer.Ordinal);
            RequireSortedUnique(kinds, "required evidence kinds");

            var copiedEntries =
                new HybridCLRReleaseBaselineEvidenceEntry[entries.Count];
            for (int index = 0; index < entries.Count; index++)
            {
                HybridCLRReleaseBaselineEvidenceEntry entry = entries[index]
                    ?? throw new ArgumentException(
                        "Provider evidence contains a null entry.",
                        nameof(entries));
                copiedEntries[index] = new HybridCLRReleaseBaselineEvidenceEntry
                {
                    kind = entry.kind?.Trim(),
                    identity = entry.identity?.Trim(),
                    byteLength = entry.byteLength,
                    sha256 = entry.sha256
                };
            }

            Array.Sort(
                copiedEntries,
                new ProviderEvidenceEntryComparer());
            var evidence = new HybridCLRReleaseBaselineProviderEvidence
            {
                providerId = providerId.Trim(),
                requiredKinds = kinds,
                entries = copiedEntries,
                checksum = string.Empty
            };
            ValidateProviderEvidenceCore(evidence);
            evidence.checksum = ComputeProviderEvidenceChecksum(evidence);
            return evidence;
        }

        internal static void ValidateProviderEvidence(
            HybridCLRReleaseBaselineProviderEvidence evidence)
        {
            ValidateProviderEvidenceCore(evidence);
            string checksum = RequireSha256(
                evidence.checksum,
                "provider evidence checksum");
            if (!string.Equals(
                    checksum,
                    ComputeProviderEvidenceChecksum(evidence),
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "HybridCLR release-baseline provider evidence checksum does not match its content.");
            }
        }

        internal static string ComputeProviderEvidenceChecksum(
            HybridCLRReleaseBaselineProviderEvidence evidence)
        {
            if (evidence == null)
            {
                throw new ArgumentNullException(nameof(evidence));
            }

            string original = evidence.checksum;
            try
            {
                evidence.checksum = string.Empty;
                return ComputeTextSha256(JsonUtility.ToJson(evidence, false));
            }
            finally
            {
                evidence.checksum = original;
            }
        }

        internal static string ValidateBaselineDirectory(
            string projectRoot,
            string buildRoot,
            string directory,
            string displayName)
        {
            string project = Path.GetFullPath(projectRoot);
            string root = BuildPathPolicy.EnsureSafeBuildRoot(project, buildRoot);
            string value = Path.GetFullPath(directory);
            string relative = Path.GetRelativePath(root, value);
            if (relative == "."
                || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                || string.Equals(relative, "..", StringComparison.Ordinal)
                || Path.IsPathRooted(relative))
            {
                throw new InvalidOperationException(
                    $"{displayName} must remain below the configured build root: '{value}'.");
            }

            if (File.Exists(value))
            {
                throw new InvalidOperationException(
                    $"{displayName} resolves to a file: '{value}'.");
            }

            string existing = value;
            while (!Directory.Exists(existing))
            {
                existing = Path.GetDirectoryName(existing);
                if (string.IsNullOrEmpty(existing))
                {
                    break;
                }
            }

            while (!string.IsNullOrEmpty(existing)
                   && !PathsEqual(existing, root)
                   && IsDescendant(root, existing))
            {
                RejectReparsePoint(existing, displayName);
                existing = Path.GetDirectoryName(existing);
            }

            return BuildPathPolicy.EnsureWin32MaxDirectoryPathBudget(
                value,
                displayName,
                reservedChildPathCharacters: 80);
        }

        internal static void RejectReparsePoint(string path, string displayName)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException(
                    $"{displayName} cannot be a symbolic link or reparse point: '{path}'.");
            }
        }

        internal static bool PathsEqual(string left, string right)
        {
            return string.Equals(
                Path.GetFullPath(left).TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar),
                Path.GetFullPath(right).TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsDescendant(string root, string candidate)
        {
            string normalizedRoot = Path.GetFullPath(root).TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string normalizedCandidate = Path.GetFullPath(candidate);
            return normalizedCandidate.StartsWith(
                normalizedRoot,
                StringComparison.OrdinalIgnoreCase);
        }

        private static HybridCLRReleaseBaseline ValidateDirectory(
            string directory,
            HybridCLRReleaseBaselineExpectation expectation,
            bool requireCompatibilityMatch,
            bool requireProviderEvidenceMatch)
        {
            string baselineDirectory = ValidateBaselineDirectory(
                expectation.ProjectRoot,
                expectation.BuildRoot,
                directory,
                "HybridCLR release baseline");
            if (!Directory.Exists(baselineDirectory))
            {
                throw new DirectoryNotFoundException(
                    $"HybridCLR release baseline is missing: '{baselineDirectory}'. " +
                    "Run a successful Clean Release recipe whose Player invocation directly depends on this hot-update invocation.");
            }


            return ValidateDirectoryContents(
                baselineDirectory,
                expectation,
                requireCompatibilityMatch,
                requireProviderEvidenceMatch);
        }

        private static HybridCLRReleaseBaseline ValidateDirectoryContents(
            string baselineDirectory,
            HybridCLRReleaseBaselineExpectation expectation,
            bool requireCompatibilityMatch,
            bool requireProviderEvidenceMatch)
        {
            if (!Directory.Exists(baselineDirectory))
            {
                throw new DirectoryNotFoundException(
                    $"HybridCLR release-baseline directory is missing: '{baselineDirectory}'.");
            }

            RejectReparsePoint(baselineDirectory, "HybridCLR release baseline");
            string[] topLevelEntries = Directory.GetFileSystemEntries(
                baselineDirectory,
                "*",
                SearchOption.TopDirectoryOnly);

            string manifestPath = Path.Combine(baselineDirectory, ManifestFileName);
            string aotDirectory = Path.Combine(baselineDirectory, AOTDirectoryName);
            string symbolMappingPath = Path.Combine(
                baselineDirectory,
                SymbolMappingFileName);
            if (!File.Exists(manifestPath) || !Directory.Exists(aotDirectory))
            {
                throw new InvalidDataException(
                    "HybridCLR release baseline is incomplete: baseline.json or the AOT directory is missing.");
            }

            RejectReparsePoint(manifestPath, "HybridCLR release-baseline manifest");
            RejectReparsePoint(aotDirectory, "HybridCLR release-baseline AOT directory");
            var manifestInfo = new FileInfo(manifestPath);
            if (manifestInfo.Length <= 0 || manifestInfo.Length > MaximumManifestBytes)
            {
                throw new InvalidDataException(
                    $"HybridCLR release-baseline manifest exceeds the {MaximumManifestBytes}-byte budget.");
            }

            string json = File.ReadAllText(manifestPath, StrictUtf8);
            Manifest manifest;
            try
            {
                BuildJsonDocumentContract.Validate<Manifest>(
                    json,
                    DocumentType,
                    "HybridCLR release-baseline manifest");
                manifest = JsonUtility.FromJson<Manifest>(json);
            }
            catch (Exception exception)
            {
                throw new InvalidDataException(
                    "HybridCLR release-baseline manifest is not valid JSON.",
                    exception);
            }

            ValidateManifestIdentity(
                manifest,
                expectation,
                requireCompatibilityMatch,
                requireProviderEvidenceMatch);
            string manifestChecksum = RequireSha256(
                manifest.manifestChecksum,
                "manifestChecksum");
            string computedChecksum = ComputeManifestChecksum(manifest);
            if (!string.Equals(manifestChecksum, computedChecksum, StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "HybridCLR release-baseline manifest checksum does not match its content.");
            }

            ValidateAOTDirectory(aotDirectory, manifest.aotAssemblies);
            bool requiresSymbolMapping = manifest.symbolMappingByteLength > 0;
            if (requiresSymbolMapping)
            {
                if (!File.Exists(symbolMappingPath))
                {
                    throw new InvalidDataException(
                        "HybridCLR release baseline is incomplete: the manifest declares an Obfuz symbol mapping that is missing.");
                }

                RejectReparsePoint(
                    symbolMappingPath,
                    "HybridCLR release-baseline symbol mapping");
                ValidateSymbolMappingFile(symbolMappingPath, manifest);
            }

            int expectedEntryCount = requiresSymbolMapping ? 3 : 2;
            if (topLevelEntries.Length != expectedEntryCount)
            {
                throw new InvalidDataException(
                    requiresSymbolMapping
                        ? "HybridCLR release baseline must contain exactly baseline.json, the AOT directory, and the Obfuz symbol mapping file."
                        : "HybridCLR release baseline must contain exactly baseline.json and the AOT directory.");
            }

            return new HybridCLRReleaseBaseline(
                baselineDirectory,
                aotDirectory,
                requiresSymbolMapping ? symbolMappingPath : null,
                manifest.symbolMappingByteLength,
                manifest.symbolMappingSha256,
                ComputeFileSha256(manifestPath),
                CopyAndValidateProviderEvidence(
                    manifest.providerId,
                    manifest.providerEvidence));
        }

        private static void ValidateSymbolMappingFile(
            string symbolMappingPath,
            Manifest manifest)
        {
            var info = new FileInfo(symbolMappingPath);
            if (info.Length <= 0
                || info.Length > MaximumSymbolMappingBytes)
            {
                throw new InvalidDataException(
                    $"HybridCLR release-baseline symbol mapping is outside the allowed size range.");
            }

            if (manifest.symbolMappingByteLength <= 0
                || manifest.symbolMappingByteLength != info.Length)
            {
                throw new InvalidDataException(
                    "HybridCLR release-baseline symbol mapping length does not match its manifest.");
            }

            string expectedHash = RequireSha256(
                manifest.symbolMappingSha256,
                "symbolMappingSha256");
            string actualHash = ComputeFileSha256(symbolMappingPath);
            if (!string.Equals(
                    expectedHash,
                    actualHash,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "HybridCLR release-baseline symbol mapping hash does not match its manifest.");
            }
        }

        internal static void RestoreSymbolMapping(
            HybridCLRReleaseBaseline baseline,
            string destinationPath)
        {
            if (baseline == null)
            {
                throw new ArgumentNullException(nameof(baseline));
            }

            if (string.IsNullOrWhiteSpace(destinationPath))
            {
                throw new ArgumentException(
                    "Obfuz symbol mapping destination path is required.",
                    nameof(destinationPath));
            }

            string sourcePath = baseline.SymbolMappingPath;
            if (string.IsNullOrWhiteSpace(sourcePath))
            {
                throw new InvalidDataException(
                    "Release baseline carries no Obfuz symbol mapping; restore requires a baseline published by an Obfuz hot-update processor.");
            }

            var info = new FileInfo(sourcePath);
            if (info.Length <= 0
                || info.Length != baseline.SymbolMappingByteLength)
            {
                throw new InvalidDataException(
                    "Release-baseline symbol mapping changed after validation: length mismatch.");
            }

            string actualHash = ComputeFileSha256(sourcePath);
            if (!string.Equals(
                    actualHash,
                    baseline.SymbolMappingSha256,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "Release-baseline symbol mapping changed after validation: hash mismatch.");
            }

            string destination = Path.GetFullPath(destinationPath);
            string directory = Path.GetDirectoryName(destination);
            if (string.IsNullOrEmpty(directory))
            {
                throw new InvalidOperationException(
                    $"Obfuz symbol mapping destination has no parent directory: '{destination}'.");
            }

            Directory.CreateDirectory(directory);
            byte[] content = File.ReadAllBytes(sourcePath);
            File.WriteAllBytes(destination, content);
        }

        private static void ValidateManifestIdentity(
            Manifest manifest,
            HybridCLRReleaseBaselineExpectation expectation,
            bool requireCompatibilityMatch,
            bool requireProviderEvidenceMatch)
        {
            if (manifest == null
                || !string.Equals(
                    manifest.documentType,
                    DocumentType,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "HybridCLR release-baseline manifest does not match the current document contract.");
            }

            RequireEqual(manifest.releaseKey, expectation.ReleaseKey, "release key");
            RequireEqual(
                manifest.applicationIdentifier,
                expectation.ApplicationIdentifier,
                "application identifier");
            RequireEqual(
                manifest.applicationVersion,
                expectation.ApplicationVersion,
                "application version");
            RequireEqual(
                manifest.hotUpdateInvocationId,
                expectation.HotUpdateInvocationId,
                "hot-update invocation id");
            RequireEqual(manifest.buildTarget, expectation.BuildTarget, "build target");
            RequireEqual(
                manifest.scriptingBackend,
                expectation.ScriptingBackend,
                "scripting backend");
            RequireEqual(
                manifest.providerId,
                expectation.ProviderId,
                "hot-update provider id");
            RequireEqual(manifest.buildConfiguration, "Release", "build configuration");
            if (string.IsNullOrWhiteSpace(manifest.playerInvocationId))
            {
                throw new InvalidDataException(
                    "HybridCLR release baseline has no explicit Player consumer provenance.");
            }

            if (manifest.sourceBuildNumber <= 0)
            {
                throw new InvalidDataException(
                    "HybridCLR release baseline has an invalid source build number.");
            }

            if (manifest.assemblyDefinitions == null
                || manifest.assemblyDefinitions.Length == 0)
            {
                throw new InvalidDataException(
                    "HybridCLR release baseline has no hot-update assembly inventory.");
            }

            ValidateProviderEvidenceArray(
                manifest.providerEvidence,
                manifest.providerId);

            if (!requireCompatibilityMatch)
            {
                return;
            }

            RequireEqual(
                manifest.namedBuildTarget,
                expectation.NamedBuildTarget,
                "named build target");
            RequireEqual(manifest.unityVersion, expectation.UnityVersion, "Unity version");
            RequireEqual(
                manifest.hybridCLRPackageIdentity,
                expectation.HybridCLRPackageIdentity,
                "HybridCLR package identity");
            RequireEqual(
                manifest.authoringConfigurationHash,
                expectation.AuthoringConfigurationHash,
                "HybridCLR authoring configuration hash");
            RequireEqual(
                manifest.hybridCLRSettingsHash,
                expectation.HybridCLRSettingsHash,
                "HybridCLR settings hash");
            RequireEqual(
                manifest.playerConfigurationHash,
                expectation.PlayerConfigurationHash,
                "Player AOT configuration hash");
            RequireEqual(
                manifest.compatibilityHash,
                expectation.CompatibilityHash,
                "release compatibility hash");
            if (!manifest.assemblyDefinitions.SequenceEqual(
                    expectation.HotUpdateAssemblies,
                    StringComparer.Ordinal))
            {
                throw new InvalidDataException(
                    "HybridCLR release-baseline hot-update assembly inventory does not match the current configuration.");
            }

            if (requireProviderEvidenceMatch)
            {
                RequireProviderEvidenceMatch(
                    manifest.providerEvidence,
                    expectation.ProviderEvidence);
            }
        }

        private static void ValidateAOTDirectory(
            string aotDirectory,
            IReadOnlyList<AOTAssembly> manifestEntries)
        {
            if (manifestEntries == null
                || manifestEntries.Count == 0
                || manifestEntries.Count > MaximumAOTAssemblyCount)
            {
                throw new InvalidDataException(
                    $"HybridCLR release-baseline AOT inventory must contain between 1 and {MaximumAOTAssemblyCount} entries.");
            }

            string[] files = Directory.GetFiles(aotDirectory, "*", SearchOption.TopDirectoryOnly);
            string[] directories = Directory.GetDirectories(aotDirectory, "*", SearchOption.TopDirectoryOnly);
            if (directories.Length != 0 || files.Length != manifestEntries.Count)
            {
                throw new InvalidDataException(
                    "HybridCLR release-baseline AOT directory does not exactly match its manifest inventory.");
            }

            var actualFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                RejectReparsePoint(file, "HybridCLR release-baseline AOT assembly");
                string fileName = Path.GetFileName(file);
                ValidateAOTFileName(fileName);
                if (!actualFiles.TryAdd(fileName, file))
                {
                    throw new InvalidDataException(
                        $"HybridCLR release baseline contains a portable file-name collision: '{fileName}'.");
                }
            }

            long totalBytes = 0;
            var manifestNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (AOTAssembly entry in manifestEntries)
            {
                if (entry == null)
                {
                    throw new InvalidDataException(
                        "HybridCLR release-baseline AOT inventory contains a null entry.");
                }

                ValidateAOTFileName(entry.fileName);
                if (!manifestNames.Add(entry.fileName))
                {
                    throw new InvalidDataException(
                        $"HybridCLR release-baseline manifest contains a duplicate AOT assembly: '{entry.fileName}'.");
                }

                if (!actualFiles.TryGetValue(entry.fileName, out string file))
                {
                    throw new FileNotFoundException(
                        "HybridCLR release-baseline AOT assembly is missing.",
                        entry.fileName);
                }

                long actualLength = new FileInfo(file).Length;
                if (entry.byteLength <= 0
                    || entry.byteLength > MaximumAOTAssemblyBytes
                    || actualLength != entry.byteLength)
                {
                    throw new InvalidDataException(
                        $"HybridCLR release-baseline AOT assembly length does not match: '{entry.fileName}'.");
                }

                totalBytes = checked(totalBytes + actualLength);
                if (totalBytes > MaximumTotalAOTBytes)
                {
                    throw new InvalidDataException(
                        $"HybridCLR release-baseline AOT inventory exceeds {MaximumTotalAOTBytes} bytes.");
                }

                string expectedHash = RequireSha256(entry.sha256, "AOT assembly hash");
                string actualHash = ComputeFileSha256(file);
                if (!string.Equals(expectedHash, actualHash, StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        $"HybridCLR release-baseline AOT assembly hash does not match: '{entry.fileName}'.");
                }
            }
        }

        private static HybridCLRReleaseBaselineProviderEvidence[]
            CopyAndValidateProviderEvidence(
                string expectedProviderId,
                IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> source)
        {
            if (source == null
                || source.Count > MaximumProviderEvidenceCount)
            {
                throw new InvalidDataException(
                    $"HybridCLR release-baseline provider evidence must contain between 0 and {MaximumProviderEvidenceCount} providers.");
            }

            var copied =
                new HybridCLRReleaseBaselineProviderEvidence[source.Count];
            for (int index = 0; index < source.Count; index++)
            {
                HybridCLRReleaseBaselineProviderEvidence evidence = source[index]
                    ?? throw new InvalidDataException(
                        "HybridCLR release-baseline provider evidence contains a null provider.");
                ValidateProviderEvidence(evidence);
                if (!string.Equals(
                        evidence.providerId,
                        expectedProviderId,
                        StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        $"HybridCLR release-baseline provider evidence belongs to '{evidence.providerId}', " +
                        $"not the declared provider '{expectedProviderId}'.");
                }

                copied[index] = CopyProviderEvidence(evidence);
            }

            Array.Sort(copied, new ProviderEvidenceComparer());
            for (int index = 1; index < copied.Length; index++)
            {
                if (string.Equals(
                        copied[index - 1].providerId,
                        copied[index].providerId,
                        StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        $"HybridCLR release-baseline provider evidence contains duplicate provider '{copied[index].providerId}'.");
                }
            }

            return copied;
        }

        private static void ValidateProviderEvidenceArray(
            HybridCLRReleaseBaselineProviderEvidence[] evidence,
            string providerId)
        {
            CopyAndValidateProviderEvidence(providerId, evidence);
        }

        private static void ValidateProviderEvidenceCore(
            HybridCLRReleaseBaselineProviderEvidence evidence)
        {
            if (evidence == null)
            {
                throw new InvalidDataException(
                    "HybridCLR release-baseline provider evidence contains a null provider.");
            }

            ValidateEvidenceText(evidence.providerId, "provider id");
            if (evidence.requiredKinds == null
                || evidence.requiredKinds.Length == 0)
            {
                throw new InvalidDataException(
                    $"Provider '{evidence.providerId}' has no required evidence kinds.");
            }

            for (int index = 0; index < evidence.requiredKinds.Length; index++)
            {
                ValidateEvidenceText(
                    evidence.requiredKinds[index],
                    "required evidence kind");
                if (index > 0
                    && string.Compare(
                        evidence.requiredKinds[index - 1],
                        evidence.requiredKinds[index],
                        StringComparison.Ordinal) >= 0)
                {
                    throw new InvalidDataException(
                        $"Provider '{evidence.providerId}' required evidence kinds are not strictly sorted.");
                }
            }

            if (evidence.entries == null
                || evidence.entries.Length == 0
                || evidence.entries.Length > MaximumProviderEvidenceEntryCount)
            {
                throw new InvalidDataException(
                    $"Provider '{evidence.providerId}' evidence must contain between 1 and {MaximumProviderEvidenceEntryCount} entries.");
            }

            var seenKinds = new HashSet<string>(StringComparer.Ordinal);
            string previousKind = null;
            string previousIdentity = null;
            for (int index = 0; index < evidence.entries.Length; index++)
            {
                HybridCLRReleaseBaselineEvidenceEntry entry =
                    evidence.entries[index]
                    ?? throw new InvalidDataException(
                        $"Provider '{evidence.providerId}' evidence contains a null entry.");
                ValidateEvidenceText(entry.kind, "evidence kind");
                ValidateEvidenceText(entry.identity, "evidence identity");
                RequireSha256(entry.sha256, "provider evidence sha256");
                if (entry.byteLength < 0
                    || entry.byteLength > MaximumProviderEvidenceArtifactBytes)
                {
                    throw new InvalidDataException(
                        $"Provider evidence '{entry.kind}' length is outside the allowed range.");
                }

                if (index > 0)
                {
                    int comparison = string.Compare(
                        previousKind,
                        entry.kind,
                        StringComparison.Ordinal);
                    if (comparison > 0
                        || (comparison == 0
                            && string.Compare(
                                previousIdentity,
                                entry.identity,
                                StringComparison.Ordinal) >= 0))
                    {
                        throw new InvalidDataException(
                            $"Provider '{evidence.providerId}' evidence entries are not strictly sorted.");
                    }
                }

                seenKinds.Add(entry.kind);
                previousKind = entry.kind;
                previousIdentity = entry.identity;
            }

            for (int index = 0; index < evidence.requiredKinds.Length; index++)
            {
                if (!seenKinds.Contains(evidence.requiredKinds[index]))
                {
                    throw new InvalidDataException(
                        $"Provider '{evidence.providerId}' is missing required evidence kind '{evidence.requiredKinds[index]}'.");
                }
            }
        }

        private static HybridCLRReleaseBaselineProviderEvidence CopyProviderEvidence(
            HybridCLRReleaseBaselineProviderEvidence evidence)
        {
            string[] requiredKinds =
                new string[evidence.requiredKinds.Length];
            Array.Copy(
                evidence.requiredKinds,
                requiredKinds,
                requiredKinds.Length);
            var entries =
                new HybridCLRReleaseBaselineEvidenceEntry[evidence.entries.Length];
            for (int index = 0; index < evidence.entries.Length; index++)
            {
                HybridCLRReleaseBaselineEvidenceEntry entry =
                    evidence.entries[index];
                entries[index] = new HybridCLRReleaseBaselineEvidenceEntry
                {
                    kind = entry.kind,
                    identity = entry.identity,
                    byteLength = entry.byteLength,
                    sha256 = entry.sha256
                };
            }

            return new HybridCLRReleaseBaselineProviderEvidence
            {
                providerId = evidence.providerId,
                requiredKinds = requiredKinds,
                entries = entries,
                checksum = evidence.checksum
            };
        }

        private static void RequireProviderEvidenceMatch(
            IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> actual,
            IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence> expected)
        {
            if (actual.Count != expected.Count)
            {
                throw new InvalidDataException(
                    "HybridCLR release-baseline provider evidence count does not match the current build.");
            }

            for (int index = 0; index < actual.Count; index++)
            {
                HybridCLRReleaseBaselineProviderEvidence left = actual[index];
                HybridCLRReleaseBaselineProviderEvidence right = expected[index];
                if (!string.Equals(
                        left.providerId,
                        right.providerId,
                        StringComparison.Ordinal)
                    || !string.Equals(
                        left.checksum,
                        right.checksum,
                        StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        $"HybridCLR release-baseline provider '{left.providerId}' evidence does not match the current build. " +
                        "A full Player rebuild is required.");
                }
            }
        }

        private static void RequireSortedUnique(string[] values, string displayName)
        {
            for (int index = 0; index < values.Length; index++)
            {
                ValidateEvidenceText(values[index], displayName);
                if (index > 0
                    && string.Compare(
                        values[index - 1],
                        values[index],
                        StringComparison.Ordinal) >= 0)
                {
                    throw new ArgumentException(
                        $"{displayName} must be strictly sorted and unique.",
                        nameof(values));
                }
            }
        }

        private static void ValidateEvidenceText(string value, string displayName)
        {
            if (string.IsNullOrWhiteSpace(value)
                || !string.Equals(value, value.Trim(), StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"HybridCLR release-baseline {displayName} is empty or not canonical.");
            }

            if (StrictUtf8.GetByteCount(value) > MaximumProviderEvidenceStringLength)
            {
                throw new InvalidDataException(
                    $"HybridCLR release-baseline {displayName} exceeds {MaximumProviderEvidenceStringLength} UTF-8 bytes.");
            }

            for (int index = 0; index < value.Length; index++)
            {
                if (char.IsControl(value[index]))
                {
                    throw new InvalidDataException(
                        $"HybridCLR release-baseline {displayName} contains a control character.");
                }
            }
        }

        private sealed class ProviderEvidenceEntryComparer :
            IComparer<HybridCLRReleaseBaselineEvidenceEntry>
        {
            public int Compare(
                HybridCLRReleaseBaselineEvidenceEntry left,
                HybridCLRReleaseBaselineEvidenceEntry right)
            {
                int kindComparison = string.Compare(
                    left?.kind,
                    right?.kind,
                    StringComparison.Ordinal);
                return kindComparison != 0
                    ? kindComparison
                    : string.Compare(
                        left?.identity,
                        right?.identity,
                        StringComparison.Ordinal);
            }
        }

        private sealed class ProviderEvidenceComparer :
            IComparer<HybridCLRReleaseBaselineProviderEvidence>
        {
            public int Compare(
                HybridCLRReleaseBaselineProviderEvidence left,
                HybridCLRReleaseBaselineProviderEvidence right)
            {
                return string.Compare(
                    left?.providerId,
                    right?.providerId,
                    StringComparison.Ordinal);
            }
        }

        private static string ComputeAuthoringConfigurationHash(
            string projectRoot,
            HybridCLRBuildConfiguration configuration,
            IReadOnlyList<HybridCLRAssemblyOutputGroup> activeGroups,
            IReadOnlyList<string> assemblyNames)
        {
            var builder = new StringBuilder(2048);
            Append(builder, "hybridclr-authoring");
            Append(builder, configuration.ProviderId);
            Append(builder, configuration.AOTDllOutputDirectoryPath);
            foreach (string assemblyName in assemblyNames)
            {
                Append(builder, assemblyName);
            }

            foreach (HybridCLRAssemblyOutputGroup group in activeGroups
                         .OrderBy(value => value.DeploymentGroupId, StringComparer.Ordinal))
            {
                Append(builder, "live-content-group");
                Append(builder, group.DeploymentGroupId);
                Append(builder, group.DllOutputDirectoryPath);
                foreach (string assemblyName in group
                             .ResolveAssemblies()
                             .AssemblyNames
                             .OrderBy(value => value, StringComparer.Ordinal))
                {
                    Append(builder, assemblyName);
                }
            }

            foreach (ResolvedHotUpdateAssembly assembly in activeGroups
                         .SelectMany(
                             group => group.ResolveAssemblies()
                                 .OrderedAssemblies)
                         .GroupBy(
                             assembly => assembly.AssetPath,
                             StringComparer.Ordinal)
                         .Select(group => group.First())
                         .OrderBy(
                             assembly => assembly.AssetPath,
                             StringComparer.Ordinal))
            {
                string assetPath = assembly.AssetPath;
                BuildPathPolicy.ValidatePortableProjectRelativePath(
                    assetPath,
                    "HybridCLR hot-update assembly asset path");
                string absolutePath = ResolveAssemblyDefinitionPhysicalPath(
                    projectRoot,
                    assetPath);
                Append(builder, assetPath);
                Append(builder, ComputeFileSha256(absolutePath));
            }

            return ComputeTextSha256(builder.ToString());
        }

        private static string ResolveAssemblyDefinitionPhysicalPath(
            string projectRoot,
            string assetPath)
        {
            if (assetPath.StartsWith("Assets/", StringComparison.Ordinal))
            {
                string assetsRoot = Path.Combine(projectRoot, "Assets");
                return BuildPathPolicy.EnsureSafeReadableFile(
                    assetsRoot,
                    Path.Combine(projectRoot, assetPath));
            }

            PackageInfo package = PackageInfo.FindForAssetPath(assetPath);
            if (package == null
                || string.IsNullOrWhiteSpace(package.resolvedPath))
            {
                throw new InvalidOperationException(
                    "Hot-update package assembly definition could not be " +
                    $"resolved to a physical package path: '{assetPath}'.");
            }

            string packageNamePrefix = "Packages/" + package.name + "/";
            if (!assetPath.StartsWith(
                    packageNamePrefix,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Hot-update package assembly definition path does not match " +
                    $"its resolved package '{package.name}': '{assetPath}'.");
            }

            string packageRoot = Path.GetFullPath(package.resolvedPath);
            string relativePath = assetPath.Substring(
                packageNamePrefix.Length);
            return BuildPathPolicy.EnsureSafeReadableFile(
                packageRoot,
                Path.Combine(
                    packageRoot,
                    relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static string ComputeHybridCLRSettingsHash(
            BuildRequest request,
            HybridCLRBuildConfiguration configuration)
        {
            return ComputeTextSha256(
                HybridCLRHotUpdateAssemblyPolicy.GetCanonicalSettingsJson(
                    request,
                    configuration));
        }

        private static string GetHybridCLRPackageIdentity()
        {
            Type settingsUtilType = HybridCLRPackageApi.SettingsUtil;
            if (settingsUtilType == null)
            {
                throw new InvalidOperationException(
                    "HybridCLR SettingsUtil is unavailable while computing package identity. "
                    + HybridCLRPackageApi.DescribeResolution());
            }

            Assembly assembly = settingsUtilType.Assembly;
            AssemblyName name = assembly.GetName();
            return string.Join("|", new[]
            {
                name.Name ?? string.Empty,
                name.Version?.ToString() ?? string.Empty,
                assembly.ManifestModule.ModuleVersionId.ToString("D")
            });
        }

        private static string ComputePlayerConfigurationHash(BuildRequest request)
        {
            return ComputePlayerConfigurationHash(
                request,
                PlayerSettings.GetScriptingDefineSymbols(request.NamedTarget));
        }

        /// <summary>
        /// Hashes the player configuration for one build. The baseline is compared
        /// during preflight, before the global-state scope normalizes PlayerSettings,
        /// and again while the build runs. Both sides must hash the run-scoped symbol
        /// set, so the authored symbol set is an input and never hashed directly.
        /// </summary>
        internal static string ComputePlayerConfigurationHash(
            BuildRequest request,
            string authoredDefines)
        {
            string normalizedDefines = CheatBuildDefineUtility.Normalize(
                authoredDefines,
                request.CheatEnabled);
            var builder = new StringBuilder(512);
            Append(builder, "hybridclr-player-aot");
            Append(builder, request.Target.ToString());
            Append(builder, request.NamedTarget.ToString());
            Append(builder, request.ScriptingBackend.ToString());
            Append(builder, PlayerSettings.GetApiCompatibilityLevel(request.NamedTarget).ToString());
            Append(builder, PlayerSettings.GetManagedStrippingLevel(request.NamedTarget).ToString());
            Append(builder, PlayerSettings.GetIl2CppCompilerConfiguration(request.NamedTarget).ToString());
            Append(builder, PlayerSettings.stripEngineCode ? "1" : "0");
#if UNITY_6000_7_OR_NEWER
            // Unsafe code is always enabled from 6.7 on, so the setting no longer exists.
            Append(builder, "1");
#else
            Append(builder, PlayerSettings.allowUnsafeCode ? "1" : "0");
#endif
            Append(builder, normalizedDefines);
            return ComputeTextSha256(builder.ToString());
        }

        private static void RequireEqual(string actual, string expected, string displayName)
        {
            if (!string.Equals(actual, expected, StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"HybridCLR release-baseline {displayName} does not match the current build. " +
                    $"Baseline='{actual ?? "<null>"}', current='{expected ?? "<null>"}'.");
            }
        }

        private static void ValidateAOTFileName(string fileName)
        {
            BuildPathPolicy.ValidatePortableFileName(
                fileName,
                "HybridCLR AOT assembly file name");
            if (!fileName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"HybridCLR release-baseline AOT artifact must be a DLL: '{fileName}'.");
            }
        }

        private static void Append(StringBuilder builder, string value)
        {
            string normalized = value ?? string.Empty;
            builder.Append(normalized.Length.ToString(CultureInfo.InvariantCulture));
            builder.Append(':');
            builder.Append(normalized);
            builder.Append('\n');
        }

        private static string ToHex(byte[] bytes)
        {
            var builder = new StringBuilder(bytes.Length * 2);
            foreach (byte value in bytes)
            {
                builder.Append(value.ToString("x2", CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }
    }
}
