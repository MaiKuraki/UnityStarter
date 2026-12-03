using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Collects and renders serialized fields that are not owned by the common,
    /// explicitly authored Inspector layout. NextVisible preserves Unity's serialized
    /// order and includes inherited base-class and subclass [SerializeField] members.
    /// </summary>
    internal static class BuildInspectorSerializedFields
    {
        internal static IReadOnlyList<SerializedProperty> Collect(
            SerializedObject serializedObject,
            params string[] explicitlyDrawnPropertyNames)
        {
            if (serializedObject == null)
            {
                throw new ArgumentNullException(nameof(serializedObject));
            }

            var excluded = new HashSet<string>(
                explicitlyDrawnPropertyNames ?? Array.Empty<string>(),
                StringComparer.Ordinal)
            {
                "m_Script"
            };
            var properties = new List<SerializedProperty>();
            SerializedProperty property = serializedObject.GetIterator();
            bool enterChildren = true;
            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (!excluded.Contains(property.name))
                {
                    properties.Add(property.Copy());
                }
            }

            return properties.AsReadOnly();
        }

        internal static bool DrawSection(
            SerializedObject serializedObject,
            bool expanded,
            Color accentColor,
            string title,
            string tooltip,
            params string[] explicitlyDrawnPropertyNames)
        {
            IReadOnlyList<SerializedProperty> properties = Collect(
                serializedObject,
                explicitlyDrawnPropertyNames);
            if (properties.Count == 0)
            {
                return expanded;
            }

            expanded = BuildInspectorUi.DrawFoldoutHeader(
                title,
                expanded,
                accentColor,
                new BuildInspectorStatus(
                    BuildInspectorTone.Info,
                    $"{properties.Count} FIELD{(properties.Count == 1 ? string.Empty : "S")}"),
                tooltip);
            if (!expanded)
            {
                return false;
            }

            BuildInspectorUi.BeginPanel();
            BuildInspectorUi.DrawMutedText(
                "Fields are discovered from the current serialized type, including inherited base-class "
                + "and subclass [SerializeField] members. Explicitly designed fields are not repeated.");
            for (int index = 0; index < properties.Count; index++)
            {
                SerializedProperty property = properties[index];
                BuildInspectorUi.DrawResponsivePropertyField(
                    property,
                    new GUIContent(property.displayName, property.tooltip));
            }

            BuildInspectorUi.EndPanel();
            return true;
        }
    }
}
