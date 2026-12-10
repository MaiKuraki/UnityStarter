using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace UnityStarter.Editor
{
    /// <summary>
    /// Imports TMP Essential Resources into the project tree, prunes the sample content the package
    /// brings, and lifts importer metadata that Unity 6.7 rejects.
    ///
    /// Shader presence is the trigger: TMP Settings can report a healthy install while every
    /// material renders through the error shader.
    /// </summary>
    [InitializeOnLoad]
    internal static class TMPEssentialsBootstrap
    {
        private const string PackageResourceRelativePath =
            "Package Resources/TMP Essential Resources.unitypackage";
        private const string ImportedRoot = "Assets/TextMesh Pro";
        private const string TargetRoot = "Assets/ThirdParty/TextMesh Pro";
        private const string RuntimeShaderPath = TargetRoot + "/Shaders/TMP_SDF.shader";
        private const string SettingsRelativePath = "/Resources/TMP Settings.asset";
        private const string DefaultFontRelativePath = "/Resources/Fonts & Materials";

        private const double RelocationWindowSeconds = 60.0;

        // AssetDatabase.MoveAsset runs inside the poll, so keep it off the per-frame path.
        private const double RelocationPollIntervalSeconds = 0.25;

        private static double relocationDeadline;
        private static double nextRelocationPollTime;
        private static byte[] pendingSettingsBackup;
        private static string pendingSettingsPath;

        static TMPEssentialsBootstrap()
        {
            relocationDeadline = EditorApplication.timeSinceStartup + RelocationWindowSeconds;
            EditorApplication.delayCall += EnsureEssentials;

            // The package import is asynchronous; poll until the tree lands.
            EditorApplication.update += TickRelocation;
        }

        private static void EnsureEssentials()
        {
            if (TryFinishRestore())
            {
                return;
            }

            UnityEditor.PackageManager.PackageInfo package =
                UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TMP_Settings).Assembly);
            if (package == null || string.IsNullOrEmpty(package.resolvedPath))
            {
                Debug.LogWarning(
                    "TMP package path could not be resolved. Import TMP Essential Resources manually.");
                return;
            }

            string packagePath = Path.Combine(package.resolvedPath, PackageResourceRelativePath);
            if (!File.Exists(packagePath))
            {
                Debug.LogWarning("TMP Essential Resources not found at " + packagePath);
                return;
            }

            pendingSettingsPath = TargetRoot + SettingsRelativePath;
            pendingSettingsBackup = File.Exists(pendingSettingsPath)
                ? File.ReadAllBytes(pendingSettingsPath)
                : null;

            // The import rewrites metadata from the package, so the version scan must run again.
            SessionState.SetBool(UnityVersionShim.FontMetadataScanKey, false);

            // A stale deadline would abandon the import that is about to start.
            relocationDeadline = EditorApplication.timeSinceStartup + RelocationWindowSeconds;

            UnityVersionShim.ImportPackage(packagePath);
            Debug.Log("Imported TMP Essential Resources from " + packagePath);
        }

        // Right after Library is cleared the importer is still running and AssetDatabase queries
        // report nothing exists, so wait for it to go idle.
        private static void TickRelocation()
        {
            if (EditorApplication.isUpdating || EditorApplication.isCompiling)
            {
                return;
            }

            if (EditorApplication.timeSinceStartup < nextRelocationPollTime)
            {
                return;
            }

            nextRelocationPollTime =
                EditorApplication.timeSinceStartup + RelocationPollIntervalSeconds;

            if (TryFinishRestore())
            {
                RestorePendingSettings();
                EditorApplication.update -= TickRelocation;
                return;
            }

            if (EditorApplication.timeSinceStartup > relocationDeadline)
            {
                EditorApplication.update -= TickRelocation;
            }
        }

        // True once the resources are in place and repaired, false while the import is running.
        private static bool TryFinishRestore()
        {
            if (!RelocateImportedResources() || !HasRuntimeShader())
            {
                return false;
            }

            PruneSampleContent();

            // Resolved here, not in the shim: calling back into this class would rebuild the CG0048
            // static dependency cycle.
            UnityVersionShim.UpgradeStaleFontMetadata(GetPhysicalPath(TargetRoot));
            return true;
        }

        // File.Exists, not AssetDatabase: LoadAssetAtPath returns null until the database finishes
        // importing, which would report a healthy install as missing and trigger a re-import.
        private static bool HasRuntimeShader()
        {
            return File.Exists(GetPhysicalPath(RuntimeShaderPath));
        }

        // The project ships its own Chinese font assets, so the bundled LiberationSans font and its
        // generated materials are dead weight after every import.
        private static void PruneSampleContent()
        {
            DeleteFolder(TargetRoot + "/Fonts");
            DeleteFolder(TargetRoot + DefaultFontRelativePath);
            DeleteFolder(TargetRoot + "/Sprites");
            DeleteFolder(TargetRoot + "/Resources/Sprite Assets");
            DeleteFolder(TargetRoot + "/Documentation");
        }

        private static void DeleteFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
            {
                AssetDatabase.DeleteAsset(assetPath);
            }
        }

        // The import overwrites TMP Settings with Unity defaults; put the authored values back so the
        // default font and fallback chain survive.
        private static void RestorePendingSettings()
        {
            if (pendingSettingsBackup == null || !File.Exists(pendingSettingsPath))
            {
                return;
            }

            File.WriteAllBytes(pendingSettingsPath, pendingSettingsBackup);
            AssetDatabase.ImportAsset(pendingSettingsPath);
            pendingSettingsBackup = null;
            Debug.Log("Restored TMP Settings from before the import.");
        }

        // True once the target exists or nothing is left to move. A failed move logs a warning and
        // still returns true, so the caller does not read it as "import not finished".
        private static bool RelocateImportedResources()
        {
            bool targetExists = AssetDatabase.IsValidFolder(TargetRoot);
            if (!AssetDatabase.IsValidFolder(ImportedRoot))
            {
                return targetExists;
            }

            if (targetExists)
            {
                if (MergeMissingAssetChildren(ImportedRoot, TargetRoot))
                {
                    AssetDatabase.DeleteAsset(ImportedRoot);
                }
                else
                {
                    Debug.LogWarning(
                        "Some TMP Essential Resources could not be merged into " + TargetRoot + ".");
                }

                return true;
            }

            EnsureAssetFolder(TargetRoot);
            string error = AssetDatabase.MoveAsset(ImportedRoot, TargetRoot);
            if (!string.IsNullOrEmpty(error))
            {
                Debug.LogWarning("Could not move TMP Essential Resources: " + error);
                return true;
            }

            Debug.Log("Moved TMP Essential Resources to " + TargetRoot);
            return true;
        }

        // Creates the destination's parent folders only: MoveAsset needs the leaf to be absent.
        private static void EnsureAssetFolder(string assetPath)
        {
            string[] segments = assetPath.Split('/');
            string current = segments[0];
            for (int index = 1; index < segments.Length - 1; index++)
            {
                if (!AssetDatabase.IsValidFolder(current))
                {
                    return;
                }

                string next = current + "/" + segments[index];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[index]);
                }

                current = next;
            }
        }

        private static bool MergeMissingAssetChildren(string sourceRoot, string targetRoot)
        {
            string sourcePhysical = GetPhysicalPath(sourceRoot);
            string targetPhysical = GetPhysicalPath(targetRoot);
            if (!Directory.Exists(sourcePhysical))
            {
                return true;
            }

            bool complete = true;
            foreach (string sourceDirectory in Directory.GetDirectories(sourcePhysical))
            {
                string name = Path.GetFileName(sourceDirectory);
                complete &= MoveMissingAsset(
                    sourceRoot + "/" + name,
                    targetRoot + "/" + name);
            }

            foreach (string sourceFile in Directory.GetFiles(sourcePhysical))
            {
                if (sourceFile.EndsWith(".meta", StringComparison.Ordinal))
                {
                    continue;
                }

                string name = Path.GetFileName(sourceFile);
                string targetPath = Path.Combine(targetPhysical, name);
                if (File.Exists(targetPath) || Directory.Exists(targetPath))
                {
                    continue;
                }

                complete &= MoveMissingAsset(
                    sourceRoot + "/" + name,
                    targetRoot + "/" + name);
            }

            return complete;
        }

        private static bool MoveMissingAsset(string sourceAssetPath, string targetAssetPath)
        {
            if (AssetDatabase.IsValidFolder(targetAssetPath))
            {
                return MergeMissingAssetChildren(sourceAssetPath, targetAssetPath);
            }

            if (File.Exists(GetPhysicalPath(targetAssetPath)))
            {
                return true;
            }

            string error = AssetDatabase.MoveAsset(sourceAssetPath, targetAssetPath);
            if (string.IsNullOrEmpty(error))
            {
                return true;
            }

            Debug.LogWarning(
                "Could not move TMP asset '" + sourceAssetPath +
                "' to '" + targetAssetPath + "': " + error);
            return false;
        }

        private static string GetPhysicalPath(string assetPath)
        {
            return Path.Combine(
                Path.GetDirectoryName(Application.dataPath),
                assetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        /// <summary>
        /// Editor API branches for this bootstrap, the seam <c>UnityEngineIdentityShim</c> plays for
        /// the Build editor code.
        /// </summary>
        private static class UnityVersionShim
        {
            /// <summary>
            /// Unity 6.7 obsoleted <c>AssetDatabase.ImportPackage</c> in favour of
            /// <c>AssetPackage.Package.Import</c>, which earlier editors do not have. Both take the
            /// interactive flag; this bootstrap never wants the dialog.
            /// </summary>
            internal static void ImportPackage(string packagePath)
            {
#if UNITY_6000_7_OR_NEWER
                UnityEditor.AssetPackage.Package.Import(packagePath, false);
#else
                AssetDatabase.ImportPackage(packagePath, false);
#endif
            }

            internal const string FontMetadataScanKey =
                "UnityStarter.TMPEssentialsBootstrap.FontMetadataScan";

#if UNITY_6000_7_OR_NEWER
            // Unity 6.7 rejects TrueTypeFontImporter blocks below serializedVersion 4. 2022.3, 6.0 and
            // 6.3 read either version silently, so the upgrade only runs here.
            private const int MinimumTrueTypeFontImporterVersion = 4;
            private const string ImporterKey = "TrueTypeFontImporter:";

            private static readonly Regex ImporterVersionPattern = new Regex(
                @"^[ \t]+serializedVersion:[ \t]*(?<version>[0-9]+)[ \t]*\r?$",
                RegexOptions.Multiline | RegexOptions.CultureInvariant);
#endif

            /// <summary>
            /// Rewrites stale <c>TrueTypeFontImporter</c> blocks under the physical root to the version
            /// the running editor accepts. Only the version number changes, so guid, authored fields
            /// and line endings survive, and fields added after version 2 fall back to the defaults
            /// Unity's own upgrade path writes.
            ///
            /// A re-save alone is not enough: <c>AssetImporter.SaveAndReimport</c> writes the block
            /// back at the version it loaded.
            /// </summary>
            internal static void UpgradeStaleFontMetadata(string physicalRoot)
            {
#if UNITY_6000_7_OR_NEWER
                // Idempotent, so one pass per session; EnsureEssentials clears the flag before each
                // import.
                if (SessionState.GetBool(FontMetadataScanKey, false))
                {
                    return;
                }

                SessionState.SetBool(FontMetadataScanKey, true);

                if (!Directory.Exists(physicalRoot))
                {
                    return;
                }

                foreach (string metaPath in Directory.GetFiles(
                             physicalRoot,
                             "*.meta",
                             SearchOption.AllDirectories))
                {
                    if (!TryBumpImporterVersion(metaPath))
                    {
                        continue;
                    }

                    string assetPath = ToAssetPath(metaPath);
                    AssetDatabase.ImportAsset(
                        assetPath,
                        ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                    Debug.Log("Upgraded stale TrueTypeFontImporter metadata: " + assetPath);
                }
#endif
            }

#if UNITY_6000_7_OR_NEWER
            private static bool TryBumpImporterVersion(string metaPath)
            {
                string text = File.ReadAllText(metaPath);
                int blockStart = text.IndexOf(ImporterKey, StringComparison.Ordinal);
                if (blockStart < 0)
                {
                    return false;
                }

                Match match = ImporterVersionPattern.Match(text, blockStart);
                if (!match.Success || match.Index >= FindBlockEnd(text, blockStart))
                {
                    return false;
                }

                Group version = match.Groups["version"];
                if (!int.TryParse(
                        version.Value,
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out int current)
                    || current >= MinimumTrueTypeFontImporterVersion)
                {
                    return false;
                }

                string replacement =
                    MinimumTrueTypeFontImporterVersion.ToString(CultureInfo.InvariantCulture);
                File.WriteAllText(
                    metaPath,
                    text.Substring(0, version.Index)
                    + replacement
                    + text.Substring(version.Index + version.Length));
                return true;
            }

            // The importer block ends at the next key starting in column zero.
            private static int FindBlockEnd(string text, int blockStart)
            {
                int lineEnd = text.IndexOf('\n', blockStart);
                while (lineEnd >= 0 && lineEnd + 1 < text.Length)
                {
                    int lineStart = lineEnd + 1;
                    char first = text[lineStart];
                    if (first != ' ' && first != '\t' && first != '\r' && first != '\n')
                    {
                        return lineStart;
                    }

                    lineEnd = text.IndexOf('\n', lineStart);
                }

                return text.Length;
            }

            private static string ToAssetPath(string physicalPath)
            {
                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                string relative = physicalPath
                    .Substring(projectRoot.Length)
                    .Replace(Path.DirectorySeparatorChar, '/')
                    .TrimStart('/');
                const string metaSuffix = ".meta";
                return relative.EndsWith(metaSuffix, StringComparison.OrdinalIgnoreCase)
                    ? relative.Substring(0, relative.Length - metaSuffix.Length)
                    : relative;
            }
#endif
        }
    }
}
