using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [CustomEditor(typeof(AddressablesBuildConfiguration))]
    public sealed class AddressablesBuildConfigurationEditor : UnityEditor.Editor
    {
        private SerializedProperty buildRemoteCatalog;
        private SerializedProperty packageVersionOverride;
        private SerializedProperty copyToOutputDirectory;
        private SerializedProperty buildOutputDirectory;
        private SerializedProperty contentUpdateBaselineAsset;
        private SerializedProperty contentUpdateBaselinePath;
        private SerializedProperty allowExternalProfilePublicationSources;
        private SerializedProperty additionalPublicationRoots;
        private ReorderableList additionalPublicationRootList;

        private bool showBuildOptions = true;
        private bool showPublication = true;
        private bool showAdditionalPublicationRoots = true;
        private bool showBaseline;
        private bool showProviderDetails;
        private bool showValidation = true;
        private bool addressablesPackageAvailable;

        private void OnEnable()
        {
            buildRemoteCatalog = serializedObject.FindProperty("buildRemoteCatalog");
            packageVersionOverride =
                serializedObject.FindProperty("packageVersionOverride");
            copyToOutputDirectory = serializedObject.FindProperty("copyToOutputDirectory");
            buildOutputDirectory = serializedObject.FindProperty("buildOutputDirectory");
            contentUpdateBaselineAsset =
                serializedObject.FindProperty("contentUpdateBaselineAsset");
            contentUpdateBaselinePath =
                serializedObject.FindProperty("contentUpdateBaselinePath");
            allowExternalProfilePublicationSources =
                serializedObject.FindProperty(
                    "allowExternalProfilePublicationSources");
            additionalPublicationRoots =
                serializedObject.FindProperty("additionalPublicationRoots");
            additionalPublicationRootList = new ReorderableList(
                serializedObject,
                additionalPublicationRoots,
                draggable: true,
                displayHeader: false,
                displayAddButton: true,
                displayRemoveButton: true)
            {
                drawElementCallback = DrawAdditionalPublicationRoot,
                elementHeightCallback = index =>
                    EditorGUIUtility.singleLineHeight * 4f + 10f
            };
            addressablesPackageAvailable = ReflectionCache.GetType(
                "UnityEditor.AddressableAssets.Settings.AddressableAssetSettings")
                != null;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ValidationResult validation = ValidateConfiguration();
            BuildInspectorStatus overallStatus = validation.Errors.Count > 0
                ? new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "BLOCKED")
                : validation.Warnings.Count > 0
                    ? new BuildInspectorStatus(
                        BuildInspectorTone.Warning,
                        $"{validation.Warnings.Count} WARNING{(validation.Warnings.Count == 1 ? string.Empty : "S")}")
                    : new BuildInspectorStatus(
                        BuildInspectorTone.Ready,
                        "READY");

            BuildInspectorUi.DrawInspectorTitle(
                "Addressables Content",
                $"{GetPublicationMode()}  •  {GetBaselineMode()}  •  Package {(addressablesPackageAvailable ? "available" : "missing")}",
                BuildInspectorUi.ContentColor,
                overallStatus);

            DrawBuildOptions();
            DrawPublicationSection();
            DrawAdditionalPublicationRoots();
            DrawBaselineSection();
            DrawProviderDetails();

            serializedObject.ApplyModifiedProperties();
            DrawValidationSection(validation);
        }

        private void DrawBuildOptions()
        {
            showBuildOptions = BuildInspectorUi.DrawFoldoutHeader(
                "Build Options",
                showBuildOptions,
                BuildInspectorUi.SetupColor,
                new BuildInspectorStatus(
                    buildRemoteCatalog.boolValue
                        ? BuildInspectorTone.Info
                        : BuildInspectorTone.Neutral,
                    buildRemoteCatalog.boolValue ? "REMOTE" : "LOCAL"),
                "Catalog generation mode for this Addressables content invocation.");
            if (!showBuildOptions)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            EditorGUILayout.PropertyField(
                buildRemoteCatalog,
                new GUIContent(
                    "Build Remote Catalog",
                    "Generate a remote catalog for content delivered outside the Player."));
            EditorGUILayout.PropertyField(
                packageVersionOverride,
                new GUIContent(
                    "Package Version Override",
                    "Optional PackageVersion for this Addressables content set. Empty uses the build ContentVersion."));
            BuildInspectorUi.DrawMutedText(
                buildRemoteCatalog.boolValue
                    ? "A remote catalog is generated in addition to the local catalog."
                    : "Only the local catalog is generated.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawPublicationSection()
        {
            showPublication = BuildInspectorUi.DrawFoldoutHeader(
                "Publication",
                showPublication,
                BuildInspectorUi.ContentColor,
                new BuildInspectorStatus(
                    copyToOutputDirectory.boolValue
                        ? BuildInspectorTone.Ready
                        : BuildInspectorTone.Warning,
                    copyToOutputDirectory.boolValue ? "PUBLISH" : "CACHE ONLY"));
            if (!showPublication)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            EditorGUILayout.PropertyField(
                copyToOutputDirectory,
                new GUIContent(
                    "Copy To Output Directory",
                    "Publish the completed FileRegistry to the configured output roots."));
            if (!copyToOutputDirectory.boolValue)
            {
                BuildInspectorUi.DrawNotice(
                    "Build results remain only in the Addressables build cache and are not published as Build artifacts.",
                    BuildInspectorTone.Warning);
                BuildInspectorUi.EndPanel();
                return;
            }

            BuildAuthoringPathField.DrawProjectRelativeDirectory(
                buildOutputDirectory,
                new GUIContent(
                    "Publication Root",
                    "Project-relative output directory. Empty uses the invocation-isolated default layout."),
                AddressablesBuildConfiguration.DefaultBuildOutputBaseDirectory,
                allowEmpty: true);
            EditorGUILayout.PropertyField(
                allowExternalProfilePublicationSources,
                new GUIContent(
                    "Allow External Profile Sources",
                    "Permit dedicated CI-owned profile output directories outside the project."));
            if (allowExternalProfilePublicationSources.boolValue)
            {
                BuildInspectorUi.DrawNotice(
                    "External profile sources must be dedicated CI-owned local directories. URI, volume-root, protected, and reparse-point paths remain invalid.",
                    BuildInspectorTone.Warning);
            }

            string resolvedRoot = ResolvePublicationRoot();
            DrawReadOnlyValue(
                "Resolved Publication Root",
                resolvedRoot ?? "<invalid path>");
            var commands = new[]
            {
                new BuildInspectorCommand(
                    0,
                    new GUIContent("Copy Path", "Copy the resolved publication root."),
                    enabled: resolvedRoot != null),
                new BuildInspectorCommand(
                    1,
                    new GUIContent("Open Folder", "Reveal the publication root when it exists."),
                    enabled: resolvedRoot != null && Directory.Exists(resolvedRoot))
            };
            int command = BuildInspectorUi.DrawCommandGrid(
                commands,
                maximumColumns: 2);
            if (command == 0 && resolvedRoot != null)
            {
                EditorGUIUtility.systemCopyBuffer = resolvedRoot;
            }
            else if (command == 1 && resolvedRoot != null)
            {
                OpenBuildOutputFolder(resolvedRoot);
            }

            BuildInspectorUi.DrawMutedText(
                "The current FileRegistry publishes PlayerData, RemoteContent, BuildMetadata, and explicitly configured additional roots.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawAdditionalPublicationRoots()
        {
            showAdditionalPublicationRoots = BuildInspectorUi.DrawFoldoutHeader(
                "Additional Publication Roots",
                showAdditionalPublicationRoots,
                BuildInspectorUi.AdvancedColor,
                new BuildInspectorStatus(
                    additionalPublicationRoots.arraySize == 0
                        ? BuildInspectorTone.Neutral
                        : BuildInspectorTone.Info,
                    additionalPublicationRoots.arraySize == 0
                        ? "NONE"
                        : $"{additionalPublicationRoots.arraySize} MAPPING{(additionalPublicationRoots.arraySize == 1 ? string.Empty : "S")}"),
                "Explicit source-to-destination publication mappings.");
            if (!showAdditionalPublicationRoots)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            if (additionalPublicationRoots.arraySize == 0)
            {
                BuildInspectorUi.DrawMutedText(
                    "No additional mappings are configured. Add an entry only when Addressables profile roots need explicit publication.");
            }

            additionalPublicationRootList.DoLayoutList();
            BuildInspectorUi.EndPanel();
        }

        private void DrawAdditionalPublicationRoot(
            Rect rect,
            int index,
            bool isActive,
            bool isFocused)
        {
            SerializedProperty entry =
                additionalPublicationRoots.GetArrayElementAtIndex(index);
            float height = EditorGUIUtility.singleLineHeight;
            Rect sourceRect = new Rect(rect.x, rect.y, rect.width, height);
            Rect destinationRect = new Rect(
                rect.x,
                sourceRect.yMax + 2f,
                rect.width,
                height);
            SerializedProperty source =
                entry.FindPropertyRelative("sourceDirectory");
            SerializedProperty destination =
                entry.FindPropertyRelative("destinationFolder");
            EditorGUI.PropertyField(
                sourceRect,
                source,
                new GUIContent(
                    "Project-relative Source Root",
                    "Addressables artifact source root. It may be generated after this asset is configured."));
            EditorGUI.PropertyField(
                destinationRect,
                destination,
                new GUIContent(
                    "Destination Folder",
                    "Single safe folder name below the target publication directory."));

            string resolved = ResolveAdditionalPublicationSource(
                source.stringValue);
            string status = string.IsNullOrWhiteSpace(source.stringValue)
                ? "<not configured>"
                : resolved == null
                    ? "<invalid project-relative path>"
                    : Directory.Exists(resolved)
                        ? "FOUND"
                        : "MISSING (may be generated later)";
            Rect resolvedRect = new Rect(
                rect.x,
                destinationRect.yMax + 2f,
                rect.width,
                height);
            EditorGUI.SelectableLabel(
                resolvedRect,
                resolved == null
                    ? status
                    : $"{status}  {resolved}",
                EditorStyles.miniLabel);

            Rect commandsRect = new Rect(
                rect.x,
                resolvedRect.yMax + 2f,
                rect.width,
                height);
            float gap = 4f;
            float buttonWidth = Mathf.Max(
                1f,
                (commandsRect.width - gap * 2f) / 3f);
            Rect browseRect = new Rect(
                commandsRect.x,
                commandsRect.y,
                buttonWidth,
                height);
            Rect suggestRect = new Rect(
                browseRect.xMax + gap,
                commandsRect.y,
                buttonWidth,
                height);
            Rect revealRect = new Rect(
                suggestRect.xMax + gap,
                commandsRect.y,
                buttonWidth,
                height);
            if (GUI.Button(
                    browseRect,
                    new GUIContent(
                        "Browse Folder",
                        "Choose an existing folder inside the Unity project.")))
            {
                BrowseAdditionalPublicationSource(source);
            }

            using (new EditorGUI.DisabledScope(
                       string.IsNullOrWhiteSpace(source.stringValue)))
            {
                if (GUI.Button(
                        suggestRect,
                        new GUIContent(
                            "Suggest Destination",
                            "Use the source folder name as the destination folder.")))
                {
                    SuggestDestinationFolder(source, destination);
                }
            }

            using (new EditorGUI.DisabledScope(
                       resolved == null || !Directory.Exists(resolved)))
            {
                if (GUI.Button(
                        revealRect,
                        new GUIContent(
                            "Reveal",
                            "Reveal the resolved source directory.")))
                {
                    EditorUtility.RevealInFinder(resolved);
                }
            }
        }

        private static string ResolveAdditionalPublicationSource(
            string sourceDirectory)
        {
            if (string.IsNullOrWhiteSpace(sourceDirectory))
            {
                return null;
            }

            string projectRoot =
                Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            try
            {
                return BuildPathPolicy.ResolveBuildRoot(
                    projectRoot,
                    sourceDirectory.Trim());
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void BrowseAdditionalPublicationSource(
            SerializedProperty source)
        {
            string projectRoot =
                Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string selected = EditorUtility.OpenFolderPanel(
                "Select Addressables Source Root",
                projectRoot,
                string.Empty);
            if (string.IsNullOrEmpty(selected))
            {
                return;
            }

            string fullPath = Path.GetFullPath(selected);
            if (!BuildPathPolicy.IsStrictDescendant(projectRoot, fullPath))
            {
                EditorUtility.DisplayDialog(
                    "Invalid Source Root",
                    "Additional publication sources must be inside the Unity project. " +
                    "Standard Addressables profile roots outside the project are handled by Allow External Profile Sources.",
                    "OK");
                return;
            }

            source.stringValue = Path.GetRelativePath(projectRoot, fullPath)
                .Replace('\\', '/');
        }

        private static void SuggestDestinationFolder(
            SerializedProperty source,
            SerializedProperty destination)
        {
            string normalized = source.stringValue
                ?.Trim()
                ?.Replace('\\', '/')
                ?.TrimEnd('/');
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return;
            }

            int separator = normalized.LastIndexOf('/');
            string folderName = separator >= 0
                ? normalized.Substring(separator + 1)
                : normalized;
            try
            {
                BuildPathPolicy.ValidatePortableFileName(
                    folderName,
                    "Destination Folder");
                if (IsReservedDestination(folderName))
                {
                    throw new ArgumentException(
                        $"Destination Folder '{folderName}' is reserved by the Addressables publication layout.");
                }

                destination.stringValue = folderName;
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog(
                    "Cannot Suggest Destination",
                    exception.Message,
                    "OK");
            }
        }

        private static bool IsReservedDestination(string value)
        {
            return string.Equals(value, "PlayerData", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "RemoteContent", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "BuildMetadata", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "AddressablesArtifacts.json", StringComparison.OrdinalIgnoreCase);
        }

        private void DrawBaselineSection()
        {
            bool configured = HasConfiguredBaseline();
            showBaseline = BuildInspectorUi.DrawFoldoutHeader(
                "Content Update Baseline",
                showBaseline,
                BuildInspectorUi.AdvancedColor,
                new BuildInspectorStatus(
                    configured
                        ? BuildInspectorTone.Info
                        : BuildInspectorTone.Neutral,
                    configured ? "CONFIGURED" : "OPTIONAL"),
                "Official addressables_content_state.bin used only by Incremental invocations.");
            if (!showBaseline)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawMutedText(
                "Incremental content builds require a baseline from a previous clean publication. " +
                "Clean invocations ignore this baseline.");

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(
                contentUpdateBaselineAsset,
                new GUIContent(
                    "Baseline Asset",
                    "A previously published addressables_content_state.bin imported below Assets."));
            if (EditorGUI.EndChangeCheck()
                && contentUpdateBaselineAsset.objectReferenceValue != null)
            {
                contentUpdateBaselinePath.stringValue = string.Empty;
            }

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(
                contentUpdateBaselinePath,
                new GUIContent(
                    "Baseline Path",
                    "Portable project-relative path used when CI restores the baseline outside Assets."));
            if (EditorGUI.EndChangeCheck()
                && !string.IsNullOrWhiteSpace(contentUpdateBaselinePath.stringValue))
            {
                contentUpdateBaselineAsset.objectReferenceValue = null;
            }

            var commands = new[]
            {
                new BuildInspectorCommand(
                    0,
                    new GUIContent("Browse", "Select an addressables_content_state.bin inside the Unity project.")),
                new BuildInspectorCommand(
                    1,
                    new GUIContent("Clear", "Clear the configured baseline."),
                    enabled: configured)
            };
            int command = BuildInspectorUi.DrawCommandGrid(
                commands,
                maximumColumns: 2);
            if (command == 0)
            {
                BrowseContentUpdateBaseline();
            }
            else if (command == 1)
            {
                contentUpdateBaselineAsset.objectReferenceValue = null;
                contentUpdateBaselinePath.stringValue = string.Empty;
            }

            string baselinePath = GetConfiguredBaselineRelativePath();
            if (!string.IsNullOrWhiteSpace(baselinePath))
            {
                DrawReadOnlyValue("Baseline Relative Path", baselinePath);
                string absolute = ResolveProjectFile(baselinePath);
                DrawReadOnlyValue(
                    "Baseline Absolute Path",
                    absolute ?? "<invalid path>");
                if (absolute != null)
                {
                    var pathCommands = new[]
                    {
                        new BuildInspectorCommand(
                            0,
                            new GUIContent("Copy Absolute", "Copy the resolved baseline path.")),
                        new BuildInspectorCommand(
                            1,
                            new GUIContent("Reveal", "Reveal the baseline in the file browser."),
                            enabled: File.Exists(absolute))
                    };
                    int pathCommand = BuildInspectorUi.DrawCommandGrid(
                        pathCommands,
                        maximumColumns: 2);
                    if (pathCommand == 0)
                    {
                        EditorGUIUtility.systemCopyBuffer = absolute;
                    }
                    else if (pathCommand == 1 && File.Exists(absolute))
                    {
                        EditorUtility.RevealInFinder(absolute);
                    }
                }
            }

            BuildInspectorUi.EndPanel();
        }

        private void DrawProviderDetails()
        {
            showProviderDetails = BuildInspectorUi.DrawFoldoutHeader(
                "Provider Details",
                showProviderDetails,
                BuildInspectorUi.AdvancedColor,
                new BuildInspectorStatus(
                    addressablesPackageAvailable
                        ? BuildInspectorTone.Ready
                        : BuildInspectorTone.Error,
                    addressablesPackageAvailable ? "AVAILABLE" : "MISSING"),
                "Ownership and compatibility boundaries for the Addressables adapter.");
            if (!showProviderDetails)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawStatusRow(
                "Editor API",
                addressablesPackageAvailable
                    ? "AddressableAssetSettings available"
                    : "AddressableAssetSettings missing",
                addressablesPackageAvailable
                    ? BuildInspectorTone.Ready
                    : BuildInspectorTone.Error);
            BuildInspectorUi.DrawNotice(
                "The composable build pipeline owns the canonical content version. " +
                "This asset configures only Addressables build and publication behavior.",
                BuildInspectorTone.Info);
            BuildInspectorUi.DrawMutedText(
                "The optional adapter must match the installed Addressables API. CI applies the same publication barrier and recovery rules as local builds.");
            BuildInspectorUi.EndPanel();
        }

        private void DrawValidationSection(ValidationResult validation)
        {
            int issueCount = validation.Errors.Count + validation.Warnings.Count;
            showValidation = BuildInspectorUi.DrawFoldoutHeader(
                "Validation",
                showValidation,
                validation.Errors.Count == 0
                    ? BuildInspectorUi.SafetyColor
                    : BuildInspectorUi.HotUpdateColor,
                new BuildInspectorStatus(
                    validation.Errors.Count > 0
                        ? BuildInspectorTone.Error
                        : validation.Warnings.Count > 0
                            ? BuildInspectorTone.Warning
                            : BuildInspectorTone.Ready,
                    issueCount == 0
                        ? "READY"
                        : $"{issueCount} ISSUE{(issueCount == 1 ? string.Empty : "S")}"));
            if (!showValidation)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            if (issueCount == 0)
            {
                BuildInspectorUi.DrawStatusRow(
                    "Authoring",
                    "Ready for preflight",
                    BuildInspectorTone.Ready);
                BuildInspectorUi.DrawMutedText(
                    "Addressables settings, baseline evidence, publication ownership, and path safety are checked again before execution.");
            }
            else
            {
                for (int index = 0; index < validation.Errors.Count; index++)
                {
                    BuildInspectorUi.DrawNotice(
                        validation.Errors[index],
                        BuildInspectorTone.Error);
                }

                for (int index = 0; index < validation.Warnings.Count; index++)
                {
                    BuildInspectorUi.DrawNotice(
                        validation.Warnings[index],
                        BuildInspectorTone.Warning);
                }
            }

            BuildInspectorUi.EndPanel();
        }

        private ValidationResult ValidateConfiguration()
        {
            var result = new ValidationResult();
            if (!addressablesPackageAvailable)
            {
                result.Errors.Add(
                    "The Addressables package is not installed or its supported Editor API is unavailable.");
            }

            if (!string.IsNullOrWhiteSpace(packageVersionOverride.stringValue))
            {
                try
                {
                    BuildIdentityPolicy.ValidatePackageVersion(
                        packageVersionOverride.stringValue,
                        "Addressables PackageVersion");
                }
                catch (ArgumentException exception)
                {
                    result.Errors.Add(exception.Message);
                }
            }

            string publicationRoot = ResolvePublicationRoot();
            if (copyToOutputDirectory.boolValue)
            {
                if (publicationRoot == null)
                {
                    result.Errors.Add(
                        "Addressables publication root is invalid.");
                }
            }
            else
            {
                result.Warnings.Add(
                    "Build results will remain only in the Addressables build cache.");
            }

            if (allowExternalProfilePublicationSources.boolValue)
            {
                result.Warnings.Add(
                    "External Addressables profile publication sources are enabled. Ensure each source is dedicated and CI-owned.");
            }

            if (additionalPublicationRoots.arraySize > 0)
            {
                if (!copyToOutputDirectory.boolValue)
                {
                    result.Warnings.Add(
                        "Additional Publication Roots are ignored while Copy To Output Directory is disabled.");
                }
                else
                {
                    var destinations =
                        new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (int index = 0;
                         index < additionalPublicationRoots.arraySize;
                         index++)
                    {
                        SerializedProperty entry =
                            additionalPublicationRoots.GetArrayElementAtIndex(index);
                        string source = entry
                            .FindPropertyRelative("sourceDirectory")
                            .stringValue
                            ?.Trim();
                        string destination = entry
                            .FindPropertyRelative("destinationFolder")
                            .stringValue
                            ?.Trim();
                        if (string.IsNullOrWhiteSpace(source))
                        {
                            result.Errors.Add(
                                $"Additional publication root {index} requires a project-relative source directory.");
                        }
                        else
                        {
                            string resolved = ResolveAdditionalPublicationSource(source);
                            if (resolved == null)
                            {
                                result.Errors.Add(
                                    $"Additional publication root {index} must resolve inside the Unity project: '{source}'.");
                            }
                            else if (!Directory.Exists(resolved))
                            {
                                result.Warnings.Add(
                                    $"Additional publication root {index} does not exist yet and may be generated during the build: '{source}'.");
                            }
                        }

                        try
                        {
                            BuildPathPolicy.ValidatePortableFileName(
                                destination,
                                "Destination Folder");
                            if (IsReservedDestination(destination))
                            {
                                throw new ArgumentException(
                                    $"Destination Folder '{destination}' is reserved by the Addressables publication layout.");
                            }

                            if (!destinations.Add(destination))
                            {
                                throw new ArgumentException(
                                    $"Destination Folder '{destination}' is configured more than once.");
                            }
                        }
                        catch (Exception exception)
                        {
                            result.Errors.Add(
                                $"Additional publication root {index}: {exception.Message}");
                        }
                    }
                }
            }

            UnityEngine.Object asset = contentUpdateBaselineAsset.objectReferenceValue;
            string configuredPath = contentUpdateBaselinePath.stringValue;
            if (asset != null && !string.IsNullOrWhiteSpace(configuredPath))
            {
                result.Errors.Add(
                    "Choose either Baseline Asset or Baseline Path, not both.");
                return result;
            }

            string path = asset == null
                ? configuredPath
                : AssetDatabase.GetAssetPath(asset).Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(path))
            {
                return result;
            }

            try
            {
                BuildPathPolicy.ValidatePortableProjectRelativePath(
                    path,
                    "Addressables content update baseline");
                if (!string.Equals(
                        Path.GetExtension(path),
                        ".bin",
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException(
                        "The Addressables content update baseline must be a .bin file.");
                }

                string absolutePath = ResolveProjectFile(path);
                if (absolutePath == null || !File.Exists(absolutePath))
                {
                    result.Warnings.Add(
                        "The configured baseline is not present locally. CI must restore it before preflight.");
                }
            }
            catch (Exception exception)
            {
                result.Errors.Add(exception.Message);
            }

            return result;
        }

        private string ResolvePublicationRoot()
        {
            string path = buildOutputDirectory.stringValue;
            if (string.IsNullOrWhiteSpace(path))
            {
                path = AddressablesBuildConfiguration.DefaultBuildOutputBaseDirectory;
            }

            string projectRoot =
                Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            try
            {
                return BuildPathPolicy.ResolveBuildRoot(projectRoot, path.Trim());
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string ResolveProjectFile(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                return null;
            }

            try
            {
                string projectRoot =
                    Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                return Path.GetFullPath(Path.Combine(projectRoot, relativePath));
            }
            catch (Exception)
            {
                return null;
            }
        }

        private string GetConfiguredBaselineRelativePath()
        {
            UnityEngine.Object asset = contentUpdateBaselineAsset.objectReferenceValue;
            return asset == null
                ? contentUpdateBaselinePath.stringValue?.Replace('\\', '/')
                : AssetDatabase.GetAssetPath(asset).Replace('\\', '/');
        }

        private bool HasConfiguredBaseline()
        {
            return contentUpdateBaselineAsset.objectReferenceValue != null
                || !string.IsNullOrWhiteSpace(contentUpdateBaselinePath.stringValue);
        }

        private string GetPublicationMode()
        {
            return copyToOutputDirectory.boolValue
                ? "Published content"
                : "Build cache only";
        }

        private string GetBaselineMode()
        {
            return HasConfiguredBaseline()
                ? "Content update baseline configured"
                : "No incremental baseline";
        }

        private static void DrawReadOnlyValue(string label, string value)
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(
                string.IsNullOrWhiteSpace(value) ? "-" : value,
                EditorStyles.label,
                GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }

        private void BrowseContentUpdateBaseline()
        {
            string projectRoot = BuildAuthoringPathField.GetProjectRoot();
            string initialDirectory = projectRoot;
            if (!string.IsNullOrWhiteSpace(contentUpdateBaselinePath.stringValue))
            {
                string configured = ResolveProjectFile(
                    contentUpdateBaselinePath.stringValue);
                string configuredDirectory = configured == null
                    ? null
                    : Path.GetDirectoryName(configured);
                if (!string.IsNullOrEmpty(configuredDirectory)
                    && Directory.Exists(configuredDirectory))
                {
                    initialDirectory = configuredDirectory;
                }
            }

            string selected = EditorUtility.OpenFilePanel(
                "Select Addressables Content State",
                initialDirectory,
                "bin");
            if (string.IsNullOrEmpty(selected))
            {
                return;
            }

            if (!TryMakeProjectRelativeFile(
                    projectRoot,
                    selected,
                    out string relativePath))
            {
                EditorUtility.DisplayDialog(
                    "Invalid Content Update Baseline",
                    "The baseline must be a portable file inside the Unity project. CI may restore the file under a project-relative artifact directory before starting Unity.",
                    "OK");
                return;
            }

            UnityEngine.Object asset = relativePath.StartsWith(
                    "Assets/",
                    StringComparison.Ordinal)
                ? AssetDatabase.LoadMainAssetAtPath(relativePath)
                : null;
            contentUpdateBaselineAsset.objectReferenceValue = asset;
            contentUpdateBaselinePath.stringValue =
                asset == null ? relativePath : string.Empty;
        }

        private static bool TryMakeProjectRelativeFile(
            string projectRoot,
            string selectedFile,
            out string relativePath)
        {
            string root = Path.GetFullPath(projectRoot)
                .TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar);
            string file = Path.GetFullPath(selectedFile);
            if (!BuildPathPolicy.IsStrictDescendant(root, file))
            {
                relativePath = null;
                return false;
            }

            string prefix = root + Path.DirectorySeparatorChar;
            relativePath = file.Substring(prefix.Length).Replace('\\', '/');
            try
            {
                BuildPathPolicy.ValidatePortableProjectRelativePath(
                    relativePath,
                    "Addressables content update baseline");
                return string.Equals(
                    Path.GetExtension(relativePath),
                    ".bin",
                    StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException)
            {
                relativePath = null;
                return false;
            }
        }

        private static void OpenBuildOutputFolder(string resolvedRoot)
        {
            if (Directory.Exists(resolvedRoot))
            {
                EditorUtility.RevealInFinder(resolvedRoot);
                return;
            }

            Debug.LogWarning(
                $"[AddressablesBuildConfiguration] Folder not found: {resolvedRoot}");
        }

        private sealed class ValidationResult
        {
            internal List<string> Errors { get; } = new List<string>();
            internal List<string> Warnings { get; } = new List<string>();
        }
    }
}
