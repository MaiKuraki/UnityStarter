using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [CustomEditor(typeof(PlayerBuildExtensionSelection))]
    public sealed class PlayerBuildExtensionSelectionEditor : UnityEditor.Editor
    {
        private SerializedProperty extensions;
        private ReorderableList extensionList;
        private IReadOnlyList<PlayerBuildExtensionDescriptor> descriptors =
            Array.Empty<PlayerBuildExtensionDescriptor>();
        private string catalogError;
        private bool showExtensions = true;
        private bool showProviderCatalog;
        private bool showValidation = true;
        private readonly BuildConfigurationInspectorState wiring =
            new BuildConfigurationInspectorState();

        private void OnEnable()
        {
            wiring.Bind((ScriptableObject)target);
            extensions = serializedObject.FindProperty("extensions");
            extensionList = new ReorderableList(
                serializedObject,
                extensions,
                draggable: true,
                displayHeader: false,
                displayAddButton: true,
                displayRemoveButton: true)
            {
                drawElementCallback = DrawExtensionElement,
                elementHeight = EditorGUIUtility.singleLineHeight + 4f,
                onAddDropdownCallback = ShowAddMenu
            };

            RefreshDescriptorCatalog();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ExtensionValidation validation = ValidateExtensions();
            BuildInspectorStatus status = validation.Errors.Count > 0
                ? new BuildInspectorStatus(
                    BuildInspectorTone.Error,
                    "BLOCKED")
                : new BuildInspectorStatus(
                    BuildInspectorTone.Ready,
                    extensions.arraySize == 0
                        ? "STANDARD PLAYER"
                        : $"{extensions.arraySize} EXTENSION{(extensions.arraySize == 1 ? string.Empty : "S")}");

            BuildInspectorUi.DrawInspectorTitle(
                "Player Build Extensions",
                GetSubtitle(),
                BuildInspectorUi.PlayerColor,
                status);
            wiring.Draw();

            DrawExtensionsSection();
            DrawProviderCatalog();

            serializedObject.ApplyModifiedProperties();
            DrawValidationSection(validation);
        }

        private string GetSubtitle()
        {
            if (extensions.arraySize == 0)
            {
                return "No extensions selected • standard Player build";
            }

            return $"{extensions.arraySize} ordered extension{(extensions.arraySize == 1 ? string.Empty : "s")}"
                   + " • begin in list order • unwind in reverse";
        }

        private void DrawExtensionsSection()
        {
            showExtensions = BuildInspectorUi.DrawFoldoutHeader(
                "Ordered Extensions",
                showExtensions,
                BuildInspectorUi.PlayerColor,
                new BuildInspectorStatus(
                    extensions.arraySize == 0
                        ? BuildInspectorTone.Neutral
                        : BuildInspectorTone.Info,
                    extensions.arraySize == 0
                        ? "NONE"
                        : $"{extensions.arraySize} SELECTED"),
                "Player build extensions begin in this order and are disposed in reverse order after BuildPlayer.");
            if (!showExtensions)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawMutedText(
                "Selection order controls setup order only. Teardown always runs in reverse order, "
                + "and vendor-specific parameters remain in vendor settings.");
            if (extensions.arraySize == 0)
            {
                BuildInspectorUi.DrawMutedText(
                    "No extensions are selected. This is a valid standard Player build.");
            }

            extensionList.DoLayoutList();
            BuildInspectorUi.EndPanel();
        }

        private void DrawProviderCatalog()
        {
            int availableCount = 0;
            for (int index = 0; index < descriptors.Count; index++)
            {
                if (descriptors[index].IsAvailable)
                {
                    availableCount++;
                }
            }

            showProviderCatalog = BuildInspectorUi.DrawFoldoutHeader(
                "Provider Catalog",
                showProviderCatalog,
                BuildInspectorUi.AdvancedColor,
                new BuildInspectorStatus(
                    string.IsNullOrWhiteSpace(catalogError)
                        ? availableCount > 0
                            ? BuildInspectorTone.Ready
                            : BuildInspectorTone.Warning
                        : BuildInspectorTone.Error,
                    string.IsNullOrWhiteSpace(catalogError)
                        ? $"{availableCount}/{descriptors.Count} AVAILABLE"
                        : "CATALOG ERROR"),
                "Read-only projection of Player build extension providers registered in the Editor.");
            if (!showProviderCatalog)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            if (!string.IsNullOrWhiteSpace(catalogError))
            {
                BuildInspectorUi.DrawNotice(catalogError, BuildInspectorTone.Error);
            }
            else if (descriptors.Count == 0)
            {
                BuildInspectorUi.DrawMutedText(
                    "No Player build extension providers are registered in this project.");
            }
            else
            {
                for (int index = 0; index < descriptors.Count; index++)
                {
                    PlayerBuildExtensionDescriptor descriptor = descriptors[index];
                    BuildInspectorUi.DrawStatusRow(
                        descriptor.DisplayName,
                        descriptor.IsAvailable
                            ? descriptor.ProviderId
                            : $"{descriptor.ProviderId} • unavailable",
                        descriptor.IsAvailable
                            ? BuildInspectorTone.Ready
                            : BuildInspectorTone.Error);
                    if (!string.IsNullOrWhiteSpace(descriptor.Description))
                    {
                        BuildInspectorUi.DrawMutedText(descriptor.Description);
                    }
                }
            }

            BuildInspectorUi.EndPanel();
        }

        private void DrawValidationSection(ExtensionValidation validation)
        {
            int issueCount = validation.Errors.Count;
            showValidation = BuildInspectorUi.DrawFoldoutHeader(
                "Validation",
                showValidation,
                issueCount == 0
                    ? BuildInspectorUi.SafetyColor
                    : BuildInspectorUi.HotUpdateColor,
                new BuildInspectorStatus(
                    issueCount == 0
                        ? BuildInspectorTone.Ready
                        : BuildInspectorTone.Error,
                    issueCount == 0 ? "READY" : $"{issueCount} ISSUE{(issueCount == 1 ? string.Empty : "S")}"));
            if (!showValidation)
            {
                return;
            }

            BuildInspectorUi.BeginPanel();
            if (issueCount == 0)
            {
                BuildInspectorUi.DrawStatusRow(
                    "Extension selection",
                    extensions.arraySize == 0
                        ? "Unextended Player"
                        : "Ready for preflight",
                    BuildInspectorTone.Ready);
                BuildInspectorUi.DrawMutedText(
                    "Provider availability, duplicate IDs, marker types, and environment guards are validated again before BuildPlayer.");
            }
            else
            {
                for (int index = 0; index < validation.Errors.Count; index++)
                {
                    BuildInspectorUi.DrawNotice(
                        validation.Errors[index],
                        BuildInspectorTone.Error);
                }
            }

            BuildInspectorUi.EndPanel();
        }

        private void DrawExtensionElement(
            Rect rect,
            int index,
            bool isActive,
            bool isFocused)
        {
            SerializedProperty entry = extensions.GetArrayElementAtIndex(index);
            Rect fieldRect = new Rect(
                rect.x,
                rect.y + 2f,
                rect.width,
                EditorGUIUtility.singleLineHeight);
            entry.objectReferenceValue = EditorGUI.ObjectField(
                fieldRect,
                new GUIContent($"[{index}]"),
                entry.objectReferenceValue,
                typeof(PlayerBuildExtensionConfiguration),
                allowSceneObjects: false);
        }

        private void ShowAddMenu(Rect buttonRect, ReorderableList list)
        {
            var menu = new GenericMenu();
            bool hasAvailableProvider = false;
            for (int index = 0; index < descriptors.Count; index++)
            {
                PlayerBuildExtensionDescriptor descriptor = descriptors[index];
                if (!descriptor.IsAvailable)
                {
                    menu.AddDisabledItem(new GUIContent(
                        descriptor.DisplayName + " (Dependency Unavailable)"));
                    continue;
                }

                hasAvailableProvider = true;
                PlayerBuildExtensionDescriptor captured = descriptor;
                menu.AddItem(
                    new GUIContent(descriptor.DisplayName, descriptor.Description),
                    false,
                    () => CreateAndAssign(captured));
            }

            menu.AddSeparator(string.Empty);
            menu.AddItem(
                new GUIContent("Reference Existing Marker"),
                false,
                AddEmptySlot);
            if (!hasAvailableProvider && !string.IsNullOrWhiteSpace(catalogError))
            {
                menu.AddDisabledItem(new GUIContent("Provider Catalog Invalid"));
            }
            else if (!hasAvailableProvider && descriptors.Count == 0)
            {
                menu.AddDisabledItem(new GUIContent("No Providers Registered"));
            }

            menu.DropDown(buttonRect);
        }

        private void AddEmptySlot()
        {
            serializedObject.Update();
            int index = extensions.arraySize;
            extensions.InsertArrayElementAtIndex(index);
            extensions.GetArrayElementAtIndex(index).objectReferenceValue = null;
            serializedObject.ApplyModifiedProperties();
        }

        private void CreateAndAssign(PlayerBuildExtensionDescriptor descriptor)
        {
            string defaultName = BuildConfigurationAssetFactory.SuggestAssetName(
                descriptor.DisplayName + " Player Extension",
                descriptor.ConfigurationType.Name);
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Player Build Extension",
                defaultName,
                "asset",
                "Choose a version-controlled location for the Player build extension marker.");
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            bool created = BuildConfigurationAssetFactory.TryCreateAndAssign(
                descriptor.ConfigurationType,
                path,
                instance =>
                {
                    serializedObject.Update();
                    int index = extensions.arraySize;
                    extensions.InsertArrayElementAtIndex(index);
                    extensions.GetArrayElementAtIndex(index)
                        .objectReferenceValue = instance;
                    serializedObject.ApplyModifiedProperties();
                },
                out ScriptableObject asset,
                out string error);
            if (!created)
            {
                EditorUtility.DisplayDialog(
                    "Cannot Create Player Extension",
                    error,
                    "OK");
                return;
            }

            wiring.Refresh();
            EditorGUIUtility.PingObject(asset);
        }

        private ExtensionValidation ValidateExtensions()
        {
            var validation = new ExtensionValidation();
            if (!string.IsNullOrWhiteSpace(catalogError))
            {
                validation.Errors.Add(catalogError);
            }

            if (extensions.arraySize > PlayerBuildExtensionFingerprint.MaximumExtensionCount)
            {
                validation.Errors.Add(
                    $"The Player extension selection supports at most "
                    + $"{PlayerBuildExtensionFingerprint.MaximumExtensionCount} entries.");
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < extensions.arraySize; index++)
            {
                var configuration =
                    extensions.GetArrayElementAtIndex(index).objectReferenceValue
                    as PlayerBuildExtensionConfiguration;
                if (configuration == null)
                {
                    validation.Errors.Add($"Extension entry {index} is empty.");
                    continue;
                }

                string providerId;
                try
                {
                    providerId = configuration.ProviderId?.Trim();
                }
                catch (Exception exception)
                {
                    validation.Errors.Add(
                        $"Extension entry {index} failed to resolve its provider ID: "
                        + exception.Message);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(providerId))
                {
                    validation.Errors.Add(
                        $"Extension entry {index} returned an empty provider ID.");
                    continue;
                }

                if (!seen.Add(providerId))
                {
                    validation.Errors.Add(
                        $"Player extension provider '{providerId}' is configured more than once.");
                }

                PlayerBuildExtensionDescriptor descriptor = FindDescriptor(providerId);
                if (descriptor == null)
                {
                    validation.Errors.Add(
                        $"No authoring registration is available for Player extension provider '{providerId}'.");
                }
                else if (!descriptor.ConfigurationType.IsInstanceOfType(configuration))
                {
                    validation.Errors.Add(
                        $"Player extension provider '{providerId}' requires "
                        + $"'{descriptor.ConfigurationType.Name}', but entry {index} uses "
                        + $"'{configuration.GetType().Name}'.");
                }
                else if (!descriptor.IsAvailable)
                {
                    validation.Errors.Add(
                        $"Player extension '{descriptor.DisplayName}' is unavailable because "
                        + "its adapter or package dependency is missing.");
                }
            }

            return validation;
        }

        private void RefreshDescriptorCatalog()
        {
            try
            {
                descriptors = PlayerBuildExtensionRegistry.GetDescriptors();
                catalogError = null;
            }
            catch (Exception exception)
            {
                descriptors = Array.Empty<PlayerBuildExtensionDescriptor>();
                catalogError = exception.Message;
            }
        }

        private PlayerBuildExtensionDescriptor FindDescriptor(string providerId)
        {
            for (int index = 0; index < descriptors.Count; index++)
            {
                if (string.Equals(
                        descriptors[index].ProviderId,
                        providerId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return descriptors[index];
                }
            }

            return null;
        }

        private sealed class ExtensionValidation
        {
            internal List<string> Errors { get; } = new List<string>();
        }
    }
}
