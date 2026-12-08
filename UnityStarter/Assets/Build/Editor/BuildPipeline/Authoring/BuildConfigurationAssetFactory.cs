using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Single creation gate for persistent configuration assets. Rejects types
    /// without a dedicated MonoScript and verifies the saved YAML before wiring.
    /// </summary>
    public static class BuildConfigurationAssetFactory
    {
        /// <summary>Validates that a type can be persisted as a main asset.</summary>
        public static bool ValidateConfigurationType(Type type, out string error)
        {
            error = string.Empty;
            if (type == null)
            {
                error = "A configuration type is required.";
                return false;
            }

            if (!typeof(ScriptableObject).IsAssignableFrom(type)
                || type.IsAbstract
                || type.ContainsGenericParameters)
            {
                error = $"'{type.FullName}' must be a concrete ScriptableObject type.";
                return false;
            }

            if (type.GetConstructor(Type.EmptyTypes) == null)
            {
                error = $"'{type.FullName}' must have a public parameterless constructor.";
                return false;
            }

            ScriptableObject probe = null;
            try
            {
                probe = ScriptableObject.CreateInstance(type);
                MonoScript monoScript = MonoScript.FromScriptableObject(probe);
                string scriptPath = monoScript == null
                    ? string.Empty
                    : AssetDatabase.GetAssetPath(monoScript);

                if (string.IsNullOrWhiteSpace(scriptPath))
                {
                    error =
                        $"'{type.Name}' has no dedicated MonoScript. Move it into a source file "
                        + $"named '{type.Name}.cs'; Unity otherwise writes m_Script: {{fileID: 0}} "
                        + "and the asset cannot be referenced reliably.";
                    return false;
                }

                if (!string.Equals(
                        Path.GetFileNameWithoutExtension(scriptPath),
                        type.Name,
                        StringComparison.Ordinal))
                {
                    error =
                        $"'{type.Name}' resolves to '{scriptPath}'. A ScriptableObject asset type "
                        + $"must be the primary class of '{type.Name}.cs', otherwise its script "
                        + "reference degrades to a class-identifier fallback.";
                    return false;
                }
            }
            catch (Exception exception)
            {
                error = $"Could not probe the MonoScript for '{type.Name}': {exception.Message}";
                return false;
            }
            finally
            {
                if (probe != null)
                {
                    UnityEngine.Object.DestroyImmediate(probe);
                }
            }

            return true;
        }

        /// <summary>Creates and assigns the asset atomically; rolls back on failure.</summary>
        public static bool TryCreateAndAssign(
            Type configurationType,
            string assetPath,
            Action<ScriptableObject> assign,
            out ScriptableObject created,
            out string error)
        {
            created = null;
            if (assign == null)
            {
                error = "An assignment callback is required.";
                return false;
            }

            if (!ValidateConfigurationType(configurationType, out error))
            {
                return false;
            }

            if (!ValidateAssetPath(assetPath, out error))
            {
                return false;
            }

            ScriptableObject instance = null;
            bool assigned = false;
            try
            {
                instance = ScriptableObject.CreateInstance(configurationType);
                instance.name = Path.GetFileNameWithoutExtension(assetPath);
                AssetDatabase.CreateAsset(instance, assetPath);
                Undo.RegisterCreatedObjectUndo(instance, "Create Build Configuration Asset");
                AssetDatabase.SaveAssetIfDirty(instance);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(
                    assetPath,
                    ImportAssetOptions.ForceSynchronousImport);

                if (!BuildConfigurationAuthoringIndex.HasResolvableScriptReference(assetPath))
                {
                    error =
                        $"Unity saved '{assetPath}' without a resolvable MonoScript reference. "
                        + $"Ensure '{configurationType.Name}' is the primary class of "
                        + $"'{configurationType.Name}.cs'. {ReadScriptDiagnostic(assetPath)} "
                        + "The asset was not kept.";
                    Rollback(assetPath);
                    return false;
                }

                assign(instance);
                assigned = true;
                EditorUtility.SetDirty(instance);
                AssetDatabase.SaveAssets();

                created = instance;
                error = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                if (!assigned)
                {
                    Rollback(assetPath);
                }

                error = $"Failed to create and assign '{assetPath}': {exception.Message}";
                return false;
            }
        }

        /// <summary>Builds a default asset name from a provider display name.</summary>
        public static string SuggestAssetName(string displayName, string fallbackTypeName)
        {
            string source = string.IsNullOrWhiteSpace(displayName)
                ? fallbackTypeName ?? "Configuration"
                : displayName;

            var builder = new StringBuilder(source.Length);
            foreach (char character in source)
            {
                if (char.IsLetterOrDigit(character))
                {
                    builder.Append(character);
                }
            }

            string stem = builder.ToString();
            if (string.IsNullOrWhiteSpace(stem))
            {
                stem = "Configuration";
            }

            if (stem.EndsWith("Config", StringComparison.OrdinalIgnoreCase)
                || stem.EndsWith("Configuration", StringComparison.OrdinalIgnoreCase))
            {
                return stem;
            }

            return stem + "Config";
        }

        private static bool ValidateAssetPath(string assetPath, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(assetPath))
            {
                error = "An asset path is required.";
                return false;
            }

            string normalized = assetPath.Replace('\\', '/');
            if (!normalized.StartsWith("Assets/", StringComparison.Ordinal)
                || normalized.Contains("..")
                || !normalized.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
            {
                error = $"'{assetPath}' must be a project-relative '.asset' path below Assets/.";
                return false;
            }

            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(normalized) != null
                || File.Exists(BuildConfigurationAuthoringIndex.ResolveProjectPath(normalized)))
            {
                error = $"An asset already exists at '{normalized}'. Choose a different name.";
                return false;
            }

            string directory = Path.GetDirectoryName(normalized)?.Replace('\\', '/');
            if (!string.IsNullOrWhiteSpace(directory) && !AssetDatabase.IsValidFolder(directory))
            {
                error = $"The destination folder '{directory}' does not exist.";
                return false;
            }

            return true;
        }

        private static void Rollback(string assetPath)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(assetPath)
                    && AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath) != null)
                {
                    AssetDatabase.DeleteAsset(assetPath);
                }
            }
            catch (Exception)
            {
                // Best-effort cleanup; the original error is returned to the caller.
            }
        }

        private static string ReadScriptDiagnostic(string assetPath)
        {
            try
            {
                string fullPath = BuildConfigurationAuthoringIndex.ResolveProjectPath(
                    assetPath);
                string[] lines = File.ReadAllLines(fullPath);
                string scriptLine = null;
                string classIdentifierLine = null;
                for (int index = 0; index < lines.Length; index++)
                {
                    string line = lines[index].Trim();
                    if (line.StartsWith("m_Script:", StringComparison.Ordinal)
                        && scriptLine == null)
                    {
                        scriptLine = line;
                    }
                    else if (line.StartsWith(
                                 "m_EditorClassIdentifier:",
                                 StringComparison.Ordinal)
                             && classIdentifierLine == null)
                    {
                        classIdentifierLine = line;
                    }
                }

                if (scriptLine == null && classIdentifierLine == null)
                {
                    return "No script fields were written.";
                }

                return (scriptLine ?? "No m_Script field was written.") + " "
                       + (classIdentifierLine
                          ?? "No m_EditorClassIdentifier field was written.");
            }
            catch (Exception exception)
            {
                return "Could not read the saved script field: " + exception.Message;
            }
        }
    }
}
