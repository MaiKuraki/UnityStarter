using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Verifies the HybridCLR editor API members this integration reflects against.
    /// Types come from <see cref="HybridCLRPackageApi"/> (8.x and 9.x layouts); this
    /// file pins member shapes.
    /// </summary>
    internal static class HybridCLRVersionSupport
    {
        private const BindingFlags PublicStatic = BindingFlags.Public | BindingFlags.Static;
        private const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;

        /// <summary>
        /// Verifies every reflected HybridCLR editor member this integration depends on.
        /// Returns null when the installed package supports the expected shape, otherwise a
        /// semicolon-separated string of every missing or mismatched item.
        /// </summary>
        public static string ValidateSupport(BuildIncrementality incrementality)
        {
            var failures = new List<string>();

            // GenerateAll(): 8.14.1 PrebuildCommand.cs:17, 9.1.0 :32. Public static, parameterless.
            if (incrementality == BuildIncrementality.Clean)
            {
                RequireStaticMethod(
                    HybridCLRPackageApi.PrebuildCommand,
                    "GenerateAll",
                    Type.EmptyTypes,
                    requiredReturnType: null,
                    failures);
            }

            // CompileDll(BuildTarget): 8.14.1 CompileDllCommand.cs:31, 9.1.0 :46. The
            // single-argument overload disambiguates it from the wider ones.
            if (incrementality == BuildIncrementality.Incremental)
            {
                RequireStaticMethod(
                    HybridCLRPackageApi.CompileDllCommand,
                    "CompileDll",
                    new[] { typeof(BuildTarget) },
                    requiredReturnType: null,
                    failures);
            }

            ValidateInstallerController(failures);
            ValidateSettingsUtil(failures);

            return failures.Count == 0 ? null : string.Join("; ", failures);
        }

        private static void ValidateInstallerController(List<string> failures)
        {
            Type type = HybridCLRPackageApi.InstallerController;
            if (type == null)
            {
                failures.Add(
                    "HybridCLR.Installer.InstallerController is unavailable. "
                    + HybridCLRPackageApi.DescribeResolution());
                return;
            }

            // Public parameterless constructor: 8.14.1 InstallerController.cs:36, 9.1.0 :39.
            if (type.GetConstructor(Type.EmptyTypes) == null)
            {
                failures.Add(
                    $"{type.FullName} no longer exposes a public parameterless constructor.");
            }

            // HasInstalledHybridCLR(): 8.14.1 InstallerController.cs:232, 9.1.0 :187.
            MethodInfo hasInstalled = ReflectionCache.GetMethod(
                type,
                "HasInstalledHybridCLR",
                PublicInstance);
            if (hasInstalled == null || hasInstalled.ReturnType != typeof(bool))
            {
                failures.Add(
                    $"{type.FullName}.HasInstalledHybridCLR() must be a public instance bool method.");
            }
        }

        private static void ValidateSettingsUtil(List<string> failures)
        {
            Type type = HybridCLRPackageApi.SettingsUtil;
            if (type == null)
            {
                failures.Add(
                    "HybridCLR.SettingsUtil is unavailable. "
                    + HybridCLRPackageApi.DescribeResolution());
                return;
            }

            // Both versions expose the two target-directory resolvers as public
            // static string(BuildTarget) methods.
            RequireStaticMethod(
                type,
                "GetHotUpdateDllsOutputDirByTarget",
                new[] { typeof(BuildTarget) },
                typeof(string),
                failures);
            RequireStaticMethod(
                type,
                "GetAssembliesPostIl2CppStripDir",
                new[] { typeof(BuildTarget) },
                typeof(string),
                failures);

            // The generation-plan layout reads these public static string properties.
            RequireStringProperty(type, "GeneratedCppDir", failures);
            RequireStringProperty(type, "HybridCLRDataDir", failures);
            RequireStringProperty(type, "LocalIl2CppDir", failures);

            // Builder validation consumes this as IEnumerable<string>.
            RequireEnumerableStringProperty(
                type,
                "HotUpdateAssemblyNamesExcludePreserved",
                failures);

            // The generation plan reads HybridCLRSettings to resolve generated-asset fields.
            RequireReadableProperty(type, "HybridCLRSettings", failures);
        }

        private static void RequireStaticMethod(
            Type type,
            string methodName,
            Type[] parameterTypes,
            Type requiredReturnType,
            List<string> failures)
        {
            if (type == null)
            {
                failures.Add(
                    $"HybridCLR type hosting {methodName} is unavailable. "
                    + HybridCLRPackageApi.DescribeResolution());
                return;
            }

            MethodInfo method = ReflectionCache.GetMethod(
                type,
                methodName,
                PublicStatic,
                parameterTypes);
            string signature = $"{methodName}({FormatParameters(parameterTypes)})";
            if (method == null)
            {
                failures.Add($"{type.FullName}.{signature} is unavailable.");
                return;
            }

            if (requiredReturnType != null && method.ReturnType != requiredReturnType)
            {
                failures.Add(
                    $"{type.FullName}.{signature} must return {requiredReturnType.Name} but returns {method.ReturnType.Name}.");
            }
        }

        private static void RequireStringProperty(Type type, string propertyName, List<string> failures)
        {
            PropertyInfo property = ResolveStaticProperty(type, propertyName, failures);
            if (property != null && property.PropertyType != typeof(string))
            {
                failures.Add(
                    $"{type.FullName}.{propertyName} must return string but returns {property.PropertyType.Name}.");
            }
        }

        private static void RequireEnumerableStringProperty(
            Type type, string propertyName, List<string> failures)
        {
            PropertyInfo property = ResolveStaticProperty(type, propertyName, failures);
            if (property != null
                && !typeof(IEnumerable<string>).IsAssignableFrom(property.PropertyType))
            {
                failures.Add(
                    $"{type.FullName}.{propertyName} must return IEnumerable<string> but returns {property.PropertyType.Name}.");
            }
        }

        private static void RequireReadableProperty(Type type, string propertyName, List<string> failures)
        {
            ResolveStaticProperty(type, propertyName, failures);
        }

        private static PropertyInfo ResolveStaticProperty(
            Type type, string propertyName, List<string> failures)
        {
            if (type == null)
            {
                failures.Add(
                    $"HybridCLR type hosting {propertyName} is unavailable. "
                    + HybridCLRPackageApi.DescribeResolution());
                return null;
            }

            PropertyInfo property = ReflectionCache.GetProperty(type, propertyName, PublicStatic);
            if (property == null || !property.CanRead)
            {
                failures.Add($"{type.FullName}.{propertyName} is unavailable.");
                return null;
            }

            return property;
        }

        private static string FormatParameters(Type[] parameterTypes)
        {
            if (parameterTypes == null || parameterTypes.Length == 0)
            {
                return string.Empty;
            }

            var names = new string[parameterTypes.Length];
            for (int index = 0; index < parameterTypes.Length; index++)
            {
                names[index] = parameterTypes[index].Name;
            }

            return string.Join(", ", names);
        }
    }
}
