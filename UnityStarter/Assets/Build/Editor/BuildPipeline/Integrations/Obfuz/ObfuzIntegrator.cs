using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    internal sealed class ObfuzSecretSettingsSnapshot
    {
        internal string StaticSecretSeed { get; set; }
        internal string DynamicSecretSeed { get; set; }
        internal string StaticSecretOutputPath { get; set; }
        internal string DynamicSecretOutputPath { get; set; }
        internal string CodeGenerationSecretKey { get; set; }
        internal int EncryptionOpCodeCount { get; set; }
        internal string CodeOutputPath { get; set; }
        internal string[] AssembliesUsingDynamicSecretKeys { get; set; }
    }

    /// <summary>
    /// Narrow reflection boundary for optional Obfuz integrations used by the build pipeline.
    /// </summary>
    internal static class ObfuzIntegrator
    {
        private const string DebugFlag = "<color=cyan>[Obfuz]</color>";
        private const string ObfuzSettingsTypeName = "Obfuz.Settings.ObfuzSettings";
        private const string BuildPipelineSettingsTypeName = "Obfuz.Settings.BuildPipelineSettings";
        private const string EncryptionVirtualMachineTypeName = "Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine";
        private const string ObfuscateUtilTypeName = "Obfuz4HybridCLR.ObfuscateUtil";
        private const string PrebuildCommandExtTypeName = "Obfuz4HybridCLR.PrebuildCommandExt";
        private const string ObfuzMenuTypeName = "Obfuz.Unity.ObfuzMenu";

        internal static bool IsBaseObfuzAvailable()
        {
            return ReflectionCache.GetType(ObfuzSettingsTypeName) != null
                && ReflectionCache.GetType(BuildPipelineSettingsTypeName) != null;
        }

        internal static bool IsHybridCLRObfuzAvailable()
        {
            Type obfuscateUtilType = ReflectionCache.GetType(ObfuscateUtilTypeName);
            Type prebuildCommandExtType = ReflectionCache.GetType(PrebuildCommandExtTypeName);
            if (obfuscateUtilType == null || prebuildCommandExtType == null)
            {
                return false;
            }

            return FindStaticMethod(
                    obfuscateUtilType,
                    "ObfuscateHotUpdateAssemblies",
                    typeof(BuildTarget),
                    typeof(string)) != null
                && FindStaticMethod(
                    prebuildCommandExtType,
                    "GenerateMethodBridgeAndReversePInvokeWrapper",
                    typeof(BuildTarget),
                    typeof(string)) != null
                && FindStaticMethod(
                    prebuildCommandExtType,
                    "GenerateAOTGenericReference",
                    typeof(BuildTarget),
                    typeof(string)) != null
                && FindStaticMethod(
                    prebuildCommandExtType,
                    "GetObfuscatedHotUpdateAssemblyOutputPath",
                    typeof(BuildTarget)) != null;
        }

        internal static bool VerifyEncryptionVMCompiled()
        {
            return IsBaseObfuzAvailable()
                && ReflectionCache.GetType(EncryptionVirtualMachineTypeName) != null;
        }

        internal static bool TryVerifyEncryptionVMConfiguration(out string error)
        {
            error = null;
            try
            {
                ObfuzSecretSettingsSnapshot settings =
                    CaptureSecretSettingsSnapshot();
                if (string.IsNullOrWhiteSpace(settings.CodeOutputPath))
                {
                    error = "Obfuz Encryption VM output path is empty.";
                    return false;
                }

                string normalizedOutputPath =
                    settings.CodeOutputPath.Replace('\\', '/');
                if (!normalizedOutputPath.StartsWith(
                        "Assets/",
                        StringComparison.Ordinal))
                {
                    error =
                        "Obfuz Encryption VM output path must be a project-relative " +
                        "path below Assets.";
                    return false;
                }

                BuildPathPolicy.ValidatePortableProjectRelativePath(
                    normalizedOutputPath,
                    "Obfuz Encryption VM output path");
                string projectRoot = GetProjectRoot();
                string candidatePath = Path.GetFullPath(Path.Combine(
                    projectRoot,
                    normalizedOutputPath));
                if (!File.Exists(candidatePath))
                {
                    error =
                        $"Obfuz Encryption VM source was not found at " +
                        $"'{normalizedOutputPath}'.";
                    return false;
                }

                string absolutePath = BuildPathPolicy.EnsureSafeReadableFile(
                    projectRoot,
                    candidatePath);
                string expectedSecretLine =
                    "/// SecretKey: " + settings.CodeGenerationSecretKey;
                string expectedOpCodeLine =
                    "/// OpCodeCount: " + settings.EncryptionOpCodeCount;
                bool foundSecret = false;
                bool foundOpCodeCount = false;
                using (var reader = new StreamReader(absolutePath))
                {
                    for (int lineIndex = 0;
                         lineIndex < 16 && !reader.EndOfStream;
                         lineIndex++)
                    {
                        string line = reader.ReadLine();
                        foundSecret |= string.Equals(
                            line,
                            expectedSecretLine,
                            StringComparison.Ordinal);
                        foundOpCodeCount |= string.Equals(
                            line,
                            expectedOpCodeLine,
                            StringComparison.Ordinal);
                    }
                }

                if (!foundSecret || !foundOpCodeCount)
                {
                    error =
                        "Obfuz Encryption VM source does not match the persisted " +
                        "Code Generation Secret Key or Encryption Op Code Count. " +
                        "Run 'Obfuz/GenerateEncryptionVM' once, wait for Unity " +
                        "compilation, and commit the generated source before building.";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error =
                    "Failed to validate the Obfuz Encryption VM source: "
                    + exception.Message;
                return false;
            }
        }

        internal static ObfuzSecretSettingsSnapshot CaptureSecretSettingsSnapshot()
        {
            Type settingsType = RequireType(ObfuzSettingsTypeName);
            object settings = GetSettingsInstance(settingsType);
            object secretSettings = RequireField(
                settingsType,
                "secretSettings",
                BindingFlags.Public | BindingFlags.Instance).GetValue(settings);
            object vmSettings = RequireField(
                settingsType,
                "encryptionVMSettings",
                BindingFlags.Public | BindingFlags.Instance).GetValue(settings);
            if (secretSettings == null || vmSettings == null)
            {
                throw new InvalidOperationException(
                    "Obfuz settings do not contain complete Secret or Encryption VM settings.");
            }

            Type secretType = secretSettings.GetType();
            Type vmType = vmSettings.GetType();
            return new ObfuzSecretSettingsSnapshot
            {
                StaticSecretSeed = ReadStringField(
                    secretType,
                    secretSettings,
                    "defaultStaticSecretKey"),
                DynamicSecretSeed = ReadStringField(
                    secretType,
                    secretSettings,
                    "defaultDynamicSecretKey"),
                StaticSecretOutputPath = ReadStringField(
                    secretType,
                    secretSettings,
                    "staticSecretKeyOutputPath"),
                DynamicSecretOutputPath = ReadStringField(
                    secretType,
                    secretSettings,
                    "dynamicSecretKeyOutputPath"),
                CodeGenerationSecretKey = ReadStringField(
                    vmType,
                    vmSettings,
                    "codeGenerationSecretKey"),
                EncryptionOpCodeCount = (int)ReadField(
                    vmType,
                    vmSettings,
                    "encryptionOpCodeCount"),
                CodeOutputPath = ReadStringField(
                    vmType,
                    vmSettings,
                    "codeOutputPath"),
                AssembliesUsingDynamicSecretKeys =
                    ReadField(
                        secretType,
                        secretSettings,
                        "assembliesUsingDynamicSecretKeys") as string[]
                    ?? Array.Empty<string>(),
            };
        }

        internal static void ApplySecretSeeds(
            string staticSecretSeed,
            string dynamicSecretSeed)
        {
            if (string.IsNullOrWhiteSpace(staticSecretSeed))
            {
                throw new ArgumentException(
                    "The effective Obfuz static secret seed is empty.",
                    nameof(staticSecretSeed));
            }

            Type settingsType = RequireType(ObfuzSettingsTypeName);
            object settings = GetSettingsInstance(settingsType);
            object secretSettings = RequireField(
                settingsType,
                "secretSettings",
                BindingFlags.Public | BindingFlags.Instance).GetValue(settings)
                ?? throw new InvalidOperationException(
                    "Obfuz SecretSettings are unavailable.");
            Type secretType = secretSettings.GetType();
            RequireField(
                secretType,
                "defaultStaticSecretKey",
                BindingFlags.Public | BindingFlags.Instance).SetValue(
                    secretSettings,
                    staticSecretSeed);
            if (!string.IsNullOrWhiteSpace(dynamicSecretSeed))
            {
                RequireField(
                    secretType,
                    "defaultDynamicSecretKey",
                    BindingFlags.Public | BindingFlags.Instance).SetValue(
                        secretSettings,
                        dynamicSecretSeed);
            }
        }

        internal static void RestoreSecretSeeds(ObfuzSecretSettingsSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            Type settingsType = RequireType(ObfuzSettingsTypeName);
            object settings = GetSettingsInstance(settingsType);
            object secretSettings = RequireField(
                settingsType,
                "secretSettings",
                BindingFlags.Public | BindingFlags.Instance).GetValue(settings)
                ?? throw new InvalidOperationException(
                    "Obfuz SecretSettings are unavailable.");
            Type secretType = secretSettings.GetType();
            RequireField(
                secretType,
                "defaultStaticSecretKey",
                BindingFlags.Public | BindingFlags.Instance).SetValue(
                    secretSettings,
                    snapshot.StaticSecretSeed);
            RequireField(
                secretType,
                "defaultDynamicSecretKey",
                BindingFlags.Public | BindingFlags.Instance).SetValue(
                    secretSettings,
                    snapshot.DynamicSecretSeed);
        }

        internal static void GenerateSecretKeyFiles()
        {
            Type menuType = RequireType(ObfuzMenuTypeName);
            MethodInfo method = RequireStaticMethod(
                menuType,
                "SaveSecretFile",
                Array.Empty<Type>());
            InvokeStatic(method, Array.Empty<object>());
        }

        internal static void AppendProvisioningFingerprint(
            StringBuilder builder,
            ObfuzProvisioningProfile profile)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            AppendFingerprintValue(builder, "obfuz-provisioning");
            AppendFingerprintValue(
                builder,
                profile == null ? "no-profile" : profile.ProfileId);
            if (!IsBaseObfuzAvailable())
            {
                AppendFingerprintValue(builder, "obfuz-unavailable");
                return;
            }

            ObfuzSecretSettingsSnapshot settings =
                CaptureSecretSettingsSnapshot();
            AppendFingerprintValue(
                builder,
                ComputeSha256(settings.StaticSecretSeed));
            AppendFingerprintValue(
                builder,
                ComputeSha256(settings.DynamicSecretSeed));
            AppendFingerprintValue(
                builder,
                ComputeSha256(settings.CodeGenerationSecretKey));
            AppendFingerprintValue(
                builder,
                settings.EncryptionOpCodeCount.ToString(
                    System.Globalization.CultureInfo.InvariantCulture));
            AppendFingerprintValue(builder, settings.CodeOutputPath);
        }

        internal static IReadOnlyList<string> FindMissingObfuscationAssemblies(
            IEnumerable<string> requiredAssemblyNames,
            IEnumerable<string> configuredAssemblyNames)
        {
            if (requiredAssemblyNames == null)
            {
                throw new ArgumentNullException(nameof(requiredAssemblyNames));
            }

            var configured = new HashSet<string>(
                configuredAssemblyNames ?? Array.Empty<string>(),
                StringComparer.Ordinal);
            return requiredAssemblyNames
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.Ordinal)
                .Where(name => !configured.Contains(name))
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
        }

        internal static IReadOnlyList<string> GetMissingObfuscationAssemblies(
            IEnumerable<string> requiredAssemblyNames)
        {
            Type settingsType = RequireType(ObfuzSettingsTypeName);
            PropertyInfo instanceProperty = RequireProperty(
                settingsType,
                "Instance",
                BindingFlags.Public | BindingFlags.Static);
            FieldInfo assemblySettingsField = RequireField(
                settingsType,
                "assemblySettings",
                BindingFlags.Public | BindingFlags.Instance);
            object settings = instanceProperty.GetValue(null)
                ?? throw new InvalidOperationException("ObfuzSettings.Instance returned null.");
            object assemblySettings = assemblySettingsField.GetValue(settings)
                ?? throw new InvalidOperationException(
                    "ObfuzSettings.assemblySettings returned null.");
            FieldInfo assembliesField = RequireField(
                assemblySettings.GetType(),
                "assembliesToObfuscate",
                BindingFlags.Public | BindingFlags.Instance);
            string[] configured = assembliesField.GetValue(assemblySettings) as string[];
            return FindMissingObfuscationAssemblies(requiredAssemblyNames, configured);
        }

        internal static bool TryGetObfuzBuildPipelineEnabled(out bool enabled)
        {
            enabled = false;
            if (!IsBaseObfuzAvailable())
            {
                return false;
            }

            try
            {
                if (!TryGetPipelineState(out object pipelineSettings, out FieldInfo enableField))
                {
                    return false;
                }

                object value = enableField.GetValue(pipelineSettings);
                if (!(value is bool currentValue))
                {
                    return false;
                }

                enabled = currentValue;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"{DebugFlag} Failed to read the Obfuz build-pipeline state: {exception.Message}");
                return false;
            }
        }

        internal static void ObfuscateHotUpdateAssemblies(BuildTarget target, string outputDirectory)
        {
            EnsureOutputPath(outputDirectory, nameof(outputDirectory));
            Type type = RequireType(ObfuscateUtilTypeName);
            MethodInfo method = RequireStaticMethod(
                type,
                "ObfuscateHotUpdateAssemblies",
                new[] { typeof(BuildTarget), typeof(string) });
            InvokeStatic(method, new object[] { target, outputDirectory });
        }

        internal static void GenerateMethodBridgeAndReversePInvokeWrapper(
            BuildTarget target,
            string obfuscatedHotUpdateDllPath)
        {
            EnsureOutputPath(obfuscatedHotUpdateDllPath, nameof(obfuscatedHotUpdateDllPath));
            Type type = RequireType(PrebuildCommandExtTypeName);
            MethodInfo method = RequireStaticMethod(
                type,
                "GenerateMethodBridgeAndReversePInvokeWrapper",
                new[] { typeof(BuildTarget), typeof(string) });
            InvokeStatic(method, new object[] { target, obfuscatedHotUpdateDllPath });
        }

        internal static void GenerateAOTGenericReference(
            BuildTarget target,
            string obfuscatedHotUpdateDllPath)
        {
            EnsureOutputPath(obfuscatedHotUpdateDllPath, nameof(obfuscatedHotUpdateDllPath));
            Type type = RequireType(PrebuildCommandExtTypeName);
            MethodInfo method = RequireStaticMethod(
                type,
                "GenerateAOTGenericReference",
                new[] { typeof(BuildTarget), typeof(string) });
            InvokeStatic(method, new object[] { target, obfuscatedHotUpdateDllPath });
        }

        internal static string GetObfuscatedHotUpdateAssemblyOutputPath(BuildTarget target)
        {
            Type type = RequireType(PrebuildCommandExtTypeName);
            MethodInfo method = RequireStaticMethod(
                type,
                "GetObfuscatedHotUpdateAssemblyOutputPath",
                new[] { typeof(BuildTarget) });
            string path = InvokeStatic(method, new object[] { target }) as string;
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new InvalidOperationException(
                    $"Obfuz4HybridCLR returned an empty output path for build target '{target}'.");
            }

            return path;
        }

        private static bool TryGetPipelineState(out object pipelineSettings, out FieldInfo enableField)
        {
            pipelineSettings = null;
            enableField = null;

            Type settingsType = ReflectionCache.GetType(ObfuzSettingsTypeName);
            Type pipelineType = ReflectionCache.GetType(BuildPipelineSettingsTypeName);
            if (settingsType == null || pipelineType == null)
            {
                return false;
            }

            PropertyInfo instanceProperty = ReflectionCache.GetProperty(
                settingsType,
                "Instance",
                BindingFlags.Public | BindingFlags.Static);
            FieldInfo pipelineField = ReflectionCache.GetField(
                settingsType,
                "buildPipelineSettings",
                BindingFlags.Public | BindingFlags.Instance);
            enableField = ReflectionCache.GetField(
                pipelineType,
                "enable",
                BindingFlags.Public | BindingFlags.Instance);
            if (instanceProperty == null || pipelineField == null || enableField == null)
            {
                return false;
            }

            object settings = instanceProperty.GetValue(null);
            if (settings == null)
            {
                return false;
            }

            pipelineSettings = pipelineField.GetValue(settings);
            return pipelineSettings != null;
        }

        private static Type RequireType(string typeName)
        {
            Type type = ReflectionCache.GetType(typeName);
            if (type == null)
            {
                throw new InvalidOperationException(
                    $"Required optional integration API is unavailable: '{typeName}'. Install a compatible package version.");
            }

            return type;
        }

        private static MethodInfo FindStaticMethod(Type type, string methodName, params Type[] parameterTypes)
        {
            return ReflectionCache.GetMethod(
                type,
                methodName,
                BindingFlags.Public | BindingFlags.Static,
                parameterTypes);
        }

        private static MethodInfo RequireStaticMethod(Type type, string methodName, Type[] parameterTypes)
        {
            MethodInfo method = FindStaticMethod(type, methodName, parameterTypes);
            if (method == null)
            {
                throw new MissingMethodException(type.FullName, methodName);
            }

            return method;
        }

        private static PropertyInfo RequireProperty(
            Type type,
            string propertyName,
            BindingFlags bindingFlags)
        {
            PropertyInfo property = ReflectionCache.GetProperty(
                type,
                propertyName,
                bindingFlags);
            if (property == null || !property.CanRead)
            {
                throw new MissingMemberException(type.FullName, propertyName);
            }

            return property;
        }

        private static FieldInfo RequireField(
            Type type,
            string fieldName,
            BindingFlags bindingFlags)
        {
            FieldInfo field = ReflectionCache.GetField(type, fieldName, bindingFlags);
            if (field == null)
            {
                throw new MissingFieldException(type.FullName, fieldName);
            }

            return field;
        }

        private static object InvokeStatic(MethodInfo method, object[] arguments)
        {
            try
            {
                return method.Invoke(null, arguments);
            }
            catch (TargetInvocationException exception) when (exception.InnerException != null)
            {
                throw new InvalidOperationException(
                    $"Optional integration call '{method.DeclaringType?.FullName}.{method.Name}' failed.",
                    exception.InnerException);
            }
        }

        private static void EnsureOutputPath(string path, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("An Obfuz output path is required.", parameterName);
            }
        }

        private static object GetSettingsInstance(Type settingsType)
        {
            PropertyInfo instanceProperty = RequireProperty(
                settingsType,
                "Instance",
                BindingFlags.Public | BindingFlags.Static);
            return instanceProperty.GetValue(null)
                ?? throw new InvalidOperationException(
                    "ObfuzSettings.Instance returned null.");
        }

        private static string GetProjectRoot()
        {
            return Path.GetFullPath(Path.Combine(
                Application.dataPath,
                ".."));
        }

        private static string ReadStringField(
            Type type,
            object instance,
            string fieldName)
        {
            return ReadField(type, instance, fieldName) as string;
        }

        private static object ReadField(
            Type type,
            object instance,
            string fieldName)
        {
            return RequireField(
                    type,
                    fieldName,
                    BindingFlags.Public | BindingFlags.Instance)
                .GetValue(instance);
        }

        private static void AppendFingerprintValue(
            StringBuilder builder,
            string value)
        {
            string normalized = value ?? string.Empty;
            builder.Append(normalized.Length);
            builder.Append(':');
            builder.Append(normalized);
            builder.Append('\n');
        }

        private static string ComputeSha256(string value)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] bytes = sha256.ComputeHash(
                    Encoding.UTF8.GetBytes(value ?? string.Empty));
                var builder = new StringBuilder(bytes.Length * 2);
                for (int index = 0; index < bytes.Length; index++)
                {
                    builder.Append(
                        bytes[index].ToString(
                            "x2",
                            System.Globalization.CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }
    }
}
