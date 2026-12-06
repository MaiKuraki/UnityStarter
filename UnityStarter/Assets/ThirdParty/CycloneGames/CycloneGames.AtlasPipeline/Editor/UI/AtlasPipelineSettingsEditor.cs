using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace CycloneGames.AtlasPipeline
{
    [CustomEditor(typeof(AtlasPipelineSettings))]
    public sealed class AtlasPipelineSettingsEditor : UnityEditor.Editor
    {
        private static readonly GUIContent OpenWindowContent = new GUIContent(
            "Open Atlas Pipeline",
            "Open the full Atlas Pipeline authoring window.");

        private static readonly GUIContent PingSettingsContent = new GUIContent(
            "Ping Settings Asset",
            "Select the settings asset in the Project window.");

        private SerializedProperty _schemaVersion;
        private SerializedProperty _autoImport;
        private SerializedProperty _autoGenerateAtlases;
        private SerializedProperty _manifestPath;
        private SerializedProperty _manifestGuid;
        private SerializedProperty _ruleAssetFolder;
        private SerializedProperty _ruleAssetFolderGuid;
        private SerializedProperty _outputAtlasFolder;
        private SerializedProperty _outputAtlasFolderGuid;
        private SerializedProperty _atlasPadding;
        private SerializedProperty _enableRotation;
        private SerializedProperty _enableTightPacking;
        private SerializedProperty _atlasReadable;
        private SerializedProperty _enableAlphaDilation;
        private SerializedProperty _blockOffset;
        private SerializedProperty _includeInBuild;
        private SerializedProperty _asciiOnlyNames;
        private SerializedProperty _atlasKeyCasing;
        private SerializedProperty _collisionSafeAtlasKeys;
        private SerializedProperty _autoPageOverflowingAtlases;
        private SerializedProperty _globalExcludedFolderPaths;
        private SerializedProperty _importRules;
        private SerializedProperty _ruleAssets;
        private ReorderableList _ruleAssetsList;
        private ReorderableList _globalExcludedFolderPathsList;

        private SerializedProperty[] _remainingProperties =
            Array.Empty<SerializedProperty>();
        private string _bindingError;
        private bool _showPipelineBehavior = true;
        private bool _showProjectPaths = true;
        private bool _showNaming = true;
        private bool _showPacking = true;
        private bool _showRules = true;
        private bool _showExclusions;
        private bool _showAdvanced;
        private bool _saveScheduled;
        private bool _pipelineRefreshScheduled;

        private void OnEnable()
        {
            try
            {
                _schemaVersion = Require("schemaVersion");
                _autoImport = Require("autoImport");
                _autoGenerateAtlases = Require("autoGenerateAtlases");
                _manifestPath = Require("manifestPath");
                _manifestGuid = Require("manifestGuid");
                _ruleAssetFolder = Require("ruleAssetFolder");
                _ruleAssetFolderGuid = Require("ruleAssetFolderGuid");
                _outputAtlasFolder = Require("outputAtlasFolder");
                _outputAtlasFolderGuid = Require("outputAtlasFolderGuid");
                _atlasPadding = Require("atlasPadding");
                _enableRotation = Require("enableRotation");
                _enableTightPacking = Require("enableTightPacking");
                _atlasReadable = Require("atlasReadable");
                _enableAlphaDilation = Require("enableAlphaDilation");
                _blockOffset = Require("blockOffset");
                _includeInBuild = Require("includeInBuild");
                _asciiOnlyNames = Require("asciiOnlyNames");
                _atlasKeyCasing = Require("atlasKeyCasing");
                _collisionSafeAtlasKeys = Require("collisionSafeAtlasKeys");
                _autoPageOverflowingAtlases =
                    Require("autoPageOverflowingAtlases");
                _globalExcludedFolderPaths =
                    Require("globalExcludedFolderPaths");
                _importRules = Require("importRules");
                _ruleAssets = Require("ruleAssets");
                BuildInlineLists();
                _remainingProperties = CollectRemainingProperties();
            }
            catch (Exception exception)
            {
                _bindingError = exception.Message;
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            AtlasPipelineSettings settings = (AtlasPipelineSettings)target;
            bool manifestExists = FileExists(settings.NormalizedManifestPath);
            bool ruleFolderExists =
                AssetDatabase.IsValidFolder(settings.NormalizedRuleAssetFolder);
            bool outputFolderExists =
                AssetDatabase.IsValidFolder(settings.NormalizedOutputAtlasFolder);
            int ruleCount = settings.ImportRules?.Count ?? 0;
            int inlineRuleCount = settings.HasInlineRulesOnly
                ? ruleCount
                : 0;
            string lookupError = AtlasPipeline.SettingsLookupError;

            bool hasError = !string.IsNullOrWhiteSpace(lookupError)
                || !settings.IsManifestPathValid
                || !settings.IsOutputFolderValid
                || !outputFolderExists;
            bool needsAttention = !manifestExists
                || !settings.IsRuleAssetFolderValid
                || ruleCount == 0;
            string badge = hasError
                ? "INVALID"
                : needsAttention
                    ? "CHECK"
                    : "READY";
            Color badgeColor = hasError
                ? AtlasInspectorUiUtility.ErrorColor
                : needsAttention
                    ? AtlasInspectorUiUtility.WarningColor
                    : AtlasInspectorUiUtility.SuccessColor;

            AtlasInspectorUiUtility.DrawInspectorTitle(
                "Atlas Pipeline Settings",
                "Project-wide import, packing, manifest, and rule configuration.",
                AtlasInspectorUiUtility.ArtColor,
                badge,
                badgeColor);
            DrawHeaderActions();

            if (!string.IsNullOrWhiteSpace(_bindingError))
            {
                EditorGUILayout.HelpBox(
                    "The Atlas Pipeline settings layout could not be bound: "
                    + _bindingError,
                    MessageType.Error);
                DrawDefaultInspector();
                return;
            }

            DrawStatusPanel(
                settings,
                manifestExists,
                ruleFolderExists,
                outputFolderExists,
                ruleCount,
                lookupError);

            DrawPipelineBehavior();
            DrawProjectPaths();
            DrawNaming();
            DrawPacking();
            DrawRules(ruleCount, inlineRuleCount);
            DrawExclusions();
            DrawAdvanced();

            if (serializedObject.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(settings);
                ScheduleSave();
                SchedulePipelineRefresh();
            }
        }

        private void OnDisable()
        {
            if (_saveScheduled)
            {
                SaveSettings();
            }
        }

        private void DrawHeaderActions()
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(OpenWindowContent, GUILayout.Height(26f)))
            {
                AtlasPipelineWindow.ShowWindow();
            }

            if (GUILayout.Button(PingSettingsContent, GUILayout.Height(26f)))
            {
                Selection.activeObject = target;
                EditorGUIUtility.PingObject(target);
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(3f);
        }

        private void DrawStatusPanel(
            AtlasPipelineSettings settings,
            bool manifestExists,
            bool ruleFolderExists,
            bool outputFolderExists,
            int ruleCount,
            string lookupError)
        {
            AtlasInspectorUiUtility.BeginPanel();
            AtlasInspectorUiUtility.DrawStatusRow(
                "Manifest",
                !settings.IsManifestPathValid
                    ? "INVALID"
                    : manifestExists
                        ? "FOUND"
                        : "MISSING",
                !settings.IsManifestPathValid
                    ? AtlasInspectorUiUtility.ErrorColor
                    : manifestExists
                        ? AtlasInspectorUiUtility.SuccessColor
                        : AtlasInspectorUiUtility.WarningColor);
            AtlasInspectorUiUtility.DrawStatusRow(
                "Rule Assets",
                ruleCount.ToString(),
                ruleCount > 0
                    ? AtlasInspectorUiUtility.SuccessColor
                    : AtlasInspectorUiUtility.WarningColor);
            AtlasInspectorUiUtility.DrawStatusRow(
                "Default Rule Folder",
                !settings.IsRuleAssetFolderValid
                    ? "INVALID"
                    : ruleFolderExists
                        ? "FOUND"
                        : "CREATED ON DEMAND",
                !settings.IsRuleAssetFolderValid
                    ? AtlasInspectorUiUtility.ErrorColor
                    : AtlasInspectorUiUtility.NeutralColor);
            AtlasInspectorUiUtility.DrawStatusRow(
                "Output Atlas Folder",
                !settings.IsOutputFolderValid
                    ? "INVALID"
                    : outputFolderExists
                        ? "FOUND"
                        : "MISSING",
                !settings.IsOutputFolderValid
                    ? AtlasInspectorUiUtility.ErrorColor
                    : outputFolderExists
                        ? AtlasInspectorUiUtility.SuccessColor
                        : AtlasInspectorUiUtility.ErrorColor);
            AtlasInspectorUiUtility.EndPanel();

            if (!string.IsNullOrWhiteSpace(lookupError))
            {
                EditorGUILayout.HelpBox(lookupError, MessageType.Error);
            }

            if (!settings.IsManifestPathValid)
            {
                EditorGUILayout.HelpBox(
                    "Manifest Path must be a file path under Assets.",
                    MessageType.Error);
            }

            if (!settings.IsRuleAssetFolderValid)
            {
                EditorGUILayout.HelpBox(
                    "Default Rule Folder must be a folder path under Assets.",
                    MessageType.Warning);
            }

            if (!settings.IsOutputFolderValid)
            {
                EditorGUILayout.HelpBox(
                    "Output Atlas Folder must be a folder path under Assets.",
                    MessageType.Error);
            }
            else if (!AssetDatabase.IsValidFolder(
                         settings.NormalizedOutputAtlasFolder))
            {
                EditorGUILayout.HelpBox(
                    "Output Atlas Folder is required. Select an existing folder or click "
                    + "Create Current Folder.",
                    MessageType.Error);
            }
        }

        private void DrawPipelineBehavior()
        {
            _showPipelineBehavior = AtlasInspectorUiUtility.DrawFoldoutHeader(
                "Pipeline Behavior",
                _showPipelineBehavior,
                AtlasInspectorUiUtility.ImportColor,
                "AUTOMATION",
                AtlasInspectorUiUtility.ImportColor);
            if (!_showPipelineBehavior)
            {
                return;
            }

            AtlasInspectorUiUtility.BeginPanel();
            EditorGUILayout.PropertyField(
                _autoImport,
                AtlasPipelineUi.AutoImport);
            EditorGUILayout.PropertyField(
                _autoGenerateAtlases,
                AtlasPipelineUi.AutoGenerateAtlases);
            AtlasInspectorUiUtility.EndPanel();
        }

        private void DrawProjectPaths()
        {
            _showProjectPaths = AtlasInspectorUiUtility.DrawFoldoutHeader(
                "Project Paths",
                _showProjectPaths,
                AtlasInspectorUiUtility.AtlasColor,
                "PATHS",
                AtlasInspectorUiUtility.AtlasColor);
            if (!_showProjectPaths)
            {
                return;
            }

            AtlasInspectorUiUtility.BeginPanel();
            AtlasInspectorUiUtility.DrawReadOnlyValue(
                "Settings Asset",
                AssetDatabase.GetAssetPath(target));
            AtlasInspectorUiUtility.DrawProjectFilePathField(
                _manifestPath,
                _manifestGuid,
                AtlasPipelineUi.ManifestPath,
                AtlasPipelineSettings.DefaultManifestPath,
                "txt",
                path => ApplyProjectPath(
                    _manifestPath,
                    _manifestGuid,
                    path));
            AtlasInspectorUiUtility.DrawProjectFolderPathField(
                _ruleAssetFolder,
                _ruleAssetFolderGuid,
                AtlasPipelineUi.RuleAssetFolder,
                AtlasPipelineSettings.DefaultRuleAssetFolder,
                path => ApplyProjectPath(
                    _ruleAssetFolder,
                    _ruleAssetFolderGuid,
                    path));
            AtlasInspectorUiUtility.DrawProjectFolderPathField(
                _outputAtlasFolder,
                _outputAtlasFolderGuid,
                AtlasPipelineUi.OutputAtlasFolder,
                "Assets/Atlas",
                path => ApplyProjectPath(
                    _outputAtlasFolder,
                    _outputAtlasFolderGuid,
                    path));
            EditorGUILayout.HelpBox(
                "Paths are selected inside Assets and stored with a GUID plus a relative path. "
                + "Rule assets may live anywhere under Assets; Default Rule Folder is used only "
                + "for new rules and inline-rule migration. Output Atlas Folder is created during "
                + "generation when missing. Configuration and manifest assets are editor-only; "
                + "the recommended root is "
                + AtlasPipelineSettings.DefaultConfigurationFolder + ".",
                MessageType.None);
            AtlasInspectorUiUtility.EndPanel();
        }

        private void DrawNaming()
        {
            _showNaming = AtlasInspectorUiUtility.DrawFoldoutHeader(
                "Naming And Keys",
                _showNaming,
                AtlasInspectorUiUtility.WarningColor,
                "NAMING",
                AtlasInspectorUiUtility.WarningColor);
            if (!_showNaming)
            {
                return;
            }

            AtlasInspectorUiUtility.BeginPanel();
            EditorGUILayout.PropertyField(
                _asciiOnlyNames,
                AtlasPipelineUi.AsciiOnlyNames);
            EditorGUILayout.PropertyField(
                _atlasKeyCasing,
                AtlasPipelineUi.AtlasKeyCasing);
            EditorGUILayout.PropertyField(
                _collisionSafeAtlasKeys,
                AtlasPipelineUi.CollisionSafeKeys);
            EditorGUILayout.PropertyField(
                _autoPageOverflowingAtlases,
                AtlasPipelineUi.AutoPageOverflowing);
            AtlasInspectorUiUtility.EndPanel();
        }

        private void DrawPacking()
        {
            _showPacking = AtlasInspectorUiUtility.DrawFoldoutHeader(
                "Atlas Packing Defaults",
                _showPacking,
                AtlasInspectorUiUtility.AtlasColor,
                "PACKING",
                AtlasInspectorUiUtility.AtlasColor);
            if (!_showPacking)
            {
                return;
            }

            AtlasInspectorUiUtility.BeginPanel();
            EditorGUILayout.PropertyField(
                _atlasPadding,
                AtlasPipelineUi.Padding);
            EditorGUILayout.PropertyField(
                _enableRotation,
                AtlasPipelineUi.RotationDefault);
            EditorGUILayout.PropertyField(
                _enableTightPacking,
                AtlasPipelineUi.TightPacking);
            EditorGUILayout.PropertyField(
                _atlasReadable,
                AtlasPipelineUi.AtlasReadable);
            EditorGUILayout.PropertyField(
                _enableAlphaDilation,
                AtlasPipelineUi.AlphaDilationDefault);
            EditorGUILayout.PropertyField(
                _blockOffset,
                AtlasPipelineUi.BlockOffset);
            EditorGUILayout.PropertyField(
                _includeInBuild,
                AtlasPipelineUi.IncludeInBuildDefault);
            AtlasInspectorUiUtility.EndPanel();
        }

        private void DrawRules(int ruleCount, int inlineRuleCount)
        {
            _showRules = AtlasInspectorUiUtility.DrawFoldoutHeader(
                "Rule Assets",
                _showRules,
                AtlasInspectorUiUtility.SuccessColor,
                ruleCount + (ruleCount == 1 ? " RULE" : " RULES"),
                AtlasInspectorUiUtility.SuccessColor);
            if (!_showRules)
            {
                return;
            }

            AtlasInspectorUiUtility.BeginPanel();
            if (ruleCount == 0)
            {
                EditorGUILayout.HelpBox(
                    "No rule assets are assigned. Atlas generation and build validation "
                    + "require at least one rule.",
                    MessageType.Warning);
            }
            else if (inlineRuleCount > 0)
            {
                EditorGUILayout.HelpBox(
                    "This settings asset still uses inline import rules. The package keeps them "
                    + "active while rule-asset migration is incomplete.",
                    MessageType.Warning);
                EditorGUILayout.PropertyField(
                    _importRules,
                    AtlasPipelineUi.InlineRuleConfiguration,
                    true);
            }

            _ruleAssetsList?.DoLayoutList();
            if (GUILayout.Button("Open Rule Authoring"))
            {
                AtlasPipelineWindow.ShowWindow();
            }

            AtlasInspectorUiUtility.EndPanel();
        }

        private void DrawExclusions()
        {
            int count = _globalExcludedFolderPaths?.arraySize ?? 0;
            _showExclusions = AtlasInspectorUiUtility.DrawFoldoutHeader(
                "Global Exclusions",
                _showExclusions,
                AtlasInspectorUiUtility.WarningColor,
                count.ToString(),
                AtlasInspectorUiUtility.WarningColor);
            if (!_showExclusions)
            {
                return;
            }

            AtlasInspectorUiUtility.BeginPanel();
            _globalExcludedFolderPathsList?.DoLayoutList();
            EditorGUILayout.HelpBox(
                "Excluded folders receive no imports, sprite membership, or rename prompts. "
                + "The atlas output folder is always excluded.",
                MessageType.None);
            AtlasInspectorUiUtility.EndPanel();
        }

        private void BuildInlineLists()
        {
            _ruleAssetsList = CreateInlineList(
                _ruleAssets,
                "Rule");
            _globalExcludedFolderPathsList = CreateInlineList(
                _globalExcludedFolderPaths,
                "Folder");
        }

        private static ReorderableList CreateInlineList(
            SerializedProperty property,
            string elementLabel)
        {
            var list = new ReorderableList(
                property.serializedObject,
                property,
                true,
                false,
                true,
                true)
            {
                headerHeight = 0f,
                elementHeight = EditorGUIUtility.singleLineHeight + 4f
            };
            list.drawElementCallback = (rect, index, active, focused) =>
            {
                SerializedProperty element =
                    property.GetArrayElementAtIndex(index);
                EditorGUI.PropertyField(
                    new Rect(
                        rect.x,
                        rect.y + 2f,
                        rect.width,
                        EditorGUIUtility.singleLineHeight),
                    element,
                    new GUIContent(elementLabel + " " + (index + 1)),
                    false);
            };
            list.onAddCallback = listState =>
            {
                SerializedProperty array = listState.serializedProperty;
                int index = array.arraySize;
                array.InsertArrayElementAtIndex(index);
                SerializedProperty element =
                    array.GetArrayElementAtIndex(index);
                switch (element.propertyType)
                {
                    case SerializedPropertyType.ObjectReference:
                        element.objectReferenceValue = null;
                        break;
                    case SerializedPropertyType.String:
                        element.stringValue = string.Empty;
                        break;
                }
            };
            list.onRemoveCallback = listState =>
            {
                SerializedProperty array = listState.serializedProperty;
                if (listState.index < 0
                    || listState.index >= array.arraySize)
                {
                    return;
                }

                int sizeBefore = array.arraySize;
                array.DeleteArrayElementAtIndex(listState.index);
                if (array.arraySize == sizeBefore)
                {
                    array.DeleteArrayElementAtIndex(listState.index);
                }
            };
            return list;
        }

        private void DrawAdvanced()
        {
            _showAdvanced = AtlasInspectorUiUtility.DrawFoldoutHeader(
                "Advanced",
                _showAdvanced,
                AtlasInspectorUiUtility.NeutralColor,
                "SCHEMA " + _schemaVersion.intValue,
                AtlasInspectorUiUtility.NeutralColor);
            if (!_showAdvanced)
            {
                return;
            }

            AtlasInspectorUiUtility.BeginPanel();
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(
                    _schemaVersion,
                    AtlasPipelineUi.SchemaVersion);
            }

            if (_remainingProperties.Length > 0)
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField(
                    "Additional Serialized Fields",
                    EditorStyles.boldLabel);
                for (int index = 0;
                     index < _remainingProperties.Length;
                     index++)
                {
                    EditorGUILayout.PropertyField(
                        _remainingProperties[index],
                        true);
                }
            }

            AtlasInspectorUiUtility.EndPanel();
        }

        private SerializedProperty Require(string propertyPath)
        {
            return serializedObject.FindProperty(propertyPath)
                ?? throw new InvalidOperationException(
                    $"Serialized property '{propertyPath}' was not found.");
        }

        private SerializedProperty[] CollectRemainingProperties()
        {
            var drawn = new HashSet<string>(StringComparer.Ordinal)
            {
                "m_Script",
                "importRules",
                "schemaVersion",
                "autoImport",
                "autoGenerateAtlases",
                "manifestPath",
                "manifestGuid",
                "ruleAssetFolder",
                "ruleAssetFolderGuid",
                "outputAtlasFolder",
                "outputAtlasFolderGuid",
                "atlasPadding",
                "enableRotation",
                "enableTightPacking",
                "atlasReadable",
                "enableAlphaDilation",
                "blockOffset",
                "includeInBuild",
                "asciiOnlyNames",
                "atlasKeyCasing",
                "collisionSafeAtlasKeys",
                "autoPageOverflowingAtlases",
                "globalExcludedFolderPaths",
                "ruleAssets"
            };

            var remaining = new List<SerializedProperty>();
            SerializedProperty property = serializedObject.GetIterator();
            bool enterChildren = true;
            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (!drawn.Contains(property.name))
                {
                    remaining.Add(property.Copy());
                }
            }

            return remaining.Count == 0
                ? Array.Empty<SerializedProperty>()
                : remaining.ToArray();
        }

        private void SchedulePipelineRefresh()
        {
            if (_pipelineRefreshScheduled)
            {
                return;
            }

            _pipelineRefreshScheduled = true;
            EditorApplication.delayCall += () =>
            {
                _pipelineRefreshScheduled = false;
                if (target != null)
                {
                    AtlasPipeline.HandleSettingsChanged();
                }
            };
        }

        private void ApplyProjectPath(
            SerializedProperty pathProperty,
            SerializedProperty guidProperty,
            string path)
        {
            if (target == null
                || !AtlasInspectorUiUtility.SetProjectPath(
                    pathProperty,
                    guidProperty,
                    path))
            {
                return;
            }

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
            ScheduleSave();
            SchedulePipelineRefresh();
            Repaint();
        }

        private void ScheduleSave()
        {
            if (_saveScheduled)
            {
                return;
            }

            _saveScheduled = true;
            EditorApplication.delayCall += () =>
            {
                _saveScheduled = false;
                SaveSettings();
            };
        }

        private void SaveSettings()
        {
            if (target == null)
            {
                return;
            }

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssets();
        }

        private static bool FileExists(string projectRelativePath)
        {
            if (string.IsNullOrWhiteSpace(projectRelativePath)
                || !projectRelativePath.StartsWith(
                    "Assets/",
                    StringComparison.Ordinal))
            {
                return false;
            }

            string projectRoot =
                Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string absolutePath = Path.GetFullPath(Path.Combine(
                projectRoot,
                projectRelativePath.Replace('/', Path.DirectorySeparatorChar)));
            return File.Exists(absolutePath);
        }
    }
}
