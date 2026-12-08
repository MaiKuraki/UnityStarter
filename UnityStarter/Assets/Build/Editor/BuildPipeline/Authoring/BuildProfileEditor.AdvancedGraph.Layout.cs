using System;
using System.Collections.Generic;
using System.IO;
using Build.Data;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    public sealed partial class BuildProfileEditor
    {
        private static readonly GUIContent IncludeInvocationContent =
            new GUIContent(
                string.Empty,
                "Include this invocation in the saved recipe.");
        private static readonly GUIContent IncrementalityContent =
            new GUIContent(
                "Incrementality",
                "Execution policy for this invocation only. This is not a release compatibility contract.");
        private static readonly GUIContent InvocationIdContent =
            new GUIContent(
                "Invocation ID",
                "Stable identity used by dependencies, focused builds, CI overrides, logs, and manifests. Renaming updates dependency references atomically.");
        private static readonly GUIContent StepTypeContent =
            new GUIContent(
                "Step Type",
                "Registered implementation executed by this invocation.");
        private static readonly GUIContent DisabledConfigurationContent =
            new GUIContent(
                "Config (Not Used)",
                "This build step does not accept a configuration asset.");
        private const string ExpandStepHint =
            "Expand to edit routing identity, implementation type, configuration, policy, and dependency edges.";

        private void CreateStepList()
        {
            stepList = new ReorderableList(
                serializedObject,
                recipeInvocations,
                draggable: false,
                displayHeader: true,
                displayAddButton: true,
                displayRemoveButton: true)
            {
                drawHeaderCallback = rect => EditorGUI.LabelField(
                    rect,
                    "Build Steps"),
                drawElementCallback = DrawStepElement,
                elementHeightCallback = GetStepElementHeight,
                onAddDropdownCallback = ShowAddStepMenu,
                onRemoveCallback = RemoveStep
            };
        }

        private float GetStepElementHeight(int index)
        {
            if (index < 0 || index >= recipeInvocations.arraySize)
            {
                return EditorGUIUtility.singleLineHeight + 6f;
            }

            SerializedProperty element = recipeInvocations.GetArrayElementAtIndex(index);
            SerializedProperty dependencies = element.FindPropertyRelative("dependencies");
            int dependencyCount = dependencies?.arraySize ?? 0;
            int lineCount = element.isExpanded ? 6 + dependencyCount : 1;
            return EditorGUIUtility.singleLineHeight * lineCount + 14f;
        }

        private void DrawStepElement(Rect rect, int index, bool isActive, bool isFocused)
        {
            SerializedProperty element = recipeInvocations.GetArrayElementAtIndex(index);
            SerializedProperty enabled = element.FindPropertyRelative("enabled");
            SerializedProperty invocationId = element.FindPropertyRelative("invocationId");
            SerializedProperty stepTypeId = element.FindPropertyRelative("stepTypeId");
            SerializedProperty configuration = element.FindPropertyRelative("configuration");
            SerializedProperty incrementality = element.FindPropertyRelative("incrementality");
            SerializedProperty dependencies = element.FindPropertyRelative("dependencies");
            string currentTypeId = stepTypeId.stringValue?.Trim() ?? string.Empty;

            int selectedIndex = -1;
            for (int descriptorIndex = 0; descriptorIndex < stepDescriptors.Count; descriptorIndex++)
            {
                BuildStepDescriptor candidate = stepDescriptors[descriptorIndex];
                if (string.Equals(currentTypeId, candidate.StepTypeId, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIndex = descriptorIndex;
                }
            }

            GUIContent[] choices = stepChoiceLabels;
            string[] ids = stepChoiceIds;
            BuildStepDescriptor descriptor = FindStepDescriptor(currentTypeId);
            BuildIncrementality incrementalityValue =
                (BuildIncrementality)incrementality.enumValueIndex;
            ulong configurationObjectId =
                UnityObjectId.Of(configuration.objectReferenceValue);
            BuildStepRowPresentation presentation =
                GetStepRowPresentation(
                    index,
                    currentTypeId,
                    invocationId.stringValue,
                    incrementalityValue,
                    dependencies.arraySize,
                    configurationObjectId,
                    descriptor,
                    selectedIndex,
                    enabled.boolValue);
            choices = presentation.PopupChoices;
            ids = presentation.PopupIds;
            selectedIndex = presentation.SelectedStepIndex;

            float lineHeight = EditorGUIUtility.singleLineHeight;
            float y = rect.y + 2f;
            enabled.boolValue = EditorGUI.Toggle(
                new Rect(rect.x, y, 20f, lineHeight),
                IncludeInvocationContent,
                enabled.boolValue);
            Rect foldoutRect = new Rect(
                rect.x + 22f,
                y,
                Mathf.Max(1f, rect.width - 22f),
                lineHeight);
            element.isExpanded = BuildInspectorUi.DrawInlineFoldout(
                foldoutRect,
                element.isExpanded,
                presentation.GetFoldoutContent(
                    element.isExpanded,
                    foldoutRect.width),
                presentation.Status);

            if (!element.isExpanded)
            {
                return;
            }

            y += lineHeight + 2f;
            const float expandedContentIndent = 24f;
            const float controlGap = 4f;
            float expandedContentWidth = Mathf.Max(1f, rect.width - expandedContentIndent);
            bool hasConfigurationType =
                presentation.ConfigurationType != null;
            bool hasConfiguration =
                presentation.ConfigurationHasValue;
            bool showConfigurationAction =
                hasConfigurationType && !hasConfiguration;
            float accessoryWidth = showConfigurationAction
                ? Mathf.Clamp(
                    expandedContentWidth * 0.22f,
                    66f,
                    96f)
                : 0f;
            float configurationWidth = Mathf.Max(
                1f,
                expandedContentWidth
                - (showConfigurationAction
                    ? accessoryWidth + controlGap
                    : 0f));
            Rect configurationRect = new Rect(
                rect.x + expandedContentIndent,
                y,
                configurationWidth,
                lineHeight);
            Rect createRect = new Rect(
                configurationRect.xMax + controlGap,
                configurationRect.y,
                accessoryWidth,
                configurationRect.height);
            float previousLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Mathf.Min(
                previousLabelWidth,
                Mathf.Max(54f, configurationRect.width * 0.36f));
            try
            {
                if (hasConfigurationType)
                {
                    configuration.objectReferenceValue = EditorGUI.ObjectField(
                        configurationRect,
                        presentation.ConfigurationLabel,
                        configuration.objectReferenceValue,
                        presentation.ConfigurationType,
                        allowSceneObjects: false);
                    if (showConfigurationAction
                        && GUI.Button(
                            createRect,
                            presentation.ConfigurationActionContent))
                    {
                        ShowCreateStepConfigurationMenu(createRect, index, descriptor);
                    }
                }
                else
                {
                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUI.ObjectField(
                            configurationRect,
                            DisabledConfigurationContent,
                            configuration.objectReferenceValue,
                            typeof(ScriptableObject),
                            allowSceneObjects: false);
                    }
                }
            }
            finally
            {
                EditorGUIUtility.labelWidth = previousLabelWidth;
            }

            y += lineHeight + 2f;
            Rect policyRect = new Rect(
                rect.x + 24f,
                y,
                rect.width - 24f,
                lineHeight);
            EditorGUI.PropertyField(
                policyRect,
                incrementality,
                IncrementalityContent);

            y += lineHeight + 2f;
            Rect invocationRect = new Rect(
                rect.x + 24f,
                y,
                rect.width - 24f,
                lineHeight);
            string editedInvocationId = EditorGUI.TextField(
                invocationRect,
                InvocationIdContent,
                invocationId.stringValue);
            if (!string.Equals(
                    editedInvocationId,
                    invocationId.stringValue,
                    StringComparison.Ordinal))
            {
                TryRenameInvocation(index, invocationId, editedInvocationId);
            }

            y += lineHeight + 2f;
            Rect popupRect = new Rect(rect.x + 24f, y, rect.width - 24f, lineHeight);
            int newIndex = EditorGUI.Popup(
                popupRect,
                StepTypeContent,
                selectedIndex,
                choices);
            if (newIndex >= 0 && newIndex < ids.Length && newIndex != selectedIndex)
            {
                string selectedId = ids[newIndex];
                BuildStepDescriptor selectedDescriptor = FindStepDescriptor(selectedId);
                if (selectedDescriptor?.Multiplicity == BuildStepMultiplicity.Single
                    && IsStepTypeConfiguredAtAnotherIndex(selectedId, index))
                {
                    EditorUtility.DisplayDialog(
                        "Single-Invocation Step",
                        $"The build step type '{selectedId}' allows only one invocation per recipe.",
                        "OK");
                }
                else
                {
                    string previousTypeId = stepTypeId.stringValue?.Trim();
                    stepTypeId.stringValue = selectedId;
                    InvalidateRecipeGraphSnapshot();
                    if (string.IsNullOrWhiteSpace(invocationId.stringValue)
                        || string.Equals(
                            invocationId.stringValue.Trim(),
                            previousTypeId,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        RenameInvocation(
                            index,
                            invocationId,
                            CreateUniqueInvocationId(selectedId, index));
                    }

                    if (configuration.objectReferenceValue != null
                        && (selectedDescriptor?.ConfigurationType == null
                            || !selectedDescriptor.ConfigurationType.IsInstanceOfType(
                                configuration.objectReferenceValue)))
                    {
                        configuration.objectReferenceValue = null;
                    }
                }
            }

            y += lineHeight + 2f;
            Rect dependencyHeaderRect = new Rect(
                rect.x + 24f,
                y,
                rect.width - 24f,
                lineHeight);
            EditorGUI.LabelField(
                dependencyHeaderRect,
                "Dependencies",
                EditorStyles.miniBoldLabel);
            Rect addDependencyRect = new Rect(
                dependencyHeaderRect.xMax - 22f,
                dependencyHeaderRect.y,
                22f,
                lineHeight);
            using (new EditorGUI.DisabledScope(!HasAvailableDependency(index)))
            {
                if (GUI.Button(addDependencyRect, "+", EditorStyles.miniButton))
                {
                    AddDependency(index, dependencies);
                }
            }

            for (int dependencyIndex = 0;
                 dependencyIndex < dependencies.arraySize;
                 dependencyIndex++)
            {
                y += lineHeight;
                DrawDependency(
                    new Rect(rect.x + 24f, y, rect.width - 24f, lineHeight),
                    index,
                    dependencies,
                    dependencyIndex);
            }
        }

        private BuildStepRowPresentation GetStepRowPresentation(
            int index,
            string stepTypeId,
            string invocationId,
            BuildIncrementality incrementality,
            int dependencyCount,
            ulong configurationObjectId,
            BuildStepDescriptor descriptor,
            int selectedStepIndex,
            bool enabled)
        {
            while (stepRowPresentations.Count <= index)
            {
                stepRowPresentations.Add(null);
            }

            BuildStepRowPresentation presentation =
                stepRowPresentations[index];
            if (presentation != null
                && presentation.Matches(
                    stepTypeId,
                    invocationId,
                    incrementality,
                    dependencyCount,
                    configurationObjectId,
                    descriptor,
                    selectedStepIndex,
                    enabled))
            {
                return presentation;
            }

            presentation = BuildStepRowPresentation.Create(
                stepTypeId,
                invocationId,
                incrementality,
                dependencyCount,
                configurationObjectId,
                descriptor,
                selectedStepIndex,
                enabled,
                stepChoiceLabels,
                stepChoiceIds);
            stepRowPresentations[index] = presentation;
            return presentation;
        }

        internal static string DescribeConfigurationState(
            BuildStepDescriptor descriptor,
            bool hasConfiguration)
        {
            if (descriptor?.ConfigurationType == null)
            {
                return "No config";
            }

            if (hasConfiguration)
            {
                return "Config assigned";
            }

            return descriptor.ConfigurationRequired
                ? "Config required"
                : "Optional config not set";
        }

        private sealed class BuildStepRowPresentation
        {
            private BuildStepRowPresentation(
                string stepTypeId,
                string invocationId,
                BuildIncrementality incrementality,
                int dependencyCount,
                ulong configurationObjectId,
                BuildStepDescriptor descriptor,
                int selectedStepIndex,
                bool enabled,
                GUIContent collapsedNarrowContent,
                GUIContent collapsedWideContent,
                GUIContent expandedContent,
                GUIContent configurationLabel,
                GUIContent configurationActionContent,
                GUIContent[] popupChoices,
                string[] popupIds,
                BuildInspectorStatus status)
            {
                StepTypeId = stepTypeId;
                InvocationId = invocationId;
                Incrementality = incrementality;
                DependencyCount = dependencyCount;
                ConfigurationObjectId = configurationObjectId;
                Descriptor = descriptor;
                SelectedStepIndex = selectedStepIndex;
                Enabled = enabled;
                CollapsedNarrowContent = collapsedNarrowContent;
                CollapsedWideContent = collapsedWideContent;
                ExpandedContent = expandedContent;
                ConfigurationLabel = configurationLabel;
                ConfigurationActionContent = configurationActionContent;
                PopupChoices = popupChoices;
                PopupIds = popupIds;
                Status = status;
            }

            public string StepTypeId { get; }
            public string InvocationId { get; }
            public BuildIncrementality Incrementality { get; }
            public int DependencyCount { get; }
            public ulong ConfigurationObjectId { get; }
            public BuildStepDescriptor Descriptor { get; }
            public int SelectedStepIndex { get; }
            public bool Enabled { get; }
            public GUIContent CollapsedNarrowContent { get; }
            public GUIContent CollapsedWideContent { get; }
            public GUIContent ExpandedContent { get; }
            public GUIContent ConfigurationLabel { get; }
            public GUIContent ConfigurationActionContent { get; }
            public GUIContent[] PopupChoices { get; }
            public string[] PopupIds { get; }
            public BuildInspectorStatus Status { get; }
            public Type ConfigurationType => Descriptor?.ConfigurationType;
            public bool ConfigurationHasValue =>
                ConfigurationObjectId != UnityObjectId.None;

            public bool Matches(
                string stepTypeId,
                string invocationId,
                BuildIncrementality incrementality,
                int dependencyCount,
                ulong configurationObjectId,
                BuildStepDescriptor descriptor,
                int selectedStepIndex,
                bool enabled)
            {
                return string.Equals(
                        StepTypeId,
                        stepTypeId,
                        StringComparison.Ordinal)
                    && string.Equals(
                        InvocationId,
                        invocationId,
                        StringComparison.Ordinal)
                    && Incrementality == incrementality
                    && DependencyCount == dependencyCount
                    && ConfigurationObjectId == configurationObjectId
                    && ReferenceEquals(Descriptor, descriptor)
                    && SelectedStepIndex == selectedStepIndex
                    && Enabled == enabled;
            }

            public GUIContent GetFoldoutContent(
                bool expanded,
                float width)
            {
                if (expanded)
                {
                    return ExpandedContent;
                }

                return width < 500f
                    ? CollapsedNarrowContent
                    : CollapsedWideContent;
            }

            public static BuildStepRowPresentation Create(
                string stepTypeId,
                string invocationId,
                BuildIncrementality incrementality,
                int dependencyCount,
                ulong configurationObjectId,
                BuildStepDescriptor descriptor,
                int selectedStepIndex,
                bool enabled,
                GUIContent[] basePopupChoices,
                string[] basePopupIds)
            {
                GUIContent[] popupChoices = basePopupChoices;
                string[] popupIds = basePopupIds;
                if (selectedStepIndex < 0)
                {
                    popupChoices =
                        new GUIContent[basePopupChoices.Length + 1];
                    popupIds = new string[basePopupIds.Length + 1];
                    Array.Copy(
                        basePopupChoices,
                        popupChoices,
                        basePopupChoices.Length);
                    Array.Copy(
                        basePopupIds,
                        popupIds,
                        basePopupIds.Length);
                    popupChoices[popupChoices.Length - 1] =
                        new GUIContent(
                            $"Missing Step Type [{stepTypeId}]");
                    popupIds[popupIds.Length - 1] = stepTypeId;
                    selectedStepIndex = popupIds.Length - 1;
                }

                string displayName = descriptor == null
                    ? $"Missing Step [{stepTypeId}]"
                    : descriptor.DisplayName;
                string identitySummary =
                    $"{displayName}  [{invocationId}]";
                string configState = DescribeConfigurationState(
                    descriptor,
                    configurationObjectId != UnityObjectId.None);

                string detailedSummary =
                    $"{identitySummary}  ·  {incrementality}  ·  "
                    + $"{dependencyCount} dep"
                    + (dependencyCount == 1 ? string.Empty : "s")
                    + "  ·  " + configState;
                string tooltip = detailedSummary + "\n" + ExpandStepHint;
                var collapsedNarrowContent =
                    new GUIContent(displayName, tooltip);
                var collapsedWideContent =
                    new GUIContent(detailedSummary, tooltip);
                var expandedContent =
                    new GUIContent(identitySummary, tooltip);

                GUIContent configurationLabel =
                    DisabledConfigurationContent;
                GUIContent configurationActionContent = null;
                if (descriptor?.ConfigurationType != null)
                {
                    BuildConfigurationAuthoringAttribute contract =
                        BuildConfigurationAuthoringIndex.GetContract(
                            descriptor.ConfigurationType);
                    string purpose = string.IsNullOrWhiteSpace(contract?.Purpose)
                        ? descriptor.ConfigurationType.Name
                        : contract.Purpose;
                    configurationLabel = new GUIContent(
                        descriptor.ConfigurationRequired
                            ? "Config"
                            : "Config (Optional)",
                        (descriptor.ConfigurationRequired
                            ? "Required. "
                            : "Optional. Leave empty when this step does not need optional configuration. ")
                        + purpose);
                    if (configurationObjectId == UnityObjectId.None)
                    {
                        configurationActionContent = new GUIContent(
                            descriptor.ConfigurationRequired
                                ? "Create"
                                : "Add Optional",
                            descriptor.ConfigurationRequired
                                ? "Create a required configuration asset."
                                : "Add an optional configuration asset only when this step needs it.");
                    }
                }

                bool missingConfiguration =
                    descriptor?.ConfigurationRequired == true
                    && configurationObjectId == UnityObjectId.None;
                BuildInspectorStatus status = descriptor == null
                    ? new BuildInspectorStatus(
                        BuildInspectorTone.Error,
                        "MISSING")
                    : missingConfiguration
                        ? new BuildInspectorStatus(
                            BuildInspectorTone.Warning,
                            "CONFIG")
                        : enabled
                            ? new BuildInspectorStatus(
                                BuildInspectorTone.Ready,
                                "INCLUDED")
                            : new BuildInspectorStatus(
                                BuildInspectorTone.Disabled,
                                "RETAINED");

                return new BuildStepRowPresentation(
                    stepTypeId,
                    invocationId,
                    incrementality,
                    dependencyCount,
                    configurationObjectId,
                    descriptor,
                    selectedStepIndex,
                    enabled,
                    collapsedNarrowContent,
                    collapsedWideContent,
                    expandedContent,
                    configurationLabel,
                    configurationActionContent,
                    popupChoices,
                    popupIds,
                    status);
            }
        }

        private void ShowAddStepMenu(Rect buttonRect, ReorderableList list)
        {
            var menu = new GenericMenu();
            int availableCount = 0;
            foreach (BuildStepDescriptor descriptor in stepDescriptors)
            {
                GUIContent label = new GUIContent($"{descriptor.Category}/{descriptor.DisplayName}");
                if (descriptor.Multiplicity == BuildStepMultiplicity.Single
                    && IsStepTypeConfiguredAtAnotherIndex(descriptor.StepTypeId, -1))
                {
                    menu.AddDisabledItem(label, on: true);
                    continue;
                }

                string id = descriptor.StepTypeId;
                menu.AddItem(label, on: false, () => AddStep(id));
                availableCount++;
            }

            if (availableCount == 0)
            {
                menu.AddDisabledItem(new GUIContent("All registered steps are already configured"));
            }

            menu.DropDown(buttonRect);
        }

        private void AddStep(string id)
        {
            serializedObject.Update();
            int index = recipeInvocations.arraySize;
            recipeInvocations.InsertArrayElementAtIndex(index);
            SerializedProperty entry = recipeInvocations.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("enabled").boolValue = true;
            entry.FindPropertyRelative("invocationId").stringValue =
                CreateUniqueInvocationId(id, index);
            entry.FindPropertyRelative("stepTypeId").stringValue = id;
            entry.FindPropertyRelative("configuration").objectReferenceValue = null;
            entry.FindPropertyRelative("incrementality").enumValueIndex =
                (int)BuildIncrementality.Clean;
            entry.FindPropertyRelative("dependencies").ClearArray();
            serializedObject.ApplyModifiedProperties();
            InvalidateRecipeGraphSnapshot();
        }

        private void RemoveStep(ReorderableList list)
        {
            int index = list.index;
            if (index < 0 || index >= recipeInvocations.arraySize)
            {
                return;
            }

            string invocationId = recipeInvocations.GetArrayElementAtIndex(index)
                .FindPropertyRelative("invocationId")
                .stringValue?.Trim() ?? string.Empty;
            int referenceCount = CountDependencyReferences(invocationId, index);
            if (referenceCount > 0
                && !EditorUtility.DisplayDialog(
                    "Remove Build Invocation",
                    $"Invocation '{invocationId}' is referenced by {referenceCount} dependency edge(s). " +
                    "Removing it will also remove those edges.",
                    "Remove Invocation and Dependencies",
                    "Cancel"))
            {
                return;
            }

            RemoveDependencyReferences(invocationId, index);
            ReorderableList.defaultBehaviours.DoRemoveButton(list);
            InvalidateRecipeGraphSnapshot();
        }

    }
}
