using System;
using System.Text;
using CycloneGames.BehaviorTree.Runtime.Components;
using CycloneGames.Logging;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using CycloneGames.UnityObjectIdentity;

namespace CycloneGames.BehaviorTree.Editor
{
    public class BehaviorTreeEditor : EditorWindow
    {
        private static readonly LogChannel Log = BehaviorTreeEditorLog.Channel;
        private const string DEBUG_FLAG = "[BehaviorTreeEditor]";
        private BehaviorTreeView _behaviorTreeView;
        private BTInspectorView _inspectorView;
        private ToolbarSearchField _searchField;
        private Label _statsLabel;
        private ToolbarButton _saveButton;
        private ToolbarButton _sortButton;
        private ToolbarButton _repairAssetButton;
        private ToolbarButton _repairRootButton;
        private bool _authoringReadOnly;
        [MenuItem("Tools/CycloneGames/Behavior Tree/Behavior Tree Editor")]
        public static void OpenWindow()
        {
            BehaviorTreeEditor wnd = GetWindow<BehaviorTreeEditor>();
            wnd.titleContent = new GUIContent("Behavior Tree Editor");
        }
#if UNITY_6000_6_OR_NEWER
        [OnOpenAsset]
        public static bool OnOpenAsset(EntityId entityId, int line)
        {
            if (EditorUtility.EntityIdToObject(entityId) is Runtime.BehaviorTree tree)
            {
                Selection.activeObject = tree;
                OpenWindow();
                return true;
            }
            return false;
        }
#else
        [OnOpenAsset]
        public static bool OnOpenAsset(int instanceID, int line)
        {
            // Unity 6.0-6.5 only dispatch the documented int callback signature; the EntityId overload
            // becomes the only option when the int identity APIs turn into errors.
#pragma warning disable 0618
            UnityEngine.Object asset = EditorUtility.InstanceIDToObject(instanceID);
#pragma warning restore 0618
            if (asset is Runtime.BehaviorTree tree)
            {
                Selection.activeObject = tree;
                OpenWindow();
                return true;
            }
            return false;
        }
#endif

        private static bool CanOpenAssetInEditor(Runtime.BehaviorTree tree)
        {
#if UNITY_6000_4_OR_NEWER
            return AssetDatabase.CanOpenAssetInEditor(tree.GetEntityId());
#else
            // Below 6.4 the int overload is the only shape this editor documents; it is deprecated from
            // the version that added the EntityId overload, so the call is suppressed rather than routed.
#pragma warning disable 0618
            return AssetDatabase.CanOpenAssetInEditor(unchecked((int)UnityObjectId.Of(tree)));
#pragma warning restore 0618
#endif
        }

        public void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.Clear();

            CreateToolbar(root);

            var visualTree = BehaviorTreeEditorResources.EditorLayout;
            if (visualTree == null)
            {
                root.Add(new Label("Behavior Tree editor assets are unavailable. See the Console for the missing asset GUID."));
                return;
            }

            visualTree.CloneTree(root);

            _behaviorTreeView = root.Q<BehaviorTreeView>();
            _inspectorView = root.Q<BTInspectorView>();

            root.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.S && evt.actionKey)
                {
                    Save();
                    evt.StopPropagation();
                }
            });

            _behaviorTreeView.OnNodeSelectionChanged += OnNodeSelectionChange;
            OnSelectionChange();
            RefreshAuthoringControls();
            UpdateStats();
        }

        private void CreateToolbar(VisualElement root)
        {
            var toolbar = new Toolbar();
            toolbar.style.flexShrink = 0;

            _saveButton = new ToolbarButton(Save) { text = "Save" };
            toolbar.Add(_saveButton);

            var validateButton = new ToolbarButton(ValidateCurrentTree) { text = "Validate" };
            toolbar.Add(validateButton);

            _sortButton = new ToolbarButton(() => _behaviorTreeView?.SortNodes()) { text = "Sort" };
            toolbar.Add(_sortButton);

            var rootButton = new ToolbarButton(() => _behaviorTreeView?.ReturnToRoot()) { text = "Focus Root" };
            toolbar.Add(rootButton);

            _repairAssetButton = new ToolbarButton(RepairAuthoringData) { text = "Repair Asset" };
            _repairAssetButton.tooltip = "Repair null or missing authoring lists and sub-asset ownership with Undo support.";
            toolbar.Add(_repairAssetButton);

            _repairRootButton = new ToolbarButton(RepairMissingRoot) { text = "Repair Root" };
            _repairRootButton.tooltip = "Restore a missing root reference or create a root explicitly.";
            toolbar.Add(_repairRootButton);

            var refreshButton = new ToolbarButton(() =>
            {
                if (_behaviorTreeView?.Tree != null)
                {
                    _behaviorTreeView.PopulateView(_behaviorTreeView.Tree);
                    UpdateStats();
                }
            }) { text = "Refresh" };
            toolbar.Add(refreshButton);

            toolbar.Add(new ToolbarSpacer());

            _searchField = new ToolbarSearchField();
            _searchField.style.minWidth = 220;
            _searchField.RegisterValueChangedCallback(evt =>
            {
                _behaviorTreeView?.SetSearchFilter(evt.newValue);
                UpdateStats();
            });
            toolbar.Add(_searchField);

            _statsLabel = new Label("No tree")
            {
                name = "bt-editor-stats"
            };
            _statsLabel.style.marginLeft = 8;
            _statsLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            _statsLabel.style.color = new StyleColor(new Color(0.72f, 0.72f, 0.72f));
            toolbar.Add(_statsLabel);

            root.Add(toolbar);
        }

        private void Save()
        {
            if (_authoringReadOnly || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Log.Warning("Save skipped: behavior tree authoring is read-only in Play Mode.");
                return;
            }

            if (_behaviorTreeView == null || !_behaviorTreeView.HasTree || _behaviorTreeView.Tree == null)
            {
                Log.Warning("Save skipped: no behavior tree is currently loaded.");
                return;
            }

            StringBuilder log = new StringBuilder();
            log.Append(DEBUG_FLAG);
            log.AppendLine("Save Behavior Tree : " + _behaviorTreeView.Tree.name);
            log.AppendLine("Path : " + AssetDatabase.GetAssetPath(_behaviorTreeView.Tree));
            Log.Info(log.ToString());
            AssetDatabase.SaveAssetIfDirty(_behaviorTreeView.Tree);
        }

        private void RepairMissingRoot()
        {
            if (_behaviorTreeView == null || !_behaviorTreeView.HasTree)
            {
                EditorUtility.DisplayDialog("Behavior Tree Root Repair", "No tree selected.", "OK");
                return;
            }

            bool repaired = _behaviorTreeView.TryRepairMissingRoot(out string message);
            EditorUtility.DisplayDialog(
                repaired ? "Behavior Tree Root Repaired" : "Behavior Tree Root Repair",
                message,
                "OK");

            if (repaired)
            {
                UpdateStats();
            }
        }

        private void RepairAuthoringData()
        {
            if (_behaviorTreeView == null || !_behaviorTreeView.HasTree)
            {
                EditorUtility.DisplayDialog("Behavior Tree Asset Repair", "No tree selected.", "OK");
                return;
            }

            bool repaired = _behaviorTreeView.TryRepairAuthoringData(out string message);
            EditorUtility.DisplayDialog(
                repaired ? "Behavior Tree Asset Repaired" : "Behavior Tree Asset Repair",
                message,
                "OK");

            if (repaired)
            {
                UpdateStats();
            }
        }

        private void OnEnable()
        {
            _authoringReadOnly = EditorApplication.isPlayingOrWillChangePlaymode;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.update -= OnEditorUpdate;
        }
        private void OnPlayModeStateChanged(PlayModeStateChange modeState)
        {
            _authoringReadOnly = modeState != PlayModeStateChange.EnteredEditMode;
            RefreshAuthoringControls();
            switch (modeState)
            {
                case PlayModeStateChange.EnteredEditMode:
                    BehaviorTreeView.InvalidateRunnerCache();
                    OnSelectionChange();
                    break;
                case PlayModeStateChange.EnteredPlayMode:
                    BehaviorTreeView.InvalidateRunnerCache();
                    OnSelectionChange();
                    break;
                default:
                    break;
            }
        }

        private void RefreshAuthoringControls()
        {
            bool authoringEnabled = !_authoringReadOnly && !EditorApplication.isPlayingOrWillChangePlaymode;
            _saveButton?.SetEnabled(authoringEnabled);
            _sortButton?.SetEnabled(authoringEnabled);
            _repairAssetButton?.SetEnabled(authoringEnabled);
            _repairRootButton?.SetEnabled(authoringEnabled);
        }

        private Runtime.BehaviorTree _lastTree;

        private void OnSelectionChange()
        {
            if (!Application.isPlaying && _lastTree != null)
            {
                _lastTree.SetEditorOwner(null);
            }
            _lastTree = Selection.activeObject as Runtime.BehaviorTree;
            if (!_lastTree)
            {
                if (Selection.activeObject)
                {
                    BTRunnerComponent runner;
                    try
                    {
                        runner = Selection.activeGameObject.GetComponent<BTRunnerComponent>();
                    }
                    catch (Exception)
                    {
                        runner = null;
                    }
                    if (runner)
                    {
                        _lastTree = runner.Tree;
                        if (!Application.isPlaying && _lastTree != null)
                        {
                            _lastTree.SetEditorOwner(runner.gameObject);
                        }
                    }
                }
            }

            if (_behaviorTreeView == null) return;

            if (Application.isPlaying)
            {
                if (_lastTree)
                {
                    Log.Info("Open Tree: " + _lastTree.name);
                    _behaviorTreeView.PopulateView(_lastTree);
                    UpdateStats();
                }
                else
                {
                    TryAutoSelectRunningTree();
                }
            }
            else
            {
                if (_lastTree && CanOpenAssetInEditor(_lastTree))
                {
                    Log.Info("Open Tree: " + _lastTree.name);
                    _behaviorTreeView.PopulateView(_lastTree);
                    UpdateStats();
                }
            }
        }

        private void TryAutoSelectRunningTree()
        {
            if (!Application.isPlaying || _behaviorTreeView == null) return;

            if (_behaviorTreeView.Tree != null)
            {
                var runners = BehaviorTreeView.GetCachedRunners();
                int count = runners.Count;
                for (int i = 0; i < count; i++)
                {
                    var runner = runners[i];
                    if (runner != null && runner.Tree != null && runner.RuntimeTree != null)
                    {
                        if (runner.Tree.name == _behaviorTreeView.Tree.name)
                        {
                            _lastTree = runner.Tree;
                            return;
                        }
                    }
                }
            }
        }
        private void OnDestroy()
        {
            EditorApplication.update -= OnEditorUpdate;

            if (_behaviorTreeView != null)
            {
                _behaviorTreeView.OnNodeSelectionChanged -= OnNodeSelectionChange;
                _behaviorTreeView.ClearView();
                _behaviorTreeView = null;
            }

            if (_inspectorView != null)
            {
                _inspectorView.ClearInspector();
                _inspectorView = null;
            }

            if (!Application.isPlaying && _lastTree != null)
            {
                _lastTree.SetEditorOwner(null);
            }
            _lastTree = null;
        }
        private void OnNodeSelectionChange(BTNodeView nodeView)
        {
            _inspectorView.UpdateSelection(nodeView);
            UpdateStats(nodeView);
        }

        private void OnEditorUpdate()
        {
            if (Application.isPlaying && _behaviorTreeView != null)
            {
                _behaviorTreeView.UpdateNodeStates();
            }
        }

        private void ValidateCurrentTree()
        {
            if (_behaviorTreeView == null || !_behaviorTreeView.HasTree)
            {
                EditorUtility.DisplayDialog("Behavior Tree Validation", "No tree selected.", "OK");
                return;
            }

            string report = _behaviorTreeView.GetValidationReport();
            bool passed = report.StartsWith("Validation passed", StringComparison.Ordinal);
            EditorUtility.DisplayDialog(
                passed ? "Behavior Tree Validation Passed" : "Behavior Tree Validation Report",
                report,
                "OK");
        }

        private void UpdateStats(BTNodeView selectedNode = null)
        {
            if (_statsLabel == null)
            {
                return;
            }

            if (_behaviorTreeView == null || !_behaviorTreeView.HasTree)
            {
                _statsLabel.text = "No tree";
                return;
            }

            string selectedText = selectedNode?.Node != null
                ? $" | Selected: {selectedNode.Node.GetType().Name}"
                : string.Empty;

            string modeText = _authoringReadOnly || EditorApplication.isPlayingOrWillChangePlaymode
                ? " | Play Mode: Read Only"
                : string.Empty;
            _statsLabel.text = $"Nodes: {_behaviorTreeView.GetNodeCount()}{selectedText}{modeText}";
        }

        private void OnInspectorUpdate()
        {
            if (Application.isPlaying && _behaviorTreeView != null)
            {
                Repaint();
            }
        }
    }

    internal static class BehaviorTreeEditorResources
    {
        private static readonly LogChannel Log = BehaviorTreeEditorLog.Channel;

        private const string EditorLayoutGuid = "7cc5d4f0bab93384cb8db3533da654e6";
        private const string EditorStyleGuid = "bf8be869980123747aa53e13b8e51d5b";
        private const string NodeLayoutGuid = "657fad77865cc0f48bd32bf9e8736ff5";
        private const string NodeStyleGuid = "58cd66f66a7c2b243b22592bb0975bf7";

        private static VisualTreeAsset _editorLayout;
        private static StyleSheet _editorStyle;
        private static VisualTreeAsset _nodeLayout;
        private static StyleSheet _nodeStyle;
        private static bool _editorLayoutAttempted;
        private static bool _editorStyleAttempted;
        private static bool _nodeLayoutAttempted;
        private static bool _nodeStyleAttempted;
        private static string _nodeLayoutPath;

        public static VisualTreeAsset EditorLayout => Load(
            ref _editorLayout,
            ref _editorLayoutAttempted,
            EditorLayoutGuid,
            "editor layout");

        public static StyleSheet EditorStyle => Load(
            ref _editorStyle,
            ref _editorStyleAttempted,
            EditorStyleGuid,
            "editor style sheet");

        public static StyleSheet NodeStyle => Load(
            ref _nodeStyle,
            ref _nodeStyleAttempted,
            NodeStyleGuid,
            "node style sheet");

        public static string NodeLayoutPath
        {
            get
            {
                if (_nodeLayoutPath != null)
                {
                    return _nodeLayoutPath;
                }

                VisualTreeAsset layout = Load(
                    ref _nodeLayout,
                    ref _nodeLayoutAttempted,
                    NodeLayoutGuid,
                    "node layout");
                _ = NodeStyle;
                _nodeLayoutPath = layout == null ? string.Empty : AssetDatabase.GetAssetPath(layout);
                return _nodeLayoutPath;
            }
        }

        private static T Load<T>(
            ref T cachedAsset,
            ref bool attempted,
            string guid,
            string description)
            where T : UnityEngine.Object
        {
            if (attempted)
            {
                return cachedAsset;
            }

            attempted = true;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path))
            {
                Log.Error($"Missing {description} asset for GUID '{guid}'.");
                return null;
            }

            cachedAsset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (cachedAsset == null)
            {
                Log.Error($"Failed to load {description} at '{path}' (GUID '{guid}').");
            }

            return cachedAsset;
        }
    }
}
