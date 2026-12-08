using System;
using System.Collections.Generic;
using System.IO;

namespace Build.Pipeline.Editor
{
    [AssetContentAdapterRegistration(AddressablesBuildConfiguration.ProviderIdValue)]
    public sealed class AddressablesContentBuildAdapter :
        IAssetContentBuildAdapter,
        IAssetContentBuildOutputClaimProvider,
        IAssetContentPlayerBuildSessionFactory
    {
        internal const string PlayerSessionKey = "addressables-player-session";

        public string ProviderId => AddressablesBuildConfiguration.ProviderIdValue;
        public string ExclusivePlayerSessionKey => PlayerSessionKey;

        internal static string ResolvePackageVersion(
            string defaultPackageVersion,
            AddressablesBuildConfiguration configuration)
        {
            if (configuration == null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            string packageVersion = string.IsNullOrWhiteSpace(
                configuration.packageVersionOverride)
                ? defaultPackageVersion
                : configuration.packageVersionOverride.Trim();
            BuildIdentityPolicy.ValidatePackageVersion(
                packageVersion,
                "Addressables PackageVersion");
            return packageVersion;
        }

        public IReadOnlyList<string> GetExclusiveOutputPaths(
            AssetContentBuildRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (!(request.Configuration is AddressablesBuildConfiguration config))
            {
                throw new InvalidOperationException(
                    "AddressablesBuildConfiguration is required for output claims.");
            }

            if (!config.copyToOutputDirectory)
            {
                return Array.Empty<string>();
            }

            string configuredOutput =
                AddressablesBuilder.ResolveConfiguredPublicationDirectory(
                    request.InvocationId,
                    config.buildOutputDirectory);
            string root = BuildPathPolicy.ResolveBuildRoot(
                request.ProjectRoot,
                configuredOutput);
            return new[] { Path.Combine(root, request.BuildTarget.ToString()) };
        }

        public AssetContentBuildResult Validate(AssetContentBuildRequest request)
        {
            if (!(request.Configuration is AddressablesBuildConfiguration config))
            {
                return AssetContentBuildResult.Failure(ProviderId, "Addressables", request.PackageVersion, "Preflight", "AddressablesBuildConfiguration is required.");
            }

            string packageVersion;
            try
            {
                packageVersion = ResolvePackageVersion(
                    request.PackageVersion,
                    config);
            }
            catch (ArgumentException exception)
            {
                return AssetContentBuildResult.Failure(
                    ProviderId,
                    "Addressables",
                    request.PackageVersion,
                    "Preflight",
                    exception.Message);
            }

            if (ReflectionCache.GetType("UnityEditor.AddressableAssets.Settings.AddressableAssetSettings") == null)
            {
                return AssetContentBuildResult.Failure(
                    ProviderId,
                    "Addressables",
                    packageVersion,
                    "Preflight",
                    "Addressables package is not installed or its supported editor API is unavailable.");
            }

            string integrationError = AddressablesVersionBuildProcessor.ValidateSupport(
                request.Incrementality);
            if (!string.IsNullOrEmpty(integrationError))
            {
                return AssetContentBuildResult.Failure(
                    ProviderId,
                    "Addressables",
                    packageVersion,
                    "Preflight",
                    integrationError);
            }

            string contentBuildError = AddressablesBuilder.ValidateContentBuildConfiguration(
                request,
                config);
            if (!string.IsNullOrEmpty(contentBuildError))
            {
                return AssetContentBuildResult.Failure(
                    ProviderId,
                    "Addressables",
                    packageVersion,
                    "Preflight",
                    contentBuildError);
            }

            string publicationError = AddressablesBuilder.ValidatePublicationConfiguration(
                request.InvocationId,
                config,
                request.ProjectRoot);
            if (!string.IsNullOrEmpty(publicationError))
            {
                return AssetContentBuildResult.Failure(
                    ProviderId,
                    "Addressables",
                    packageVersion,
                    "Preflight",
                    $"Addressables publication configuration is unsafe: {publicationError}");
            }

            return AssetContentBuildResult.Success(
                ProviderId,
                "Addressables",
                packageVersion);
        }

        public AssetContentBuildOperation Build(AssetContentBuildRequest request)
        {
            var config = (AddressablesBuildConfiguration)request.Configuration;
            string packageVersion = request.PackageVersion;
            IBuildDeferredPublication publication = null;
            try
            {
                packageVersion = ResolvePackageVersion(
                    request.PackageVersion,
                    config);
                publication = AddressablesBuilder.Build(
                    request.InvocationId,
                    request.BuildTarget,
                    packageVersion,
                    config,
                    request.Incrementality);

                string outputDirectory = null;
                string reportPath = null;
                var artifacts = new List<string>();
                if (config.copyToOutputDirectory)
                {
                    string configuredOutput =
                        AddressablesBuilder.ResolveConfiguredPublicationDirectory(
                            request.InvocationId,
                            config.buildOutputDirectory);
                    string root = BuildPathPolicy.ResolveBuildRoot(request.ProjectRoot, configuredOutput);
                    outputDirectory = Path.Combine(root, request.BuildTarget.ToString());
                    string playerDataDirectory = Path.Combine(outputDirectory, "PlayerData");
                    reportPath = Path.Combine(outputDirectory, "AddressablesArtifacts.json");
                    artifacts.Add(playerDataDirectory);
                    string remoteDirectory = Path.Combine(outputDirectory, "RemoteContent");
                    if (config.buildRemoteCatalog)
                    {
                        artifacts.Add(remoteDirectory);
                    }

                    artifacts.Add(Path.Combine(outputDirectory, "BuildMetadata"));
                    artifacts.Add(reportPath);
                }

                return new AssetContentBuildOperation(
                    new[]
                    {
                        AssetContentBuildResult.Success(
                            ProviderId,
                            "Addressables",
                            packageVersion,
                            outputDirectory,
                            reportPath: reportPath,
                            producedArtifacts: artifacts)
                    },
                    publication);
            }
            catch (Exception exception)
            {
                Exception failure = exception;
                if (publication != null)
                {
                    try
                    {
                        publication.Dispose();
                    }
                    catch (Exception disposeException)
                    {
                        failure = new AggregateException(
                            "Addressables preparation failed and staged publication rollback did not complete.",
                            exception,
                            disposeException);
                    }
                }

                return new AssetContentBuildOperation(
                    new[]
                    {
                        AssetContentBuildResult.Failure(
                            ProviderId,
                            "Addressables",
                            packageVersion,
                            "AddressablesBuilder.Build",
                            failure.Message,
                            failure.ToString())
                    });
            }
        }

        public IReadOnlyList<string> ValidatePlayerBuild(AssetContentBuildRequest request)
        {
            var errors = new List<string>();
            if (request == null)
            {
                errors.Add("Addressables Player build request is required.");
                return errors;
            }

            if (!(request.Configuration is AddressablesBuildConfiguration config))
            {
                errors.Add("AddressablesBuildConfiguration is required for the Player build session.");
                return errors;
            }

            try
            {
                ResolvePackageVersion(request.PackageVersion, config);
            }
            catch (ArgumentException exception)
            {
                errors.Add(exception.Message);
            }

            if (request.Incrementality == BuildIncrementality.Incremental)
            {
                errors.Add(
                    "Addressables Content Update output cannot feed a Player build. " +
                    "Run the Incremental asset-content invocation without the player step, or use Clean to build a new Player baseline.");
            }

            string integrationError = AddressablesVersionBuildProcessor.ValidateSupport(
                request.Incrementality);
            if (!string.IsNullOrEmpty(integrationError))
            {
                errors.Add(integrationError);
            }

            return errors;
        }

        public IDisposable BeginPlayerBuild(AssetContentBuildRequest request)
        {
            IReadOnlyList<string> errors = ValidatePlayerBuild(request);
            if (errors.Count > 0)
            {
                throw new InvalidOperationException(
                    "Addressables Player build preflight failed: " + string.Join("; ", errors));
            }

            AddressablesBuildConfiguration configuration =
                (AddressablesBuildConfiguration)request.Configuration;
            string packageVersion = ResolvePackageVersion(
                request.PackageVersion,
                configuration);
            return AddressablesVersionBuildProcessor.BeginSession(
                request.BuildTarget,
                packageVersion);
        }
    }
}
