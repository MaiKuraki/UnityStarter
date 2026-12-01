using System;
using System.Reflection;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Reflective access to the HybridCLR editor API. Type names moved between
    /// package versions (8.x <c>HybridCLR.Editor.*</c> vs 9.x
    /// <c>HybridCLR.Commands/Installer</c>); resolve them here so upgrades do not
    /// touch call sites. Batch-mode Unity may not load unreferenced asmdef
    /// assemblies, so resolution force-loads <c>HybridCLR.Editor</c> first.
    /// </summary>
    internal static class HybridCLRPackageApi
    {
        private const string EditorAssemblyName = "HybridCLR.Editor";

        private static readonly string[] PrebuildCommandCandidates =
        {
            "HybridCLR.Commands.PrebuildCommand",              // 9.x
            "HybridCLR.Editor.Commands.PrebuildCommand",       // 8.x
        };

        private static readonly string[] CompileDllCommandCandidates =
        {
            "HybridCLR.Commands.CompileDllCommand",            // 9.x
            "HybridCLR.Editor.Commands.CompileDllCommand",     // 8.x
        };

        private static readonly string[] InstallerControllerCandidates =
        {
            "HybridCLR.Installer.InstallerController",         // 9.x
            "HybridCLR.Editor.Installer.InstallerController",  // 8.x
        };

        private static readonly string[] SettingsUtilCandidates =
        {
            "HybridCLR.SettingsUtil",                          // 9.x
            "HybridCLR.Editor.SettingsUtil",                   // 8.x
        };

        private static bool _editorAssemblyLoadAttempted;
        private static Type _prebuildCommand;
        private static Type _compileDllCommand;
        private static Type _installerController;
        private static Type _settingsUtil;

        /// <summary>True when the HybridCLR editor assembly is resolvable.</summary>
        public static bool IsPackageAvailable => InstallerController != null;

        /// <summary><c>PrebuildCommand.GenerateAll()</c> for clean generations.</summary>
        public static Type PrebuildCommand => Resolve(ref _prebuildCommand, PrebuildCommandCandidates);

        /// <summary><c>CompileDllCommand.CompileDll(BuildTarget)</c> for incremental generations.</summary>
        public static Type CompileDllCommand => Resolve(ref _compileDllCommand, CompileDllCommandCandidates);

        /// <summary>Installer controller for toolchain provisioning and version probing.</summary>
        public static Type InstallerController => Resolve(ref _installerController, InstallerControllerCandidates);

        /// <summary>Settings utility: target-directory resolvers and the <c>HybridCLRSettings</c> singleton.</summary>
        public static Type SettingsUtil => Resolve(ref _settingsUtil, SettingsUtilCandidates);

        /// <summary>Loads the HybridCLR editor assembly if Unity has not already. A missing package is not an error.</summary>
        public static void EnsureEditorAssemblyLoaded()
        {
            if (_editorAssemblyLoadAttempted)
            {
                return;
            }

            _editorAssemblyLoadAttempted = true;
            if (ProbeAnyCandidate())
            {
                return;
            }

            try
            {
                Assembly.Load(EditorAssemblyName);
            }
            catch
            {
                // Package not installed; resolvers return null and callers decide
                // whether that is acceptable for the current recipe.
            }
        }

        /// <summary>Reads the live <c>HybridCLRSettings</c> singleton from <c>SettingsUtil</c>.</summary>
        public static bool TryGetSettingsInstance(out object settingsInstance)
        {
            settingsInstance = null;
            Type settingsUtilType = SettingsUtil;
            if (settingsUtilType == null)
            {
                return false;
            }

            PropertyInfo property = ReflectionCache.GetProperty(
                settingsUtilType, "HybridCLRSettings", BindingFlags.Public | BindingFlags.Static);
            if (property == null || !property.CanRead)
            {
                return false;
            }

            settingsInstance = property.GetValue(null, null);
            return settingsInstance != null;
        }

        /// <summary>
        /// Writes <c>HybridCLRSettings.enable</c> in memory only. The package's
        /// <c>SettingsUtil.Enable</c> setter saves to disk, which would dirty the
        /// tracked workspace on CI. Package build callbacks read the same
        /// singleton, so the session-local value is what they see.
        /// </summary>
        public static bool TrySetSettingsEnableInMemory(bool enable)
        {
            if (!TryGetSettingsInstance(out object settingsInstance))
            {
                return false;
            }

            FieldInfo field = settingsInstance.GetType().GetField(
                "enable", BindingFlags.Public | BindingFlags.Instance);
            if (field == null || field.FieldType != typeof(bool))
            {
                return false;
            }

            field.SetValue(settingsInstance, enable);
            return true;
        }

        /// <summary>Reads the current <c>HybridCLRSettings.enable</c> value. False when the package is unavailable.</summary>
        public static bool TryGetSettingsEnable(out bool enable)
        {
            enable = false;
            if (!TryGetSettingsInstance(out object settingsInstance))
            {
                return false;
            }

            FieldInfo field = settingsInstance.GetType().GetField(
                "enable", BindingFlags.Public | BindingFlags.Instance);
            if (field == null || field.FieldType != typeof(bool))
            {
                return false;
            }

            enable = (bool)field.GetValue(settingsInstance);
            return true;
        }

        /// <summary>Resolution summary for diagnostics.</summary>
        public static string DescribeResolution()
        {
            return "HybridCLR package API resolution: "
                + $"PrebuildCommand={Describe(_prebuildCommand, PrebuildCommandCandidates)}, "
                + $"CompileDllCommand={Describe(_compileDllCommand, CompileDllCommandCandidates)}, "
                + $"InstallerController={Describe(_installerController, InstallerControllerCandidates)}, "
                + $"SettingsUtil={Describe(_settingsUtil, SettingsUtilCandidates)}";
        }

        private static Type Resolve(ref Type cacheField, string[] candidates)
        {
            if (cacheField != null)
            {
                return cacheField;
            }

            EnsureEditorAssemblyLoaded();
            cacheField = FindFirstCandidate(candidates);
            return cacheField;
        }

        private static bool ProbeAnyCandidate()
        {
            return FindFirstCandidate(InstallerControllerCandidates) != null
                || FindFirstCandidate(SettingsUtilCandidates) != null
                || FindFirstCandidate(PrebuildCommandCandidates) != null
                || FindFirstCandidate(CompileDllCommandCandidates) != null;
        }

        private static Type FindFirstCandidate(string[] candidates)
        {
            for (int index = 0; index < candidates.Length; index++)
            {
                Type type = ReflectionCache.GetType(candidates[index]);
                if (type != null)
                {
                    return type;
                }
            }

            return null;
        }

        private static string Describe(Type resolved, string[] candidates)
        {
            if (resolved != null)
            {
                return resolved.FullName;
            }

            return "unresolved (candidates: " + string.Join(" | ", candidates) + ")";
        }
    }
}
