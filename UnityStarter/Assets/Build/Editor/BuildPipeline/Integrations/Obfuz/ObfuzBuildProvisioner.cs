using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Applies an Obfuz provisioning profile to run-scoped SecretSettings and
    /// generates the runtime key files before any build invocation executes.
    /// </summary>
    internal sealed class ObfuzBuildProvisioner : IBuildPreflightProvisioner
    {
        private const string DebugFlag = "<color=cyan>[Obfuz]</color>";
        private const int ExpectedSecretKeyLength = 1024;

        public string ProvisionerId => "obfuz-provisioning";

        public IReadOnlyList<string> Validate(BuildExecutionContext context)
        {
            ObfuzPlayerBuildExtensionConfiguration configuration =
                ResolveConfiguration(context);
            if (configuration == null
                || configuration.ProvisioningProfile == null)
            {
                return Array.Empty<string>();
            }

            var errors = new List<string>();
            ObfuzProvisioningProfile profile =
                configuration.ProvisioningProfile;
            if (!ObfuzIntegrator.IsBaseObfuzAvailable())
            {
                errors.Add(
                    "The Obfuz provisioning profile is assigned, but compatible " +
                    "Obfuz settings APIs are unavailable.");
                return errors;
            }

            string profilePath = AssetDatabase.GetAssetPath(profile)?
                .Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(profilePath)
                || !profilePath.StartsWith("Assets/", StringComparison.Ordinal)
                || !ReferenceEquals(
                    AssetDatabase.LoadMainAssetAtPath(profilePath),
                    profile))
            {
                errors.Add(
                    "The Obfuz provisioning profile must be a persistent main " +
                    ".asset below Assets.");
            }

            errors.AddRange(profile.ValidateConfiguration());
            bool allowPersistedFallback = AllowsPersistedSecrets(
                context.Request.Purpose);
            bool secretsResolved = profile.TryResolveEnvironmentSecrets(
                allowPersistedFallback,
                Environment.GetEnvironmentVariable,
                out bool useEnvironmentVariables,
                out _,
                out _,
                out string resolutionError);
            if (!secretsResolved)
            {
                errors.Add(resolutionError);
            }

            ObfuzSecretSettingsSnapshot settings =
                ObfuzIntegrator.CaptureSecretSettingsSnapshot();
            errors.AddRange(ValidateSecretFileConfiguration(
                context.Request.ProjectRoot,
                settings));
            if (secretsResolved
                && useEnvironmentVariables
                && settings.AssembliesUsingDynamicSecretKeys.Any(
                    assemblyName => !string.IsNullOrWhiteSpace(assemblyName))
                && !profile.RequireDynamicSecret)
            {
                errors.Add(
                    "Obfuz assemblies use dynamic secret keys, but the " +
                    $"provisioning profile '{profile.ProfileId}' does not " +
                    "require a dynamic secret environment variable.");
            }

            if (!ObfuzIntegrator.TryVerifyEncryptionVMConfiguration(
                    out string vmError))
            {
                errors.Add(vmError);
            }

            return errors;
        }

        public IDisposable Begin(BuildExecutionContext context)
        {
            ObfuzPlayerBuildExtensionConfiguration configuration =
                ResolveConfiguration(context);
            ObfuzProvisioningProfile profile =
                configuration?.ProvisioningProfile;
            if (profile == null)
            {
                return null;
            }

            bool allowPersistedFallback = AllowsPersistedSecrets(
                context.Request.Purpose);
            if (!profile.TryResolveEnvironmentSecrets(
                    allowPersistedFallback,
                    Environment.GetEnvironmentVariable,
                    out bool useEnvironmentVariables,
                    out string staticSecretSeed,
                    out string dynamicSecretSeed,
                    out string error))
            {
                throw new InvalidOperationException(error);
            }

            ObfuzSecretSettingsSnapshot settings =
                ObfuzIntegrator.CaptureSecretSettingsSnapshot();
            var files = new List<SecretFileBackup>
            {
                SecretFileBackup.Capture(
                    context.Request.ProjectRoot,
                    settings.StaticSecretOutputPath),
                SecretFileBackup.Capture(
                    context.Request.ProjectRoot,
                    settings.DynamicSecretOutputPath),
            };

            var scope = new ProvisioningScope(settings, files);
            try
            {
                if (useEnvironmentVariables)
                {
                    ObfuzIntegrator.ApplySecretSeeds(
                        staticSecretSeed,
                        dynamicSecretSeed);
                }

                ObfuzIntegrator.GenerateSecretKeyFiles();
                byte[] staticSecretKey = ImportAndValidateSecretKeyFile(
                    context.Request.ProjectRoot,
                    settings.StaticSecretOutputPath);
                byte[] dynamicSecretKey = null;
                if (!string.IsNullOrWhiteSpace(settings.DynamicSecretOutputPath))
                {
                    dynamicSecretKey = ImportAndValidateSecretKeyFile(
                        context.Request.ProjectRoot,
                        settings.DynamicSecretOutputPath);
                }

                string source = useEnvironmentVariables
                    ? "environment"
                    : "persisted";
                Debug.Log(
                    $"{DebugFlag} Provisioned profile '{profile.ProfileId}' " +
                    $"from {source}. StaticKeyFingerprint=" +
                    $"{ComputeFingerprint(staticSecretKey)}, " +
                    $"DynamicKeyFingerprint=" +
                    $"{ComputeFingerprint(dynamicSecretKey)}.");
                return scope;
            }
            catch
            {
                scope.Dispose();
                throw;
            }
        }

        private static ObfuzPlayerBuildExtensionConfiguration ResolveConfiguration(
            BuildExecutionContext context)
        {
            if (context == null)
            {
                return null;
            }

            ObfuzPlayerBuildExtensionConfiguration selected = null;
            IReadOnlyList<CompiledBuildStep> plan = context.Plan;
            for (int index = 0; index < plan.Count; index++)
            {
                CompiledBuildStep compiled = plan[index];
                if (!compiled.IsApplicable
                    || !string.Equals(
                        compiled.Invocation.StepTypeId,
                        BuildStepTypeIds.Player,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var selection =
                    compiled.Invocation.Configuration as PlayerBuildExtensionSelection;
                if (selection == null)
                {
                    continue;
                }

                IReadOnlyList<PlayerBuildExtensionConfiguration> extensions =
                    selection.Extensions;
                for (int extensionIndex = 0;
                     extensionIndex < extensions.Count;
                     extensionIndex++)
                {
                    if (!(extensions[extensionIndex]
                          is ObfuzPlayerBuildExtensionConfiguration obfuz))
                    {
                        continue;
                    }

                    if (selected != null)
                    {
                        throw new InvalidOperationException(
                            "The build plan selects more than one Obfuz Player extension configuration.");
                    }

                    selected = obfuz;
                }
            }

            return selected;
        }

        private static bool AllowsPersistedSecrets(BuildPurpose purpose)
        {
            return purpose == BuildPurpose.Development
                || purpose == BuildPurpose.LocalReleasePreview;
        }

        private static byte[] ImportAndValidateSecretKeyFile(
            string projectRoot,
            string assetPath)
        {
            string absolutePath = ResolveSecretKeyPath(
                projectRoot,
                assetPath,
                "Obfuz secret key",
                out string normalized);
            if (!File.Exists(absolutePath))
            {
                throw new FileNotFoundException(
                    $"Obfuz secret key file was not generated at '{normalized}'.",
                    absolutePath);
            }

            byte[] bytes = File.ReadAllBytes(absolutePath);
            if (bytes.Length != ExpectedSecretKeyLength)
            {
                throw new InvalidOperationException(
                    $"Obfuz secret key file '{normalized}' must contain exactly " +
                    $"{ExpectedSecretKeyLength} bytes.");
            }

            AssetDatabase.ImportAsset(
                normalized,
                ImportAssetOptions.ForceSynchronousImport);
            return bytes;
        }

        internal static string ResolveSecretKeyPath(
            string projectRoot,
            string assetPath,
            string label,
            out string normalizedAssetPath)
        {
            normalizedAssetPath = assetPath?.Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(normalizedAssetPath)
                || !normalizedAssetPath.StartsWith(
                    "Assets/",
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Obfuz secret key output paths must be project-relative Assets paths.");
            }

            string normalizedLabel = string.IsNullOrWhiteSpace(label)
                ? "Obfuz secret key"
                : label;
            BuildPathPolicy.ValidatePortableProjectRelativePath(
                normalizedAssetPath,
                normalizedLabel);
            if (!normalizedAssetPath.EndsWith(
                    ".bytes",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"{normalizedLabel} must use the .bytes extension.");
            }

            string parentRelativePath = Path.GetDirectoryName(
                    normalizedAssetPath)?
                .Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(parentRelativePath))
            {
                throw new InvalidOperationException(
                    $"{normalizedLabel} must be stored in a child directory below Assets.");
            }

            string parentDirectory =
                BuildPathPolicy.ResolveGeneratedAssetsDirectory(
                    projectRoot,
                    parentRelativePath);
            string fileName = Path.GetFileName(normalizedAssetPath);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                throw new InvalidOperationException(
                    $"{normalizedLabel} must identify a file.");
            }

            return BuildPathPolicy.EnsureWin32MaxPathBudget(
                Path.Combine(parentDirectory, fileName),
                normalizedLabel);
        }

        private static IReadOnlyList<string> ValidateSecretFileConfiguration(
            string projectRoot,
            ObfuzSecretSettingsSnapshot settings)
        {
            var errors = new List<string>();
            string staticPath = ValidateSecretFilePair(
                projectRoot,
                settings.StaticSecretOutputPath,
                "Obfuz static secret key",
                errors);
            string dynamicPath = ValidateSecretFilePair(
                projectRoot,
                settings.DynamicSecretOutputPath,
                "Obfuz dynamic secret key",
                errors);
            if (!string.IsNullOrEmpty(staticPath)
                && !string.IsNullOrEmpty(dynamicPath))
            {
                StringComparison comparison =
                    Path.DirectorySeparatorChar == '\\'
                        ? StringComparison.OrdinalIgnoreCase
                        : StringComparison.Ordinal;
                if (string.Equals(
                        staticPath,
                        dynamicPath,
                        comparison))
                {
                    errors.Add(
                        "Obfuz static and dynamic secret key output paths must be different.");
                }
            }

            return errors;
        }

        private static string ValidateSecretFilePair(
            string projectRoot,
            string assetPath,
            string label,
            ICollection<string> errors)
        {
            try
            {
                string absolutePath = ResolveSecretKeyPath(
                    projectRoot,
                    assetPath,
                    label,
                    out string normalized);
                string parentDirectory = Path.GetDirectoryName(absolutePath);
                if (string.IsNullOrWhiteSpace(parentDirectory)
                    || !Directory.Exists(parentDirectory))
                {
                    errors.Add(
                        $"{label} output directory must already exist below " +
                        $"Assets. Create and commit it before provisioning: " +
                        $"'{Path.GetDirectoryName(normalized)?.Replace('\\', '/')}'.");
                    return null;
                }

                bool hasKeyFile = File.Exists(absolutePath);
                bool hasMetaFile = File.Exists(absolutePath + ".meta");
                if (hasKeyFile != hasMetaFile)
                {
                    errors.Add(
                        $"{label} must have a matching .bytes/.meta pair. " +
                        $"Repair or remove both files before provisioning: '{normalized}'.");
                    return null;
                }

                if (hasKeyFile
                    && new FileInfo(absolutePath).Length != ExpectedSecretKeyLength)
                {
                    errors.Add(
                        $"{label} must contain exactly " +
                        $"{ExpectedSecretKeyLength} bytes: '{normalized}'.");
                    return null;
                }

                return absolutePath;
            }
            catch (Exception exception) when (
                !(exception is OutOfMemoryException))
            {
                errors.Add($"{label}: {exception.Message}");
                return null;
            }
        }

        private static string ComputeFingerprint(byte[] bytes)
        {
            if (bytes == null)
            {
                return "none";
            }

            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(bytes);
                var builder = new System.Text.StringBuilder(16);
                for (int index = 0; index < 8; index++)
                {
                    builder.Append(hash[index].ToString(
                        "x2",
                        System.Globalization.CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }

        private sealed class ProvisioningScope : IDisposable
        {
            private readonly ObfuzSecretSettingsSnapshot settings;
            private readonly IReadOnlyList<SecretFileBackup> files;
            private bool disposed;

            internal ProvisioningScope(
                ObfuzSecretSettingsSnapshot settings,
                IReadOnlyList<SecretFileBackup> files)
            {
                this.settings = settings
                    ?? throw new ArgumentNullException(nameof(settings));
                this.files = files
                    ?? throw new ArgumentNullException(nameof(files));
            }

            public void Dispose()
            {
                if (disposed)
                {
                    return;
                }

                disposed = true;
                Exception failure = null;
                try
                {
                    ObfuzIntegrator.RestoreSecretSeeds(settings);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }

                for (int index = files.Count - 1; index >= 0; index--)
                {
                    try
                    {
                        files[index].Restore();
                    }
                    catch (Exception exception)
                    {
                        failure = failure == null
                            ? exception
                            : new AggregateException(
                                "Obfuz key-file restoration failed.",
                                failure,
                                exception);
                    }
                }

                if (files.Any(file => !string.IsNullOrEmpty(file.AssetPath)))
                {
                    AssetDatabase.Refresh(
                        ImportAssetOptions.ForceSynchronousImport);
                }

                if (failure != null)
                {
                    throw new InvalidOperationException(
                        "Obfuz provisioning could not restore one or more " +
                        "run-scoped settings or key files.",
                        failure);
                }
            }
        }

        private sealed class SecretFileBackup
        {
            private SecretFileBackup(
                string assetPath,
                string absolutePath,
                byte[] bytes,
                byte[] metaBytes)
            {
                AssetPath = assetPath;
                AbsolutePath = absolutePath;
                Bytes = bytes;
                MetaBytes = metaBytes;
            }

            internal string AssetPath { get; }
            internal string AbsolutePath { get; }
            internal byte[] Bytes { get; }
            private byte[] MetaBytes { get; }

            internal static SecretFileBackup Capture(
                string projectRoot,
                string assetPath)
            {
                string absolutePath = ResolveSecretKeyPath(
                    projectRoot,
                    assetPath,
                    "Obfuz secret key",
                    out string normalized);
                byte[] bytes = File.Exists(absolutePath)
                    ? File.ReadAllBytes(absolutePath)
                    : null;
                string metaPath = absolutePath + ".meta";
                byte[] metaBytes = File.Exists(metaPath)
                    ? File.ReadAllBytes(metaPath)
                    : null;
                if ((bytes == null) != (metaBytes == null))
                {
                    throw new InvalidOperationException(
                        "Obfuz secret key files must have matching .bytes and .meta files.");
                }

                if (bytes != null && bytes.Length != ExpectedSecretKeyLength)
                {
                    throw new InvalidOperationException(
                        $"Obfuz secret key file '{normalized}' must contain exactly " +
                        $"{ExpectedSecretKeyLength} bytes.");
                }

                return new SecretFileBackup(
                    normalized,
                    absolutePath,
                    bytes,
                    metaBytes);
            }

            internal void Restore()
            {
                if (string.IsNullOrEmpty(AssetPath))
                {
                    return;
                }

                RestoreFile(AbsolutePath, Bytes);
                RestoreFile(AbsolutePath + ".meta", MetaBytes);
            }

            private static void RestoreFile(string path, byte[] bytes)
            {
                if (bytes == null)
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }

                    return;
                }

                string parent = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(parent))
                {
                    Directory.CreateDirectory(parent);
                }

                File.WriteAllBytes(path, bytes);
            }
        }
    }
}
