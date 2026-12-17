using System;
using System.IO;
using UnityEditor;
using YooAsset;
using YooAsset.Editor;

namespace Build.Pipeline.Editor.Integrations.YooAsset3
{
    internal sealed class YooAsset3BuildPlan
    {
        public YooAsset3BuildPlan(
            string projectRoot,
            string buildOutputRoot,
            string bundledFileRoot,
            YooAsset3PackageBuildPlan[] packages,
            string[] warnings)
        {
            ProjectRoot = projectRoot;
            BuildOutputRoot = buildOutputRoot;
            BundledFileRoot = bundledFileRoot;
            Packages = packages;
            Warnings = warnings;
        }

        public string ProjectRoot { get; }
        public string BuildOutputRoot { get; }
        public string BundledFileRoot { get; }
        public YooAsset3PackageBuildPlan[] Packages { get; }
        public string[] Warnings { get; }
    }

    internal sealed class YooAsset3PackageBuildPlan
    {
        private const int YooAssetGeneratedChildPathReserve = 64;

        // ".yoo-stage-<32-hex transaction id>-<NNN>" is 47 characters plus one separator.
        internal const int YooAssetStagingDirectoryReserve = 48;
        private const string PublicationStageNameTemplate = ".yoo-stage-00000000000000000000000000000000-000";

        private readonly IBuildPipeline pipeline;

        public YooAsset3PackageBuildPlan(
            YooAssetPackageProfile profile,
            BuildParameters parameters,
            IBuildPipeline pipeline,
            string bundledCopyParams,
            string cryptographyAdapterId,
            string runtimeDecryptContractId)
        {
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
            Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
            this.pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
            BundledCopyParams = bundledCopyParams ?? string.Empty;
            CryptographyAdapterId = cryptographyAdapterId
                ?? throw new ArgumentNullException(nameof(cryptographyAdapterId));
            RuntimeDecryptContractId = runtimeDecryptContractId
                ?? throw new ArgumentNullException(nameof(runtimeDecryptContractId));
            BuildIdentityPolicy.ValidateBuildIdentifier(
                CryptographyAdapterId,
                "YooAsset cryptography adapter id");
            BuildIdentityPolicy.ValidateBuildIdentifier(
                RuntimeDecryptContractId,
                "YooAsset runtime decrypt contract id");
            OutputPackageDirectory = BuildPathPolicy.EnsureWin32MaxDirectoryPathBudget(
                System.IO.Path.GetFullPath(parameters.GetPackageOutputDirectory()),
                $"YooAsset package output directory '{parameters.PackageName}'",
                YooAssetStagingDirectoryReserve + 1 + YooAssetGeneratedChildPathReserve);
            BundledPackageDirectory = BuildPathPolicy.EnsureWin32MaxDirectoryPathBudget(
                System.IO.Path.GetFullPath(parameters.GetBundledRootDirectory()),
                $"YooAsset bundled package directory '{parameters.PackageName}'",
                YooAssetStagingDirectoryReserve + 1 + YooAssetGeneratedChildPathReserve);
            ValidateKnownArtifactPathBudgets(
                OutputPackageDirectory,
                parameters.PackageName,
                parameters.PackageVersion,
                "output");
            ValidateKnownArtifactPathBudgets(
                BundledPackageDirectory,
                parameters.PackageName,
                parameters.PackageVersion,
                "bundled");
        }

        public YooAssetPackageProfile Profile { get; }
        public BuildParameters Parameters { get; }
        public string PackageName => Parameters.PackageName;
        public string PackageVersion => Parameters.PackageVersion;
        public string OutputPackageDirectory { get; }
        public string BundledPackageDirectory { get; }
        public string BundledCopyParams { get; }
        public string CryptographyAdapterId { get; }
        public string RuntimeDecryptContractId { get; }

        public BuildResult Run()
        {
            EnsureStandaloneSubtargetCanBuild();
            return pipeline.Run(Parameters, true);
        }

        /// <summary>SBP silently rejects Dedicated Server subtarget without build support.</summary>
        private static void EnsureStandaloneSubtargetCanBuild()
        {
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            bool isStandaloneTarget = target == BuildTarget.StandaloneWindows
                || target == BuildTarget.StandaloneWindows64
                || target == BuildTarget.StandaloneLinux64
                || target == BuildTarget.StandaloneOSX;
            if (!isStandaloneTarget)
            {
                return;
            }

            if (GetSelectedStandaloneBuildSubtarget() == StandaloneBuildSubtarget.Server)
            {
                throw new InvalidOperationException(
                    "The Standalone build subtarget selected in Build Settings is Dedicated Server, and " +
                    "this editor does not have the Dedicated Server build support module installed. The " +
                    "Scriptable Build Pipeline rejects that state silently (it only surfaces as 'Unable " +
                    "to build with the current configuration, please check the Build Settings'). Switch " +
                    "the Standalone subtarget back to Client in Build Settings, or install 'Dedicated " +
                    "Server Build Support' for this editor version through Unity Hub, then run the " +
                    "build again.");
            }
        }

        /// <summary>Reads SBP's internal selected subtarget; falls back to the public value.</summary>
        private static StandaloneBuildSubtarget GetSelectedStandaloneBuildSubtarget()
        {
            System.Reflection.PropertyInfo property = typeof(EditorUserBuildSettings).GetProperty(
                "selectedStandaloneBuildSubtarget",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public
                    | System.Reflection.BindingFlags.Static);
            if (property != null && property.CanRead)
            {
                return (StandaloneBuildSubtarget)property.GetValue(null);
            }

            return EditorUserBuildSettings.standaloneBuildSubtarget;
        }

        private static void ValidateKnownArtifactPathBudgets(
            string directory,
            string packageName,
            string packageVersion,
            string role)
        {
            // Staged artifact paths are longer than their final paths.
            string parent = Path.GetDirectoryName(Path.GetFullPath(directory));
            string stagedDirectory = string.IsNullOrEmpty(parent)
                ? directory
                : Path.Combine(parent, PublicationStageNameTemplate);
            string[] fileNames =
            {
                YooAssetConfiguration.GetBuildReportFileName(packageName, packageVersion),
                YooAssetConfiguration.GetManifestBinaryFileName(packageName, packageVersion),
                YooAssetConfiguration.GetPackageHashFileName(packageName, packageVersion),
                YooAssetConfiguration.GetPackageVersionFileName(packageName)
            };
            foreach (string fileName in fileNames)
            {
                BuildPathPolicy.EnsureWin32MaxPathBudget(
                    Path.Combine(stagedDirectory, fileName),
                    $"YooAsset staged {role} package artifact '{fileName}'");
            }
        }
    }

    internal static class YooAsset3BuildParameterFactory
    {
        private const int ArchiveFileAlignment = 4;

        public static YooAsset3PackageBuildPlan Create(
            AssetContentBuildRequest request,
            YooAssetPackageProfile profile,
            string buildOutputRoot,
            string bundledFileRoot,
            string bundledCopyParams,
            string packageOutputDirectoryOverride = null,
            string bundledPackageDirectoryOverride = null)
        {
            YooAsset3CryptographyBinding cryptography =
                YooAsset3CryptographyRegistry.Resolve(request, profile);
            BuildParameters parameters;
            IBuildPipeline pipeline;

            switch (profile.buildPipeline)
            {
                case YooAssetBuildPipelineKind.Scriptable:
                    var scriptableParameters = new TransactionalScriptableBuildParameters(
                        packageOutputDirectoryOverride,
                        bundledPackageDirectoryOverride)
                    {
                        CompressOption = MapCompression(profile.compression),
                        BuiltinShadersBundleName = GetBuiltinShaderBundleName(profile.packageName),
                        MonoScriptsBundleName = GetMonoScriptsBundleName(profile.packageName)
                    };
                    parameters = scriptableParameters;
                    pipeline = new ScriptableBuildPipeline();
                    SetCommonParameters(
                        parameters,
                        request,
                        profile,
                        buildOutputRoot,
                        bundledFileRoot,
                        bundledCopyParams,
                        EBuildPipeline.ScriptableBuildPipeline,
                        EBundleType.AssetBundle,
                        cryptography);
                    break;

                case YooAssetBuildPipelineKind.RawFile:
                    parameters = new TransactionalRawFileBuildParameters(
                        packageOutputDirectoryOverride,
                        bundledPackageDirectoryOverride);
                    pipeline = new RawFileBuildPipeline();
                    SetCommonParameters(
                        parameters,
                        request,
                        profile,
                        buildOutputRoot,
                        bundledFileRoot,
                        bundledCopyParams,
                        EBuildPipeline.RawFileBuildPipeline,
                        EBundleType.RawBundle,
                        cryptography);
                    break;

                case YooAssetBuildPipelineKind.ArchiveFile:
                    parameters = new TransactionalArchiveFileBuildParameters(
                        packageOutputDirectoryOverride,
                        bundledPackageDirectoryOverride)
                    {
                        FileAlignment = ArchiveFileAlignment
                    };
                    pipeline = new ArchiveFileBuildPipeline();
                    SetCommonParameters(
                        parameters,
                        request,
                        profile,
                        buildOutputRoot,
                        bundledFileRoot,
                        bundledCopyParams,
                        EBuildPipeline.ArchiveFileBuildPipeline,
                        EBundleType.ArchiveBundle,
                        cryptography);
                    break;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(profile.buildPipeline),
                        profile.buildPipeline,
                        "Unsupported YooAsset build pipeline profile.");
            }

            return new YooAsset3PackageBuildPlan(
                profile,
                parameters,
                pipeline,
                bundledCopyParams,
                cryptography.AdapterId,
                cryptography.RuntimeDecryptContractId);
        }

        private static void SetCommonParameters(
            BuildParameters parameters,
            AssetContentBuildRequest request,
            YooAssetPackageProfile profile,
            string buildOutputRoot,
            string bundledFileRoot,
            string bundledCopyParams,
            EBuildPipeline pipeline,
            EBundleType bundleType,
            YooAsset3CryptographyBinding cryptography)
        {
            if (cryptography == null)
            {
                throw new ArgumentNullException(nameof(cryptography));
            }

            parameters.BuildOutputRoot = buildOutputRoot;
            parameters.BundledFileRoot = bundledFileRoot;
            parameters.BuildPipeline = pipeline.ToString();
            parameters.BuildBundleType = (int)bundleType;
            parameters.BuildTarget = request.BuildTarget;
            parameters.PackageName = profile.packageName;
            parameters.PackageVersion = YooAssetBuildTokenPolicy.ResolvePackageVersion(
                request.PackageVersion,
                profile);
            parameters.PackageNote = profile.packageNote.Trim();

            // YooAsset's cache clear deletes every historical package version.
            parameters.ClearBuildCacheFiles = false;

            parameters.UseAssetDependencyDB = profile.useAssetDependencyDatabase;
            parameters.EnableSharePackRule = profile.enableSharePackRule;
            parameters.VerifyBuildingResult = profile.verifyBuildingResult;
            parameters.FileNameStyle = MapFileNameStyle(profile.fileNameStyle);
            parameters.BundledCopyOption = MapBundledCopyOption(profile.bundledCopyOption);
            parameters.BundledCopyParams = bundledCopyParams;

            ApplyCryptographyServices(parameters, cryptography);
        }

        internal static void ApplyCryptographyServices(
            BuildParameters parameters,
            YooAsset3CryptographyBinding cryptography)
        {
            if (parameters == null)
            {
                throw new ArgumentNullException(nameof(parameters));
            }

            if (cryptography == null)
            {
                throw new ArgumentNullException(nameof(cryptography));
            }

            parameters.BundleEncryptor = cryptography.BundleEncryptor;
            parameters.ManifestEncryptor = cryptography.ManifestEncryptor;
            parameters.ManifestDecryptor = cryptography.ManifestDecryptor;
        }

        private static string GetBuiltinShaderBundleName(string packageName)
        {
            bool uniqueBundleName = BundleCollectorSettingData.Setting.UniqueBundleName;
            BundlePackRuleResult packRuleResult = DefaultBundlePackRule.CreateShadersPackRuleResult();
            return packRuleResult.GetBundleName(packageName, uniqueBundleName);
        }

        // Without an explicit bundle, SBP distributes MonoScripts across shared bundles.
        private static string GetMonoScriptsBundleName(string packageName)
        {
            bool uniqueBundleName = BundleCollectorSettingData.Setting.UniqueBundleName;
            BundlePackRuleResult packRuleResult = DefaultBundlePackRule.CreateMonosPackRuleResult();
            return packRuleResult.GetBundleName(packageName, uniqueBundleName);
        }

        private static ECompressOption MapCompression(YooAssetCompression compression)
        {
            switch (compression)
            {
                case YooAssetCompression.Uncompressed:
                    return ECompressOption.Uncompressed;
                case YooAssetCompression.LZMA:
                    return ECompressOption.LZMA;
                case YooAssetCompression.LZ4:
                    return ECompressOption.LZ4;
                default:
                    throw new ArgumentOutOfRangeException(nameof(compression), compression, "Unsupported compression profile.");
            }
        }

        private static EFileNameStyle MapFileNameStyle(YooAssetFileNameStyle fileNameStyle)
        {
            switch (fileNameStyle)
            {
                case YooAssetFileNameStyle.HashName:
                    return EFileNameStyle.HashName;
                case YooAssetFileNameStyle.BundleName:
                    return EFileNameStyle.BundleName;
                case YooAssetFileNameStyle.BundleNameAndHash:
                    return EFileNameStyle.BundleName_HashName;
                default:
                    throw new ArgumentOutOfRangeException(nameof(fileNameStyle), fileNameStyle, "Unsupported file-name style.");
            }
        }

        private static EBundledCopyOption MapBundledCopyOption(YooAssetBundledCopyOption copyOption)
        {
            switch (copyOption)
            {
                case YooAssetBundledCopyOption.None:
                    return EBundledCopyOption.None;
                case YooAssetBundledCopyOption.ClearAndCopyAll:
                    return EBundledCopyOption.ClearAndCopyAll;
                case YooAssetBundledCopyOption.ClearAndCopyByTags:
                    return EBundledCopyOption.ClearAndCopyByTags;
                case YooAssetBundledCopyOption.OnlyCopyAll:
                    return EBundledCopyOption.OnlyCopyAll;
                case YooAssetBundledCopyOption.OnlyCopyByTags:
                    return EBundledCopyOption.OnlyCopyByTags;
                default:
                    throw new ArgumentOutOfRangeException(nameof(copyOption), copyOption, "Unsupported bundled-copy option.");
            }
        }

        private sealed class TransactionalScriptableBuildParameters : ScriptableBuildParameters
        {
            private readonly string packageOutputDirectoryOverride;
            private readonly string bundledPackageDirectoryOverride;

            public TransactionalScriptableBuildParameters(string packageOutput, string bundledOutput)
            {
                packageOutputDirectoryOverride = NormalizeOverride(packageOutput);
                bundledPackageDirectoryOverride = NormalizeOverride(bundledOutput);
            }

            protected override string GetPackageOutputDirectoryCore()
            {
                return packageOutputDirectoryOverride.Length == 0
                    ? base.GetPackageOutputDirectoryCore()
                    : packageOutputDirectoryOverride;
            }

            protected override string GetBundledRootDirectoryCore()
            {
                return bundledPackageDirectoryOverride.Length == 0
                    ? base.GetBundledRootDirectoryCore()
                    : bundledPackageDirectoryOverride;
            }
        }

        private sealed class TransactionalRawFileBuildParameters : RawFileBuildParameters
        {
            private readonly string packageOutputDirectoryOverride;
            private readonly string bundledPackageDirectoryOverride;

            public TransactionalRawFileBuildParameters(string packageOutput, string bundledOutput)
            {
                packageOutputDirectoryOverride = NormalizeOverride(packageOutput);
                bundledPackageDirectoryOverride = NormalizeOverride(bundledOutput);
            }

            protected override string GetPackageOutputDirectoryCore()
            {
                return packageOutputDirectoryOverride.Length == 0
                    ? base.GetPackageOutputDirectoryCore()
                    : packageOutputDirectoryOverride;
            }

            protected override string GetBundledRootDirectoryCore()
            {
                return bundledPackageDirectoryOverride.Length == 0
                    ? base.GetBundledRootDirectoryCore()
                    : bundledPackageDirectoryOverride;
            }
        }

        private sealed class TransactionalArchiveFileBuildParameters : ArchiveFileBuildParameters
        {
            private readonly string packageOutputDirectoryOverride;
            private readonly string bundledPackageDirectoryOverride;

            public TransactionalArchiveFileBuildParameters(string packageOutput, string bundledOutput)
            {
                packageOutputDirectoryOverride = NormalizeOverride(packageOutput);
                bundledPackageDirectoryOverride = NormalizeOverride(bundledOutput);
            }

            protected override string GetPackageOutputDirectoryCore()
            {
                return packageOutputDirectoryOverride.Length == 0
                    ? base.GetPackageOutputDirectoryCore()
                    : packageOutputDirectoryOverride;
            }

            protected override string GetBundledRootDirectoryCore()
            {
                return bundledPackageDirectoryOverride.Length == 0
                    ? base.GetBundledRootDirectoryCore()
                    : bundledPackageDirectoryOverride;
            }
        }

        private static string NormalizeOverride(string path)
        {
            return string.IsNullOrWhiteSpace(path) ? string.Empty : Path.GetFullPath(path);
        }
    }
}
