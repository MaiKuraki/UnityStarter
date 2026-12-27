using System;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.UIFramework.Tests.Editor
{
    internal sealed class InspectorSmokeTestHostWindow : EditorWindow
    {
        private UnityEditor.Editor _editorUnderTest;
        private Vector2 _scroll;

        public Exception LastException;
        public int CompletedLayoutCount;
        public int CompletedRepaintCount;

        public static InspectorSmokeTestHostWindow ShowFor(UnityEditor.Editor editor, float width, float height)
        {
            var host = CreateInstance<InspectorSmokeTestHostWindow>();
            host._editorUnderTest = editor;
            host.titleContent = new GUIContent("Inspector Smoke Host");
            host.position = new Rect(0f, 0f, width, height);
            host.ShowUtility();
            return host;
        }

        private void OnGUI()
        {
            Event currentEvent = Event.current;
            EventType eventType = currentEvent != null ? currentEvent.type : EventType.Ignore;
            try
            {
                if (_editorUnderTest != null)
                {
                    _scroll = EditorGUILayout.BeginScrollView(_scroll);
                    _editorUnderTest.OnInspectorGUI();
                    EditorGUILayout.EndScrollView();
                }

                if (eventType == EventType.Layout)
                {
                    CompletedLayoutCount++;
                }
                else if (eventType == EventType.Repaint)
                {
                    CompletedRepaintCount++;
                }
            }
            catch (ExitGUIException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LastException = ex;
            }
        }
    }
}
