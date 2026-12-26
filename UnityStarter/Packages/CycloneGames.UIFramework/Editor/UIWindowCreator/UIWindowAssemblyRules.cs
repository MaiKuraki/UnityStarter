using System;
using System.Collections.Generic;

namespace CycloneGames.UIFramework.Editor
{
    internal readonly struct UIWindowAssemblyTarget
    {
        public readonly string Name;
        public readonly string Guid;
        public readonly string BoundaryPath;
        public readonly string DefinitionPath;
        public readonly string[] References;
        public readonly string[] IncludePlatforms;
        public readonly string[] ExcludePlatforms;
        public readonly bool HasConditionalActivation;
        public readonly bool AutoReferenced;
        public readonly bool NoEngineReferences;
        public readonly bool IsPredefined;

        public UIWindowAssemblyTarget(
            string name,
            string guid,
            string boundaryPath,
            string definitionPath,
            string[] references,
            string[] includePlatforms,
            string[] excludePlatforms,
            bool hasConditionalActivation,
            bool autoReferenced,
            bool noEngineReferences,
            bool isPredefined)
        {
            Name = name ?? string.Empty;
            Guid = guid ?? string.Empty;
            BoundaryPath = boundaryPath ?? string.Empty;
            DefinitionPath = definitionPath ?? string.Empty;
            References = references ?? Array.Empty<string>();
            IncludePlatforms = includePlatforms ?? Array.Empty<string>();
            ExcludePlatforms = excludePlatforms ?? Array.Empty<string>();
            HasConditionalActivation = hasConditionalActivation;
            AutoReferenced = autoReferenced;
            NoEngineReferences = noEngineReferences;
            IsPredefined = isPredefined;
        }

        public static UIWindowAssemblyTarget Predefined => new UIWindowAssemblyTarget(
            UIWindowAssemblyRules.PredefinedAssemblyName,
            string.Empty,
            "Assets",
            string.Empty,
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            false,
            true,
            false,
            true);
    }

    internal static class UIWindowAssemblyRules
    {
        internal const string RuntimeAssemblyName = "CycloneGames.UIFramework.Runtime";
        internal const string PredefinedAssemblyName = "Assembly-CSharp";

        internal static void ValidateViewAssembly(
            in UIWindowAssemblyTarget viewAssembly,
            in UIWindowAssemblyTarget runtimeAssembly,
            List<string> errors,
            Func<string, bool> isAssemblyActive = null)
        {
            ValidateGeneratedAssembly(
                "Window/View",
                viewAssembly,
                runtimeAssembly,
                errors,
                isAssemblyActive);
        }

        internal static void ValidatePresenterAssembly(
            in UIWindowAssemblyTarget viewAssembly,
            in UIWindowAssemblyTarget presenterAssembly,
            in UIWindowAssemblyTarget runtimeAssembly,
            List<string> errors,
            Func<string, bool> isAssemblyActive = null)
        {
            ValidateGeneratedAssembly(
                "Presenter",
                presenterAssembly,
                runtimeAssembly,
                errors,
                isAssemblyActive);
            if (!CanReference(presenterAssembly, viewAssembly))
            {
                errors.Add(
                    $"- Presenter assembly '{presenterAssembly.Name}' cannot reference generated view assembly " +
                    $"'{viewAssembly.Name}'. Add an explicit asmdef reference or choose compatible output folders.");
            }
        }

        internal static bool CanReference(
            in UIWindowAssemblyTarget source,
            in UIWindowAssemblyTarget target)
        {
            if (string.Equals(source.Name, target.Name, StringComparison.Ordinal))
            {
                return true;
            }

            if (source.IsPredefined)
            {
                return target.IsPredefined || target.AutoReferenced;
            }

            if (target.IsPredefined)
            {
                return false;
            }

            for (int i = 0; i < source.References.Length; i++)
            {
                string reference = source.References[i];
                if (string.Equals(reference, target.Name, StringComparison.Ordinal) ||
                    (!string.IsNullOrEmpty(target.Guid) &&
                     string.Equals(reference, "GUID:" + target.Guid, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }

            return false;
        }

        private static void ValidateGeneratedAssembly(
            string label,
            in UIWindowAssemblyTarget assembly,
            in UIWindowAssemblyTarget runtimeAssembly,
            List<string> errors,
            Func<string, bool> isAssemblyActive)
        {
            if (assembly.NoEngineReferences)
            {
                errors.Add(
                    $"- {label} assembly '{assembly.Name}' sets noEngineReferences=true and cannot compile UIWindow code.");
            }

            if (IsEditorOnly(assembly.IncludePlatforms))
            {
                errors.Add(
                    $"- {label} assembly '{assembly.Name}' is Editor-only. Generated window code must be available to Players.");
            }
            else if (!CompilesInEditor(assembly.IncludePlatforms, assembly.ExcludePlatforms))
            {
                errors.Add(
                    $"- {label} assembly '{assembly.Name}' does not compile in the Editor, so post-compile prefab binding cannot complete.");
            }

            // Only conditionally-activated assemblies can legitimately be absent from the graph; a plain
            // runtime assembly may be empty before its first generated script is compiled.
            if (assembly.HasConditionalActivation)
            {
                bool isActive = false;
                bool activeQueryFailed = false;
                try
                {
                    if (isAssemblyActive == null)
                    {
                        activeQueryFailed = true;
                        errors.Add(
                            $"- {label} assembly '{assembly.Name}' could not be checked against Unity's current Editor compilation graph: no active-assembly probe was supplied.");
                    }
                    else
                    {
                        isActive = isAssemblyActive(assembly.Name);
                    }
                }
                catch (Exception exception)
                {
                    activeQueryFailed = true;
                    errors.Add(
                        $"- {label} assembly '{assembly.Name}' could not be checked against Unity's current Editor compilation graph: {exception.Message}");
                }

                if (!isActive && !activeQueryFailed)
                {
                    errors.Add(
                        $"- {label} assembly '{assembly.Name}' is not active in Unity's current Editor compilation graph. " +
                        "Its defineConstraints/versionDefines are not satisfied in the current Editor compilation.");
                }
            }

            if (!CanReference(assembly, runtimeAssembly))
            {
                errors.Add(
                    $"- {label} assembly '{assembly.Name}' cannot reference '{RuntimeAssemblyName}'. " +
                    "Add an explicit asmdef reference or choose a compatible output folder.");
            }
        }

        private static bool IsEditorOnly(string[] includePlatforms)
        {
            return includePlatforms != null &&
                   includePlatforms.Length == 1 &&
                   string.Equals(includePlatforms[0], "Editor", StringComparison.OrdinalIgnoreCase);
        }

        private static bool CompilesInEditor(string[] includePlatforms, string[] excludePlatforms)
        {
            if (ContainsPlatform(excludePlatforms, "Editor"))
            {
                return false;
            }

            return includePlatforms == null ||
                   includePlatforms.Length == 0 ||
                   ContainsPlatform(includePlatforms, "Editor");
        }

        private static bool ContainsPlatform(string[] platforms, string value)
        {
            if (platforms == null)
            {
                return false;
            }

            for (int i = 0; i < platforms.Length; i++)
            {
                if (string.Equals(platforms[i], value, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
