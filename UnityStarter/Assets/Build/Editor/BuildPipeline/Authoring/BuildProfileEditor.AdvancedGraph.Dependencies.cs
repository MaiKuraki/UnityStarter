using System;
using System.Collections.Generic;
using Build.Data;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    public sealed partial class BuildProfileEditor
    {
        private readonly List<string> dependencyPopupIdBuffer =
            new List<string>();

        private bool HasAvailableDependency(int ownerIndex)
        {
            return FindAvailableDependencyId(ownerIndex) != null;
        }

        private void AddDependency(
            int ownerIndex,
            SerializedProperty dependencies)
        {
            string targetId = FindAvailableDependencyId(ownerIndex);
            if (targetId == null)
            {
                return;
            }

            int index = dependencies.arraySize;
            dependencies.InsertArrayElementAtIndex(index);
            SerializedProperty dependency = dependencies.GetArrayElementAtIndex(index);
            dependency.FindPropertyRelative("invocationId").stringValue = targetId;
            dependency.FindPropertyRelative("mode").enumValueIndex =
                (int)BuildDependencyMode.Required;
            InvalidateRecipeGraphSnapshot();
        }

        private string FindAvailableDependencyId(int ownerIndex)
        {
            return GetRecipeGraphSnapshot().FindFirstAvailableDependencyId(ownerIndex);
        }

        private void DrawDependency(
            Rect rect,
            int ownerIndex,
            SerializedProperty dependencies,
            int dependencyIndex)
        {
            SerializedProperty dependency =
                dependencies.GetArrayElementAtIndex(dependencyIndex);
            SerializedProperty targetId = dependency.FindPropertyRelative("invocationId");
            SerializedProperty mode = dependency.FindPropertyRelative("mode");

            float modeWidth = Math.Min(110f, rect.width * 0.32f);
            Rect modeRect = new Rect(rect.x, rect.y, modeWidth, rect.height);
            Rect removeRect = new Rect(rect.xMax - 22f, rect.y, 22f, rect.height);
            Rect targetRect = new Rect(
                modeRect.xMax + 4f,
                rect.y,
                rect.width - modeWidth - removeRect.width - 8f,
                rect.height);
            EditorGUI.PropertyField(modeRect, mode, GUIContent.none);

            string current = targetId.stringValue?.Trim() ?? string.Empty;
            BuildDependencyPopupPresentation presentation =
                GetDependencyPopupPresentation(
                    ownerIndex,
                    dependencyIndex,
                    current);
            int next = EditorGUI.Popup(
                targetRect,
                presentation.SelectedIndex,
                presentation.Ids);
            if (next >= 0
                && next < presentation.Ids.Length
                && next != presentation.SelectedIndex
                && !presentation.Ids[next].StartsWith(
                    "<",
                    StringComparison.Ordinal))
            {
                targetId.stringValue = presentation.Ids[next];
                InvalidateRecipeGraphSnapshot();
            }

            if (GUI.Button(removeRect, "-", EditorStyles.miniButton))
            {
                dependencies.DeleteArrayElementAtIndex(dependencyIndex);
                InvalidateRecipeGraphSnapshot();
            }
        }

        private BuildDependencyPopupPresentation
            GetDependencyPopupPresentation(
                int ownerIndex,
                int dependencyIndex,
                string currentInvocationId)
        {
            long key =
                ((long)ownerIndex << 32)
                | (uint)dependencyIndex;
            if (dependencyPopupPresentations.TryGetValue(
                    key,
                    out BuildDependencyPopupPresentation presentation)
                && string.Equals(
                    presentation.CurrentInvocationId,
                    currentInvocationId,
                    StringComparison.Ordinal))
            {
                return presentation;
            }

            IReadOnlyList<string> available =
                GetRecipeGraphSnapshot().GetAvailableDependencyIds(
                    ownerIndex,
                    currentInvocationId);
            dependencyPopupIdBuffer.Clear();
            for (int index = 0; index < available.Count; index++)
            {
                dependencyPopupIdBuffer.Add(available[index]);
            }

            int selected = -1;
            for (int index = 0;
                 index < dependencyPopupIdBuffer.Count;
                 index++)
            {
                if (string.Equals(
                        dependencyPopupIdBuffer[index],
                        currentInvocationId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    selected = index;
                    break;
                }
            }

            if (selected < 0)
            {
                dependencyPopupIdBuffer.Add(
                    string.IsNullOrWhiteSpace(currentInvocationId)
                        ? "<Select invocation>"
                        : "<Missing: " + currentInvocationId + ">");
                selected = dependencyPopupIdBuffer.Count - 1;
            }

            presentation = new BuildDependencyPopupPresentation(
                currentInvocationId,
                dependencyPopupIdBuffer.ToArray(),
                selected);
            dependencyPopupPresentations[key] = presentation;
            return presentation;
        }

        private sealed class BuildDependencyPopupPresentation
        {
            public BuildDependencyPopupPresentation(
                string currentInvocationId,
                string[] ids,
                int selectedIndex)
            {
                CurrentInvocationId = currentInvocationId;
                Ids = ids;
                SelectedIndex = selectedIndex;
            }

            public string CurrentInvocationId { get; }
            public string[] Ids { get; }
            public int SelectedIndex { get; }
        }

        private bool WouldCreateDependencyCycle(int ownerIndex, string candidateId)
        {
            return GetRecipeGraphSnapshot().WouldCreateDependencyCycle(
                ownerIndex,
                candidateId);
        }

    }
}
