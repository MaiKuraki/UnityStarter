using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Build.Pipeline.Integrations.Obfuz.Runtime;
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
        private const string StaticSecretKeyExtension = ".bytes";

        public string ProvisionerId => "obfuz-provisioning";

        public IReadOnlyList<string> Validate(BuildExecutionContext context)
        {
            ObfuzBuildPlanResolution resolution =
                ObfuzBuildPlanResolver.Resolve(context);
            var errors = new List<string>(resolution.Errors);
            ObfuzBuildPlan plan = resolution.Plan;
            if (plan == null)
            {
                return errors;
            }

            if (!ObfuzIntegrator.IsBaseObfuzAvailable())
            {
                errors.Add(
                    "Obfuz provisioning: an Obfuz build policy is active, but " +
                    "compatible Obfuz settings APIs are unavailable. Install a " +
                    "supported com.code-philosophy.obfuz version or remove the " +
                    "Obfuz policy from the selected invocations.");
                return errors;
            }

            ObfuzProvisioningProfile profile = plan.ProvisioningProfile;
            bool validatesProvisioning =
                plan.RequiresAnyObfuscation && profile != null;
            string profilePath = !validatesProvisioning
                ? null
                : AssetDatabase.GetAssetPath(profile)?.Replace('\\', '/');
            if (validatesProvisioning
                && (string.IsNullOrWhiteSpace(profilePath)
                    || !profilePath.StartsWith(
                        "Assets/",
                        StringComparison.Ordinal)
                    || !ReferenceEquals(
                        AssetDatabase.LoadMainAssetAtPath(profilePath),
                        profile)))
            {
                errors.Add(
                    "Obfuz provisioning: the provisioning profile is not a " +
                    "persistent main .asset below Assets. Store it as a " +
                    "main asset and reference it from the Obfuz policy.");
            }

            if (validatesProvisioning)
            {
                errors.AddRange(profile.ValidateConfiguration());
            }

            if (plan.RequiresAnyObfuscation)
            {
                ObfuzSecretSettingsSnapshot settings =
                    ObfuzIntegrator.CaptureSecretSettingsSnapshot();
                errors.AddRange(ValidateSecretFileConfiguration(
                    context.Request.ProjectRoot,
                    settings,
                    requireExistingFiles: profile == null));
                bool hasDynamicScope =
                    settings.AssembliesUsingDynamicSecretKeys != null
                    && settings.AssembliesUsingDynamicSecretKeys.Length > 0;
                if (hasDynamicScope
                    && string.IsNullOrWhiteSpace(
                        plan.Policy.DynamicKeyPackageOutputPath))
                {
                    errors.Add(
                        "Obfuz provisioning: dynamic secret assemblies are " +
                        "configured but the policy declares no dynamic-key " +
                        "package output path. Set DynamicKeyPackageOutputPath " +
                        "to a path below the build root.");
                }

                if (profile != null)
                {
                    bool secretsResolved =
                        profile.TryResolveEnvironmentSecrets(
                            AllowsPersistedSecrets(
                                context.Request.Purpose),
                            Environment.GetEnvironmentVariable,
                            out bool useEnvironmentVariables,
                            out _,
                            out _,
                            out string resolutionError);
                    if (!secretsResolved)
                    {
                        errors.Add(resolutionError);
                    }
                    else if (useEnvironmentVariables
                             && settings.AssembliesUsingDynamicSecretKeys.Any(
                                 assemblyName =>
                                     !string.IsNullOrWhiteSpace(assemblyName))
                             && !profile.RequireDynamicSecret)
                    {
                        errors.Add(
                            "Obfuz provisioning: assemblies use dynamic secret " +
                            $"keys, but provisioning profile '{profile.ProfileId}' " +
                            "does not require a dynamic secret environment " +
                            "variable. Enable RequireDynamicSecret on the profile " +
                            "or stop using dynamic secret keys.");
                    }
                }

                if (!ObfuzIntegrator.TryVerifyEncryptionVMConfiguration(
                        out string vmError))
                {
                    errors.Add(vmError);
                }
            }

            return errors;
        }

        public IDisposable Begin(BuildExecutionContext context)
        {
            ObfuzBuildPlanResolution resolution =
                ObfuzBuildPlanResolver.Resolve(context);
            if (resolution.Errors.Count > 0)
            {
                throw new InvalidOperationException(
                    string.Join(Environment.NewLine, resolution.Errors));
            }

            ObfuzBuildPlan plan = resolution.Plan;
            if (plan == null)
            {
                return null;
            }

            ObfuzBuildSettingsSnapshot buildSettings =
                ObfuzIntegrator.CaptureBuildSettingsSnapshot();
            ObfuzAssemblySettingsSnapshot assemblySettings =
                ObfuzIntegrator.CaptureAssemblySettingsSnapshot();
            ObfuzSecretSettingsSnapshot secretSettings = null;
            var files = new List<SecretFileBackup>();
            var scope = new ProvisioningScope(
                buildSettings,
                assemblySettings,
                secretSettings,
                files);
            byte[] staticSecretKey = null;
            byte[] dynamicSecretKey = null;
            byte[] dynamicKeyPackage = null;
            IBuildDeferredPublication packagePublication = null;
            try
            {
                ObfuzIntegrator.ApplyBuildPipelineEnabled(
                    plan.PlayerObfuscationEnabled);
                ObfuzIntegrator.ApplyPassPreset(plan.PassPreset);
                if (plan.HotUpdateObfuscationEnabled)
                {
                    ObfuzIntegrator.ApplyAdditionalObfuscatedAssemblies(
                        plan.HotUpdateAssemblyNames);
                }

                ObfuzProvisioningProfile profile = plan.ProvisioningProfile;
                string provisioningSource = "manual";
                string dynamicKeyId = "none";
                if (plan.RequiresAnyObfuscation)
                {
                    secretSettings =
                        ObfuzIntegrator.CaptureSecretSettingsSnapshot();
                    scope = new ProvisioningScope(
                        buildSettings,
                        assemblySettings,
                        secretSettings,
                        files);
                }

                if (plan.RequiresProvisioning)
                {
                    if (!profile.TryResolveEnvironmentSecrets(
                            AllowsPersistedSecrets(context.Request.Purpose),
                            Environment.GetEnvironmentVariable,
                            out bool useEnvironmentVariables,
                            out string staticSecretSeed,
                            out string dynamicSecretSeed,
                            out string error))
                    {
                        throw new InvalidOperationException(error);
                    }

                    files.Add(SecretFileBackup.Capture(
                        context.Request.ProjectRoot,
                        secretSettings.StaticSecretOutputPath,
                        allowOutsideAssets: false,
                        requiredExtension: StaticSecretKeyExtension));
                    files.Add(SecretFileBackup.Capture(
                        context.Request.ProjectRoot,
                        secretSettings.DynamicSecretOutputPath,
                        allowOutsideAssets: true,
                        requiredExtension: null));
                    scope = new ProvisioningScope(
                        buildSettings,
                        assemblySettings,
                        secretSettings,
                        files);

                    if (useEnvironmentVariables)
                    {
                        ObfuzIntegrator.ApplySecretSeeds(
                            staticSecretSeed,
                            dynamicSecretSeed);
                    }

                    ObfuzIntegrator.GenerateSecretKeyFiles();
                    staticSecretKey = ImportAndValidateSecretKeyFile(
                        context.Request.ProjectRoot,
                        secretSettings.StaticSecretOutputPath,
                        allowOutsideAssets: false,
                        requiredExtension: StaticSecretKeyExtension);
                    if (!string.IsNullOrWhiteSpace(
                            secretSettings.DynamicSecretOutputPath))
                    {
                        dynamicSecretKey = ImportAndValidateSecretKeyFile(
                            context.Request.ProjectRoot,
                            secretSettings.DynamicSecretOutputPath,
                            allowOutsideAssets: true,
                            requiredExtension: null);
                    }

                    provisioningSource = useEnvironmentVariables
                        ? "environment"
                        : "persisted";
                }
                else if (plan.RequiresAnyObfuscation
                         && secretSettings != null
                         && !string.IsNullOrWhiteSpace(
                             secretSettings.DynamicSecretOutputPath)
                         && secretSettings.AssembliesUsingDynamicSecretKeys
                            .Length > 0)
                {
                    dynamicSecretKey = ImportAndValidateSecretKeyFile(
                        context.Request.ProjectRoot,
                        secretSettings.DynamicSecretOutputPath,
                        allowOutsideAssets: true,
                        requiredExtension: null);
                }

                string[] dynamicAssemblies =
                    secretSettings?.AssembliesUsingDynamicSecretKeys
                    ?? Array.Empty<string>();
                if (dynamicSecretKey != null
                    && dynamicAssemblies.Length > 0)
                {
                    string target = context.Request.Target.ToString();
                    string scriptingBackend =
                        context.Request.ScriptingBackend.ToString();
                    dynamicKeyId =
                        ObfuzDynamicSecretKeyPackage.ComputeKeyId(
                            dynamicSecretKey);
                    dynamicKeyPackage =
                        ObfuzDynamicSecretKeyPackage.Create(
                            dynamicSecretKey,
                            target,
                            scriptingBackend,
                            dynamicAssemblies);
                    if (!ObfuzDynamicSecretKeyPackage.TryRead(
                            new ArraySegment<byte>(dynamicKeyPackage),
                            dynamicKeyId,
                            target,
                            scriptingBackend,
                            dynamicAssemblies,
                            out byte[] verifiedDynamicKey,
                            out _,
                            out string packageError))
                    {
                        throw new InvalidDataException(
                            "Generated dynamic-key package failed validation: "
                            + packageError);
                    }

                    Array.Clear(
                        verifiedDynamicKey,
                        0,
                        verifiedDynamicKey.Length);
                    packagePublication =
                        ObfuzDynamicKeyPackageTransaction.Stage(
                            context.Request.ProjectRoot,
                            plan.Policy.DynamicKeyPackageOutputPath,
                            dynamicKeyPackage);
                    context.RegisterDeferredPublication(
                        packagePublication);
                    packagePublication = null;
                }

                Debug.Log(
                    $"{DebugFlag} Effective plan '{plan.PolicyId}'. " +
                    $"PlayerObfuscation={plan.PlayerObfuscationEnabled}, " +
                    $"HotUpdateObfuscation={plan.HotUpdateObfuscationEnabled}, " +
                    $"PassPreset={plan.PassPreset}, " +
                    $"EligibleForRelease={plan.EligibleForRelease}, " +
                    $"Provisioning={provisioningSource}. " +
                    $"StaticKeyFingerprint=" +
                    $"{ComputeFingerprint(staticSecretKey)}, " +
                    $"DynamicKeyId={dynamicKeyId}, " +
                    $"DynamicAssemblyCount={dynamicAssemblies.Length}.");
                Clear(staticSecretKey);
                Clear(dynamicSecretKey);
                Clear(dynamicKeyPackage);
                return scope;
            }
            catch
            {
                packagePublication?.Dispose();
                Clear(dynamicKeyPackage);
                Clear(dynamicSecretKey);
                Clear(staticSecretKey);
                scope.Dispose();
                throw;
            }
        }

        private static bool AllowsPersistedSecrets(BuildPurpose purpose)
        {
            return purpose == BuildPurpose.Development
                || purpose == BuildPurpose.LocalReleasePreview
                || purpose == BuildPurpose.LocalUpdatePreview;
        }

        private static byte[] ImportAndValidateSecretKeyFile(
            string projectRoot,
            string secretPath,
            bool allowOutsideAssets,
            string requiredExtension)
        {
            string absolutePath = ResolveSecretKeyPath(
                projectRoot,
                secretPath,
                "Obfuz secret key",
                out string normalized,
                allowOutsideAssets,
                requiredExtension);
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

            if (IsAssetsPath(normalized))
            {
                AssetDatabase.ImportAsset(
                    normalized,
                    ImportAssetOptions.ForceSynchronousImport);
            }

            return bytes;
        }

        internal static string ResolveSecretKeyPath(
            string projectRoot,
            string secretPath,
            string label,
            out string normalizedSecretPath,
            bool allowOutsideAssets = false,
            string requiredExtension = StaticSecretKeyExtension)
        {
            normalizedSecretPath = secretPath?.Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(normalizedSecretPath))
            {
                throw new InvalidOperationException(
                    "Obfuz secret key output path is required.");
            }

            if (!IsAssetsPath(normalizedSecretPath) && !allowOutsideAssets)
            {
                throw new InvalidOperationException(
                    "Obfuz secret key output paths must be project-relative " +
                    "Assets paths unless an outside-Assets dynamic key path is " +
                    "explicitly enabled.");
            }

            string normalizedLabel = string.IsNullOrWhiteSpace(label)
                ? "Obfuz secret key"
                : label;
            BuildPathPolicy.ValidatePortableProjectRelativePath(
                normalizedSecretPath,
                normalizedLabel);
            if (!string.IsNullOrWhiteSpace(requiredExtension)
                && !normalizedSecretPath.EndsWith(
                    requiredExtension,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"{normalizedLabel} must use the {requiredExtension} extension.");
            }

            string parentRelativePath = Path.GetDirectoryName(
                    normalizedSecretPath)?
                .Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(parentRelativePath))
            {
                throw new InvalidOperationException(
                    $"{normalizedLabel} must be stored in a child directory " +
                    "below the Unity project root.");
            }

            string parentDirectory = IsAssetsPath(normalizedSecretPath)
                ? BuildPathPolicy.ResolveGeneratedAssetsDirectory(
                    projectRoot,
                    parentRelativePath)
                : BuildPathPolicy.ResolveBuildRoot(
                    projectRoot,
                    parentRelativePath);
            string fileName = Path.GetFileName(normalizedSecretPath);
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
            ObfuzSecretSettingsSnapshot settings,
            bool requireExistingFiles)
        {
            var errors = new List<string>();
            string staticPath = ValidateSecretFilePair(
                projectRoot,
                settings.StaticSecretOutputPath,
                "Obfuz static secret key",
                errors,
                requireExistingFiles,
                allowOutsideAssets: false,
                requiredExtension: StaticSecretKeyExtension);
            string dynamicPath = ValidateSecretFilePair(
                projectRoot,
                settings.DynamicSecretOutputPath,
                "Obfuz dynamic secret key",
                errors,
                requireExistingFiles,
                allowOutsideAssets: true,
                requiredExtension: null);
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
                        "Obfuz provisioning: static and dynamic secret key " +
                        "output paths are the same. Give each key its own path.");
                }
            }

            return errors;
        }

        private static string ValidateSecretFilePair(
            string projectRoot,
            string secretPath,
            string label,
            ICollection<string> errors,
            bool requireExistingFile,
            bool allowOutsideAssets,
            string requiredExtension)
        {
            try
            {
                string absolutePath = ResolveSecretKeyPath(
                    projectRoot,
                    secretPath,
                    label,
                    out string normalized,
                    allowOutsideAssets,
                    requiredExtension);
                string parentDirectory = Path.GetDirectoryName(absolutePath);
                bool isAssetsPath = IsAssetsPath(normalized);
                if (isAssetsPath
                    && (string.IsNullOrWhiteSpace(parentDirectory)
                        || !Directory.Exists(parentDirectory)))
                {
                    errors.Add(
                        $"{label}: output directory does not exist below " +
                        $"Assets. Create and commit it before provisioning: " +
                        $"'{Path.GetDirectoryName(normalized)?.Replace('\\', '/')}'.");
                    return null;
                }

                bool hasKeyFile = File.Exists(absolutePath);
                bool hasMetaFile = isAssetsPath
                    && File.Exists(absolutePath + ".meta");
                if (requireExistingFile
                    && !hasKeyFile
                    && (!isAssetsPath || !hasMetaFile))
                {
                    errors.Add(
                        $"{label}: key file is missing and this policy assigns " +
                        "no provisioning profile. Generate the file or assign a " +
                        $"profile: '{normalized}'.");
                    return null;
                }

                if (isAssetsPath && hasKeyFile != hasMetaFile)
                {
                    errors.Add(
                        $"{label}: key file and its adjacent .meta file are out " +
                        "of sync. Repair or remove both files before " +
                        $"provisioning: '{normalized}'.");
                    return null;
                }

                if (hasKeyFile
                    && new FileInfo(absolutePath).Length != ExpectedSecretKeyLength)
                {
                    errors.Add(
                        $"{label}: key file length is not " +
                        $"{ExpectedSecretKeyLength} bytes. Regenerate it through " +
                        $"the Obfuz provisioning profile: '{normalized}'.");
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

        private static void Clear(byte[] bytes)
        {
            if (bytes != null)
            {
                Array.Clear(bytes, 0, bytes.Length);
            }
        }

        private sealed class ProvisioningScope : IDisposable
        {
            private readonly ObfuzBuildSettingsSnapshot buildSettings;
            private readonly ObfuzAssemblySettingsSnapshot assemblySettings;
            private readonly ObfuzSecretSettingsSnapshot secretSettings;
            private readonly IReadOnlyList<SecretFileBackup> files;
            private bool disposed;

            internal ProvisioningScope(
                ObfuzBuildSettingsSnapshot buildSettings,
                ObfuzAssemblySettingsSnapshot assemblySettings,
                ObfuzSecretSettingsSnapshot secretSettings,
                IReadOnlyList<SecretFileBackup> files)
            {
                this.buildSettings = buildSettings
                    ?? throw new ArgumentNullException(nameof(buildSettings));
                this.assemblySettings = assemblySettings
                    ?? throw new ArgumentNullException(
                        nameof(assemblySettings));
                this.secretSettings = secretSettings;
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
                    ObfuzIntegrator.RestoreAssemblySettings(
                        assemblySettings);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }

                if (secretSettings != null)
                {
                    try
                    {
                        ObfuzIntegrator.RestoreSecretSeeds(secretSettings);
                    }
                    catch (Exception exception)
                    {
                        failure = exception;
                    }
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

                try
                {
                    ObfuzIntegrator.RestoreBuildSettings(buildSettings);
                }
                catch (Exception exception)
                {
                    failure = failure == null
                        ? exception
                        : new AggregateException(
                            "Obfuz build-settings restoration failed.",
                            failure,
                            exception);
                }

                if (files.Any(file => !string.IsNullOrEmpty(file.RelativePath)))
                {
                    AssetDatabase.Refresh(
                        ImportAssetOptions.ForceSynchronousImport);
                }

                if (failure != null)
                {
                    throw new InvalidOperationException(
                        "Obfuz provisioning could not restore one or more " +
                        "run-scoped build settings, secret settings, or key files.",
                        failure);
                }
            }
        }

        private sealed class SecretFileBackup
        {
            private SecretFileBackup(
                string relativePath,
                string absolutePath,
                byte[] bytes,
                byte[] metaBytes)
            {
                RelativePath = relativePath;
                AbsolutePath = absolutePath;
                Bytes = bytes;
                MetaBytes = metaBytes;
            }

            internal string RelativePath { get; }
            internal string AbsolutePath { get; }
            internal byte[] Bytes { get; }
            private byte[] MetaBytes { get; }

            internal static SecretFileBackup Capture(
                string projectRoot,
                string secretPath,
                bool allowOutsideAssets,
                string requiredExtension)
            {
                string absolutePath = ResolveSecretKeyPath(
                    projectRoot,
                    secretPath,
                    "Obfuz secret key",
                    out string normalized,
                    allowOutsideAssets,
                    requiredExtension);
                byte[] bytes = File.Exists(absolutePath)
                    ? File.ReadAllBytes(absolutePath)
                    : null;
                bool isAssetsPath = IsAssetsPath(normalized);
                string metaPath = isAssetsPath
                    ? absolutePath + ".meta"
                    : null;
                byte[] metaBytes = metaPath != null && File.Exists(metaPath)
                    ? File.ReadAllBytes(metaPath)
                    : null;
                if (isAssetsPath
                    && (bytes == null) != (metaBytes == null))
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
                if (string.IsNullOrEmpty(RelativePath))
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

        private static bool IsAssetsPath(string normalizedPath)
        {
            return !string.IsNullOrWhiteSpace(normalizedPath)
                && normalizedPath.StartsWith(
                    "Assets/",
                    StringComparison.Ordinal);
        }
    }
}
