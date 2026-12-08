using System;
using System.Reflection;
using UnityEditor;

namespace Build.Pipeline.Editor
{
    internal sealed class HybridCLRObfuzVendorAotApiShape
    {
        internal HybridCLRObfuzVendorAotApiShape(
            bool hasBaseObfuz,
            bool hasHybridCLRObfuzMethods,
            bool hasCompileDll,
            bool hasImplicitAotDirectoryResolver,
            bool hasGeneratedCppDirectory,
            bool hasAotGenericReferenceOutput)
        {
            HasBaseObfuz = hasBaseObfuz;
            HasHybridCLRObfuzMethods = hasHybridCLRObfuzMethods;
            HasCompileDll = hasCompileDll;
            HasImplicitAotDirectoryResolver = hasImplicitAotDirectoryResolver;
            HasGeneratedCppDirectory = hasGeneratedCppDirectory;
            HasAotGenericReferenceOutput = hasAotGenericReferenceOutput;
        }

        internal bool HasBaseObfuz { get; }
        internal bool HasHybridCLRObfuzMethods { get; }
        internal bool HasCompileDll { get; }
        internal bool HasImplicitAotDirectoryResolver { get; }
        internal bool HasGeneratedCppDirectory { get; }
        internal bool HasAotGenericReferenceOutput { get; }
    }

    internal sealed class HybridCLRObfuzIncrementalCapability
    {
        private HybridCLRObfuzIncrementalCapability(
            bool isSupported,
            string reason)
        {
            IsSupported = isSupported;
            Reason = reason ?? string.Empty;
        }

        internal bool IsSupported { get; }
        internal string Reason { get; }

        internal static HybridCLRObfuzIncrementalCapability Supported()
        {
            return new HybridCLRObfuzIncrementalCapability(
                isSupported: true,
                reason: string.Empty);
        }

        internal static HybridCLRObfuzIncrementalCapability Unsupported(
            string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                throw new ArgumentException(
                    "An unsupported incremental capability requires a reason.",
                    nameof(reason));
            }

            return new HybridCLRObfuzIncrementalCapability(
                isSupported: false,
                reason: reason.Trim());
        }
    }

    internal static class HybridCLRObfuzIncrementalSupport
    {
        private const BindingFlags PublicStatic =
            BindingFlags.Public | BindingFlags.Static;
        private const BindingFlags PublicInstance =
            BindingFlags.Public | BindingFlags.Instance;

        internal static HybridCLRObfuzIncrementalCapability Probe()
        {
            Type settingsUtilType = HybridCLRPackageApi.SettingsUtil;
            Type compileDllType = HybridCLRPackageApi.CompileDllCommand;
            bool hasCompileDll = compileDllType != null
                && ReflectionCache.GetMethod(
                    compileDllType,
                    "CompileDll",
                    PublicStatic,
                    new[] { typeof(BuildTarget) }) != null;
            bool hasImplicitAotResolver = settingsUtilType != null
                && ReflectionCache.GetMethod(
                    settingsUtilType,
                    "GetAssembliesPostIl2CppStripDir",
                    PublicStatic,
                    new[] { typeof(BuildTarget) })?.ReturnType == typeof(string);
            PropertyInfo generatedCppProperty = settingsUtilType == null
                ? null
                : ReflectionCache.GetProperty(
                    settingsUtilType,
                    "GeneratedCppDir",
                    PublicStatic);
            bool hasGeneratedCppDirectory =
                generatedCppProperty != null
                && generatedCppProperty.CanRead
                && generatedCppProperty.PropertyType == typeof(string);

            bool hasAotGenericReferenceOutput = false;
            if (HybridCLRPackageApi.TryGetSettingsInstance(
                    out object settingsInstance))
            {
                FieldInfo field = ReflectionCache.GetField(
                    settingsInstance.GetType(),
                    "outputAOTGenericReferenceFile",
                    PublicInstance);
                hasAotGenericReferenceOutput = field != null
                    && field.FieldType == typeof(string);
            }

            var shape = new HybridCLRObfuzVendorAotApiShape(
                ObfuzIntegrator.IsBaseObfuzAvailable(),
                ObfuzIntegrator.IsHybridCLRObfuzAvailable(),
                hasCompileDll,
                hasImplicitAotResolver,
                hasGeneratedCppDirectory,
                hasAotGenericReferenceOutput);
            return EvaluateShape(shape);
        }

        internal static HybridCLRObfuzIncrementalCapability EvaluateShape(
            HybridCLRObfuzVendorAotApiShape shape)
        {
            if (shape == null)
            {
                throw new ArgumentNullException(nameof(shape));
            }

            if (!shape.HasBaseObfuz)
            {
                return Disable("Obfuz base editor types are unavailable.");
            }

            if (!shape.HasHybridCLRObfuzMethods)
            {
                return Disable(
                    "Obfuz4HybridCLR editor methods changed shape.");
            }

            if (!shape.HasCompileDll)
            {
                return Disable(
                    "HybridCLR CompileDll(BuildTarget) is unavailable.");
            }

            if (!shape.HasImplicitAotDirectoryResolver)
            {
                return Disable(
                    "HybridCLR no longer exposes GetAssembliesPostIl2CppStripDir(BuildTarget) as a public static string method.");
            }

            if (!shape.HasGeneratedCppDirectory)
            {
                return Disable(
                    "HybridCLR no longer exposes GeneratedCppDir as a public static string property.");
            }

            if (!shape.HasAotGenericReferenceOutput)
            {
                return Disable(
                    "HybridCLR outputAOTGenericReferenceFile is unavailable or is not a string field.");
            }

            return HybridCLRObfuzIncrementalCapability.Supported();
        }

        private static HybridCLRObfuzIncrementalCapability Disable(
            string reason)
        {
            return HybridCLRObfuzIncrementalCapability.Unsupported(
                reason
                + " Incremental Obfuz is disabled; the provider will use Clean generation.");
        }
    }
}
