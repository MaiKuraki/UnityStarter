using System;
using System.Globalization;
using System.Text;
using CycloneGames.Logging.Pipeline;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.Logging.Unity.Editor
{
    internal enum LoggingSettingsAssetRole : byte
    {
        InMemory = 0,
        ProjectDefault = 1,
        Profile = 2,
        BuildOverride = 3,
        Mixed = 4
    }

    /// <summary>Grouped settings inspector; cached summaries and validation rebuild only when values change.</summary>
    [CustomEditor(typeof(LoggingSettings))]
    [CanEditMultipleObjects]
    internal sealed class LoggingSettingsEditor : UnityEditor.Editor
    {
        private const string InspectorTitle = "Logging Settings";
        private const string ProcessingTooltip =
            "Queue capacity, record limits, filter budget, critical reserve, backpressure, and lifecycle budgets.";
        private const string RegistrationTooltip =
            "Selects which sinks the bootstrap registers. At least one sink must register for initialization to succeed.";
        private const string FileSinkTooltip =
            "File output location, rotation, flush batching, and source-path disclosure.";
        private const string FilteringTooltip =
            "Inclusive minimum severity and category filter mode applied to the pipeline.";
        private const string ExecutionHint =
            "WebGL Players always run single-threaded regardless of this setting.";
        private const string BackpressureHint =
            "Block applies backpressure to producers with a bounded timeout; DropNewest and DropOldest never block.";
        private const string FilePathHint =
            "Resolved directly inside Application.persistentDataPath. Directory separators and traversal are rejected.";
        private const string CustomPathNotice =
            "Custom paths are a trusted platform integration boundary. Validate quota, permissions, and lifecycle on each target.";
        private const string FilteringHint =
            "minimumSeverity is inclusive. categoryFilter selects All, AllowList, or DenyList; allow/deny entries are runtime pipeline state owned by composition code.";
        private const string ValidationHint =
            "Uses the same fail-closed checks as the Player build preprocessor.";

        private static readonly GUIContent ValidateActionContent = new GUIContent(
            "Validate Settings",
            "Runs the build-time LoggingSettings validator against every selected asset.");

        private static readonly GUIContent ExecutionTitle = new GUIContent(
            "Execution",
            "Selects how the pipeline is pumped: Automatic, Threaded, or SingleThreaded.");
        private static readonly GUIContent QueueLimitsTitle = new GUIContent(
            "Queue & Record Limits",
            "Bounds the queue by count and characters and caps copied record fields.");
        private static readonly GUIContent FilterBudgetTitle = new GUIContent(
            "Filter Budget",
            "Bounds allow/deny category filter entries and their retained characters.");
        private static readonly GUIContent CriticalReserveTitle = new GUIContent(
            "Critical Reserve",
            "Reserved queue capacity for critical records. It reduces contention but does not guarantee delivery.");
        private static readonly GUIContent BackpressureTitle = new GUIContent(
            "Backpressure & Lifecycle",
            "Overflow behavior, shutdown drain budget, maintenance cadence, and sink failure threshold.");
        private static readonly GUIContent UnityHandoffTitle = new GUIContent(
            "Unity Console Handoff",
            "Bounded worker-to-main-thread queue feeding Unity Console.");

        private static readonly GUIContent ExecutionModeLabel = new GUIContent("Execution Mode");
        private static readonly GUIContent MaxQueuedMessagesLabel = new GUIContent("Max Queued Messages");
        private static readonly GUIContent MaxQueuedCharactersLabel = new GUIContent("Max Queued Characters");
        private static readonly GUIContent MaxMessageCharactersLabel = new GUIContent("Max Message Characters");
        private static readonly GUIContent MaxCategoryCharactersLabel = new GUIContent("Max Category Characters");
        private static readonly GUIContent MaxSourcePathCharactersLabel = new GUIContent("Max Source Path Characters");
        private static readonly GUIContent MaxMemberNameCharactersLabel = new GUIContent("Max Member Name Characters");
        private static readonly GUIContent MaxFilterCategoriesLabel = new GUIContent("Max Filter Categories");
        private static readonly GUIContent MaxFilterCharactersLabel = new GUIContent("Max Filter Characters");
        private static readonly GUIContent ReservedCriticalMessagesLabel = new GUIContent("Reserved Critical Messages");
        private static readonly GUIContent ReservedCriticalCharactersLabel = new GUIContent("Reserved Critical Characters");
        private static readonly GUIContent UnityConsoleMaxQueuedMessagesLabel = new GUIContent("Max Queued Messages");
        private static readonly GUIContent UnityConsoleMaxQueuedCharactersLabel = new GUIContent("Max Queued Characters");
        private static readonly GUIContent UnityConsoleOverflowPolicyLabel = new GUIContent("Overflow Policy");
        private static readonly GUIContent ShutdownDrainTimeoutLabel = new GUIContent("Shutdown Drain Timeout (ms)");
        private static readonly GUIContent EnqueueBlockTimeoutLabel = new GUIContent("Enqueue Block Timeout (ms)");
        private static readonly GUIContent MaintenanceIntervalLabel = new GUIContent("Maintenance Interval (ms)");
        private static readonly GUIContent SinkFailureThresholdLabel = new GUIContent("Sink Failure Threshold");
        private static readonly GUIContent OverflowPolicyLabel = new GUIContent("Overflow Policy");
        private static readonly GUIContent CriticalSeverityLabel = new GUIContent("Critical Severity");
        private static readonly GUIContent RegisterUnityConsoleLabel = new GUIContent("Register Unity Console Log Sink");
        private static readonly GUIContent RegisterConsoleLabel = new GUIContent("Register Console Log Sink");
        private static readonly GUIContent RegisterFileLabel = new GUIContent("Register File Log Sink");
        private static readonly GUIContent UsePersistentDataPathLabel = new GUIContent("Use Persistent Data Path");
        private static readonly GUIContent FileNameLabel = new GUIContent("File Name");
        private static readonly GUIContent AllowCustomFilePathLabel = new GUIContent("Allow Custom File Path");
        private static readonly GUIContent CustomFilePathLabel = new GUIContent("Custom File Path");
        private static readonly GUIContent FileMaintenanceModeLabel = new GUIContent("Maintenance Mode");
        private static readonly GUIContent MaxFileBytesLabel = new GUIContent("Max File Bytes");
        private static readonly GUIContent MaxArchiveFilesLabel = new GUIContent("Max Archive Files");
        private static readonly GUIContent FileFlushBatchSizeLabel = new GUIContent("Flush Batch Size");
        private static readonly GUIContent FileFlushIntervalLabel = new GUIContent("Flush Interval (ms)");
        private static readonly GUIContent DurableFlushOnFatalLabel = new GUIContent("Durable Flush On Fatal");
        private static readonly GUIContent FileSourcePathModeLabel = new GUIContent("Source Path Mode");
        private static readonly GUIContent MinimumSeverityLabel = new GUIContent("Minimum Severity");
        private static readonly GUIContent CategoryFilterLabel = new GUIContent("Category Filter");

        private SerializedProperty _executionMode;
        private SerializedProperty _maxQueuedMessages;
        private SerializedProperty _maxQueuedCharacters;
        private SerializedProperty _maxMessageCharacters;
        private SerializedProperty _maxCategoryCharacters;
        private SerializedProperty _maxSourcePathCharacters;
        private SerializedProperty _maxMemberNameCharacters;
        private SerializedProperty _maxFilterCategories;
        private SerializedProperty _maxFilterCharacters;
        private SerializedProperty _reservedCriticalMessages;
        private SerializedProperty _reservedCriticalCharacters;
        private SerializedProperty _unityConsoleMaxQueuedMessages;
        private SerializedProperty _unityConsoleMaxQueuedCharacters;
        private SerializedProperty _unityConsoleOverflowPolicy;
        private SerializedProperty _shutdownDrainTimeoutMs;
        private SerializedProperty _enqueueBlockTimeoutMs;
        private SerializedProperty _maintenanceIntervalMs;
        private SerializedProperty _sinkFailureThreshold;
        private SerializedProperty _overflowPolicy;
        private SerializedProperty _criticalSeverity;
        private SerializedProperty _registerUnityConsoleLogSink;
        private SerializedProperty _registerConsoleLogSink;
        private SerializedProperty _registerFileLogSink;
        private SerializedProperty _usePersistentDataPath;
        private SerializedProperty _fileName;
        private SerializedProperty _allowCustomFilePath;
        private SerializedProperty _customFilePath;
        private SerializedProperty _fileMaintenanceMode;
        private SerializedProperty _maxFileBytes;
        private SerializedProperty _maxArchiveFiles;
        private SerializedProperty _fileFlushBatchSize;
        private SerializedProperty _fileFlushIntervalMs;
        private SerializedProperty _durableFlushOnFatal;
        private SerializedProperty _fileSourcePathMode;
        private SerializedProperty _minimumSeverity;
        private SerializedProperty _categoryFilter;

        private bool _showProcessing = true;
        private bool _showExecution = true;
        private bool _showQueueLimits;
        private bool _showFilterBudget;
        private bool _showCriticalReserve;
        private bool _showBackpressure;
        private bool _showRegistration = true;
        private bool _showUnityHandoff = true;
        private bool _showFileSink = true;
        private bool _showFiltering = true;

        private bool _refreshPresentation;

        private LoggingInspectorStatus _overallStatus;
        private LoggingInspectorStatus _processingStatus;
        private LoggingInspectorStatus _registrationStatus;
        private LoggingInspectorStatus _fileStatus;
        private LoggingInspectorStatus _filterStatus;
        private LoggingInspectorStatus _identityStatus;
        private string _subtitle = string.Empty;
        private string _validationNotice;
        private LoggingInspectorTone _validationNoticeTone;
        private string _processingSummary = string.Empty;
        private string _executionSummary = string.Empty;
        private string _queueLimitsSummary = string.Empty;
        private string _filterBudgetSummary = string.Empty;
        private string _criticalReserveSummary = string.Empty;
        private string _backpressureSummary = string.Empty;
        private string _registrationSummary = string.Empty;
        private string _unityHandoffSummary = string.Empty;
        private string _fileSummary = string.Empty;
        private string _filterSummary = string.Empty;

        private void OnEnable()
        {
            _executionMode = Find(nameof(LoggingSettings.executionMode));
            _maxQueuedMessages = Find(nameof(LoggingSettings.maxQueuedMessages));
            _maxQueuedCharacters = Find(nameof(LoggingSettings.maxQueuedCharacters));
            _maxMessageCharacters = Find(nameof(LoggingSettings.maxMessageCharacters));
            _maxCategoryCharacters = Find(nameof(LoggingSettings.maxCategoryCharacters));
            _maxSourcePathCharacters = Find(nameof(LoggingSettings.maxSourcePathCharacters));
            _maxMemberNameCharacters = Find(nameof(LoggingSettings.maxMemberNameCharacters));
            _maxFilterCategories = Find(nameof(LoggingSettings.maxFilterCategories));
            _maxFilterCharacters = Find(nameof(LoggingSettings.maxFilterCharacters));
            _reservedCriticalMessages = Find(nameof(LoggingSettings.reservedCriticalMessages));
            _reservedCriticalCharacters = Find(nameof(LoggingSettings.reservedCriticalCharacters));
            _unityConsoleMaxQueuedMessages = Find(nameof(LoggingSettings.unityConsoleMaxQueuedMessages));
            _unityConsoleMaxQueuedCharacters = Find(nameof(LoggingSettings.unityConsoleMaxQueuedCharacters));
            _unityConsoleOverflowPolicy = Find(nameof(LoggingSettings.unityConsoleOverflowPolicy));
            _shutdownDrainTimeoutMs = Find(nameof(LoggingSettings.shutdownDrainTimeoutMs));
            _enqueueBlockTimeoutMs = Find(nameof(LoggingSettings.enqueueBlockTimeoutMs));
            _maintenanceIntervalMs = Find(nameof(LoggingSettings.maintenanceIntervalMs));
            _sinkFailureThreshold = Find(nameof(LoggingSettings.sinkFailureThreshold));
            _overflowPolicy = Find(nameof(LoggingSettings.overflowPolicy));
            _criticalSeverity = Find(nameof(LoggingSettings.criticalSeverity));
            _registerUnityConsoleLogSink = Find(nameof(LoggingSettings.registerUnityConsoleLogSink));
            _registerConsoleLogSink = Find(nameof(LoggingSettings.registerConsoleLogSink));
            _registerFileLogSink = Find(nameof(LoggingSettings.registerFileLogSink));
            _usePersistentDataPath = Find(nameof(LoggingSettings.usePersistentDataPath));
            _fileName = Find(nameof(LoggingSettings.fileName));
            _allowCustomFilePath = Find(nameof(LoggingSettings.allowCustomFilePath));
            _customFilePath = Find(nameof(LoggingSettings.customFilePath));
            _fileMaintenanceMode = Find(nameof(LoggingSettings.fileMaintenanceMode));
            _maxFileBytes = Find(nameof(LoggingSettings.maxFileBytes));
            _maxArchiveFiles = Find(nameof(LoggingSettings.maxArchiveFiles));
            _fileFlushBatchSize = Find(nameof(LoggingSettings.fileFlushBatchSize));
            _fileFlushIntervalMs = Find(nameof(LoggingSettings.fileFlushIntervalMs));
            _durableFlushOnFatal = Find(nameof(LoggingSettings.durableFlushOnFatal));
            _fileSourcePathMode = Find(nameof(LoggingSettings.fileSourcePathMode));
            _minimumSeverity = Find(nameof(LoggingSettings.minimumSeverity));
            _categoryFilter = Find(nameof(LoggingSettings.categoryFilter));

            Undo.undoRedoPerformed += OnUndoRedoPerformed;
            RebuildPresentation();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
        }

        private void OnUndoRedoPerformed()
        {
            _refreshPresentation = true;
            Repaint();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            if (_refreshPresentation)
            {
                _refreshPresentation = false;
                RebuildPresentation();
            }

            EditorGUI.BeginChangeCheck();
            bool validateRequested = false;
            using (LoggingInspectorUi.BeginOuterContent())
            using (LoggingInspectorUi.BeginResponsiveLabelWidth())
            {
                LoggingInspectorUi.DrawInspectorTitle(
                    InspectorTitle,
                    _subtitle,
                    LoggingInspectorUi.LoggingColor,
                    _overallStatus,
                    _identityStatus.Label,
                    _identityStatus.Tone,
                    _identityStatus.Tooltip);

                if (!string.IsNullOrEmpty(_validationNotice))
                {
                    LoggingInspectorUi.DrawNotice(_validationNotice, _validationNoticeTone);
                }

                DrawProcessingSection();
                DrawRegistrationSection();
                DrawFileSinkSection();
                DrawFilteringSection();
                validateRequested = DrawActionsSection();
            }

            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                RebuildPresentation();
            }

            if (validateRequested)
            {
                ValidateTargets();
            }
        }

        private void DrawProcessingSection()
        {
            _showProcessing = LoggingInspectorUi.DrawFoldoutHeader(
                "Processing",
                _showProcessing,
                LoggingInspectorUi.ProcessingColor,
                _processingStatus,
                ProcessingTooltip,
                _processingSummary);
            if (!_showProcessing)
            {
                return;
            }

            LoggingInspectorUi.BeginPanel();

            using (LoggingInspectorFoldoutScope executionScope = LoggingInspectorUi.BeginNestedFoldout(
                       ExecutionTitle,
                       _showExecution,
                       summary: _executionSummary))
            {
                _showExecution = executionScope.Expanded;
                if (executionScope.Expanded)
                {
                    LoggingInspectorUi.DrawResponsivePropertyField(_executionMode, ExecutionModeLabel);
                    LoggingInspectorUi.DrawMutedText(ExecutionHint);
                }
            }

            using (LoggingInspectorFoldoutScope queueScope = LoggingInspectorUi.BeginNestedFoldout(
                       QueueLimitsTitle,
                       _showQueueLimits,
                       summary: _queueLimitsSummary))
            {
                _showQueueLimits = queueScope.Expanded;
                if (queueScope.Expanded)
                {
                    LoggingInspectorUi.DrawResponsivePropertyField(_maxQueuedMessages, MaxQueuedMessagesLabel);
                    LoggingInspectorUi.DrawResponsivePropertyField(_maxQueuedCharacters, MaxQueuedCharactersLabel);
                    LoggingInspectorUi.DrawSubsectionLabel("Record Limits");
                    LoggingInspectorUi.DrawResponsivePropertyField(_maxMessageCharacters, MaxMessageCharactersLabel);
                    LoggingInspectorUi.DrawResponsivePropertyField(_maxCategoryCharacters, MaxCategoryCharactersLabel);
                    LoggingInspectorUi.DrawResponsivePropertyField(_maxSourcePathCharacters, MaxSourcePathCharactersLabel);
                    LoggingInspectorUi.DrawResponsivePropertyField(_maxMemberNameCharacters, MaxMemberNameCharactersLabel);
                }
            }

            using (LoggingInspectorFoldoutScope filterBudgetScope = LoggingInspectorUi.BeginNestedFoldout(
                       FilterBudgetTitle,
                       _showFilterBudget,
                       summary: _filterBudgetSummary))
            {
                _showFilterBudget = filterBudgetScope.Expanded;
                if (filterBudgetScope.Expanded)
                {
                    LoggingInspectorUi.DrawResponsivePropertyField(_maxFilterCategories, MaxFilterCategoriesLabel);
                    LoggingInspectorUi.DrawResponsivePropertyField(_maxFilterCharacters, MaxFilterCharactersLabel);
                }
            }

            using (LoggingInspectorFoldoutScope criticalReserveScope = LoggingInspectorUi.BeginNestedFoldout(
                       CriticalReserveTitle,
                       _showCriticalReserve,
                       summary: _criticalReserveSummary))
            {
                _showCriticalReserve = criticalReserveScope.Expanded;
                if (criticalReserveScope.Expanded)
                {
                    LoggingInspectorUi.DrawResponsivePropertyField(_reservedCriticalMessages, ReservedCriticalMessagesLabel);
                    LoggingInspectorUi.DrawResponsivePropertyField(_reservedCriticalCharacters, ReservedCriticalCharactersLabel);
                    LoggingInspectorUi.DrawResponsivePropertyField(_criticalSeverity, CriticalSeverityLabel);
                }
            }

            using (LoggingInspectorFoldoutScope backpressureScope = LoggingInspectorUi.BeginNestedFoldout(
                       BackpressureTitle,
                       _showBackpressure,
                       summary: _backpressureSummary))
            {
                _showBackpressure = backpressureScope.Expanded;
                if (backpressureScope.Expanded)
                {
                    LoggingInspectorUi.DrawResponsivePropertyField(_overflowPolicy, OverflowPolicyLabel);
                    LoggingInspectorUi.DrawResponsivePropertyField(_enqueueBlockTimeoutMs, EnqueueBlockTimeoutLabel);
                    if (!_overflowPolicy.hasMultipleDifferentValues
                        && _overflowPolicy.enumValueIndex == (int)LogQueueOverflowPolicy.Block)
                    {
                        LoggingInspectorUi.DrawNotice(
                            "Block can stall a producer thread. WebGL bootstrap replaces this policy with DropNewest.",
                            LoggingInspectorTone.Warning);
                    }

                    LoggingInspectorUi.DrawResponsivePropertyField(_shutdownDrainTimeoutMs, ShutdownDrainTimeoutLabel);
                    LoggingInspectorUi.DrawResponsivePropertyField(_maintenanceIntervalMs, MaintenanceIntervalLabel);
                    LoggingInspectorUi.DrawResponsivePropertyField(_sinkFailureThreshold, SinkFailureThresholdLabel);
                    LoggingInspectorUi.DrawMutedText(BackpressureHint);
                }
            }

            LoggingInspectorUi.EndPanel();
        }

        private void DrawRegistrationSection()
        {
            _showRegistration = LoggingInspectorUi.DrawFoldoutHeader(
                "Sink Registration",
                _showRegistration,
                LoggingInspectorUi.RegistrationColor,
                _registrationStatus,
                RegistrationTooltip,
                _registrationSummary);
            if (!_showRegistration)
            {
                return;
            }

            LoggingInspectorUi.BeginPanel();
            LoggingInspectorUi.DrawResponsivePropertyField(_registerUnityConsoleLogSink, RegisterUnityConsoleLabel);
            LoggingInspectorUi.DrawResponsivePropertyField(_registerConsoleLogSink, RegisterConsoleLabel);
            LoggingInspectorUi.DrawResponsivePropertyField(_registerFileLogSink, RegisterFileLabel);

            if (!IsEnabledOrMixed(_registerUnityConsoleLogSink)
                && !IsEnabledOrMixed(_registerConsoleLogSink)
                && !IsEnabledOrMixed(_registerFileLogSink))
            {
                LoggingInspectorUi.DrawNotice(
                    "No sink is registered. Logging initialization returns NoSinksConfigured until at least one sink is enabled.",
                    LoggingInspectorTone.Warning);
            }

            if (IsEnabledOrMixed(_registerUnityConsoleLogSink))
            {
                using (LoggingInspectorFoldoutScope handoffScope = LoggingInspectorUi.BeginNestedFoldout(
                           UnityHandoffTitle,
                           _showUnityHandoff,
                           summary: _unityHandoffSummary))
                {
                    _showUnityHandoff = handoffScope.Expanded;
                    if (handoffScope.Expanded)
                    {
                        LoggingInspectorUi.DrawResponsivePropertyField(
                            _unityConsoleMaxQueuedMessages,
                            UnityConsoleMaxQueuedMessagesLabel);
                        LoggingInspectorUi.DrawResponsivePropertyField(
                            _unityConsoleMaxQueuedCharacters,
                            UnityConsoleMaxQueuedCharactersLabel);
                        LoggingInspectorUi.DrawResponsivePropertyField(
                            _unityConsoleOverflowPolicy,
                            UnityConsoleOverflowPolicyLabel);
                        if (!_unityConsoleOverflowPolicy.hasMultipleDifferentValues
                            && _unityConsoleOverflowPolicy.enumValueIndex == (int)LogQueueOverflowPolicy.Block)
                        {
                            LoggingInspectorUi.DrawNotice(
                                "Unity Console handoff supports only DropNewest or DropOldest; it cannot block producer threads.",
                                LoggingInspectorTone.Error);
                        }
                    }
                }
            }

            LoggingInspectorUi.EndPanel();
        }

        private void DrawFileSinkSection()
        {
            _showFileSink = LoggingInspectorUi.DrawFoldoutHeader(
                "File Sink",
                _showFileSink,
                LoggingInspectorUi.FileColor,
                _fileStatus,
                FileSinkTooltip,
                _fileSummary);
            if (!_showFileSink)
            {
                return;
            }

            LoggingInspectorUi.BeginPanel();
            if (!IsEnabledOrMixed(_registerFileLogSink))
            {
                LoggingInspectorUi.DrawMutedText(
                    "File sink is disabled. Enable Register File Log Sink to configure file output.");
                LoggingInspectorUi.EndPanel();
                return;
            }

            LoggingInspectorUi.DrawResponsivePropertyField(_usePersistentDataPath, UsePersistentDataPathLabel);
            if (IsEnabledOrMixed(_usePersistentDataPath))
            {
                LoggingInspectorUi.DrawResponsivePropertyField(_fileName, FileNameLabel);
                if (!_usePersistentDataPath.hasMultipleDifferentValues)
                {
                    LoggingInspectorUi.DrawMutedText(FilePathHint);
                }
            }
            else
            {
                LoggingInspectorUi.DrawResponsivePropertyField(_allowCustomFilePath, AllowCustomFilePathLabel);
                LoggingInspectorUi.DrawResponsivePropertyField(_customFilePath, CustomFilePathLabel);
                LoggingInspectorUi.DrawNotice(CustomPathNotice, LoggingInspectorTone.Info);
            }

            LoggingInspectorUi.DrawSubsectionLabel("Maintenance");
            LoggingInspectorUi.DrawResponsivePropertyField(_fileMaintenanceMode, FileMaintenanceModeLabel);
            LoggingInspectorUi.DrawResponsivePropertyField(_maxFileBytes, MaxFileBytesLabel);
            LoggingInspectorUi.DrawResponsivePropertyField(_maxArchiveFiles, MaxArchiveFilesLabel);

            LoggingInspectorUi.DrawSubsectionLabel("Flush & Privacy");
            LoggingInspectorUi.DrawResponsivePropertyField(_fileFlushBatchSize, FileFlushBatchSizeLabel);
            LoggingInspectorUi.DrawResponsivePropertyField(_fileFlushIntervalMs, FileFlushIntervalLabel);
            LoggingInspectorUi.DrawResponsivePropertyField(_durableFlushOnFatal, DurableFlushOnFatalLabel);
            LoggingInspectorUi.DrawResponsivePropertyField(_fileSourcePathMode, FileSourcePathModeLabel);
            LoggingInspectorUi.EndPanel();
        }

        private void DrawFilteringSection()
        {
            _showFiltering = LoggingInspectorUi.DrawFoldoutHeader(
                "Filtering",
                _showFiltering,
                LoggingInspectorUi.FilterColor,
                _filterStatus,
                FilteringTooltip,
                _filterSummary);
            if (!_showFiltering)
            {
                return;
            }

            LoggingInspectorUi.BeginPanel();
            LoggingInspectorUi.DrawResponsivePropertyField(_minimumSeverity, MinimumSeverityLabel);
            LoggingInspectorUi.DrawResponsivePropertyField(_categoryFilter, CategoryFilterLabel);
            LoggingInspectorUi.DrawMutedText(FilteringHint);
            LoggingInspectorUi.EndPanel();
        }

        private bool DrawActionsSection()
        {
            LoggingInspectorUi.BeginPanel();
            bool clicked = LoggingInspectorUi.DrawPrimaryAction(ValidateActionContent);
            LoggingInspectorUi.DrawMutedText(ValidationHint);
            LoggingInspectorUi.EndPanel();
            return clicked;
        }

        private SerializedProperty Find(string name)
        {
            return serializedObject.FindProperty(name);
        }

        private void RebuildPresentation()
        {
            bool mixedSelection = serializedObject.isEditingMultipleObjects;
            _identityStatus = ResolveIdentityStatus();

            bool unityMixed = _registerUnityConsoleLogSink.hasMultipleDifferentValues;
            bool unityOn = unityMixed || _registerUnityConsoleLogSink.boolValue;
            bool consoleMixed = _registerConsoleLogSink.hasMultipleDifferentValues;
            bool consoleOn = consoleMixed || _registerConsoleLogSink.boolValue;
            bool fileMixed = _registerFileLogSink.hasMultipleDifferentValues;
            bool fileOn = fileMixed || _registerFileLogSink.boolValue;
            int sinkCount = (unityOn ? 1 : 0) + (consoleOn ? 1 : 0) + (fileOn ? 1 : 0);
            bool sinkMixed = unityMixed || consoleMixed || fileMixed;

            string validationError = null;
            bool anyNoSinks = false;
            bool anyBlock = false;
            bool anyUnityBlock = false;
            if (targets != null)
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    if (!(targets[i] is LoggingSettings settings))
                    {
                        continue;
                    }

                    try
                    {
                        LoggingSettingsBuildProcessor.ValidateSettings(settings);
                    }
                    catch (Exception exception)
                    {
                        if (validationError == null)
                        {
                            validationError = exception.Message;
                        }
                    }

                    if (!settings.registerUnityConsoleLogSink
                        && !settings.registerConsoleLogSink
                        && !settings.registerFileLogSink)
                    {
                        anyNoSinks = true;
                    }

                    if (settings.overflowPolicy == LogQueueOverflowPolicy.Block)
                    {
                        anyBlock = true;
                    }

                    if (settings.registerUnityConsoleLogSink
                        && settings.unityConsoleOverflowPolicy == LogQueueOverflowPolicy.Block)
                    {
                        anyUnityBlock = true;
                    }
                }
            }

            if (!string.IsNullOrEmpty(validationError))
            {
                _overallStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Error,
                    "INVALID",
                    validationError);
                _validationNotice = validationError;
                _validationNoticeTone = LoggingInspectorTone.Error;
            }
            else if (mixedSelection)
            {
                _overallStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Neutral,
                    "MIXED",
                    "Multiple LoggingSettings assets are selected. Mixed values stay untouched until edited.");
                _validationNotice = null;
                _validationNoticeTone = LoggingInspectorTone.Neutral;
            }
            else if (anyUnityBlock || anyBlock || anyNoSinks)
            {
                string warning = anyUnityBlock
                    ? "Unity Console handoff supports only DropNewest or DropOldest; it cannot block producer threads."
                    : anyBlock
                        ? "Queue overflow policy Block can stall a producer thread. WebGL bootstrap replaces this policy with DropNewest."
                        : "No sink is registered. Logging initialization returns NoSinksConfigured until at least one sink is enabled.";
                _overallStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Warning,
                    "CHECK",
                    warning);
                _validationNotice = null;
                _validationNoticeTone = LoggingInspectorTone.Warning;
            }
            else
            {
                _overallStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Ready,
                    "VALID",
                    "Passes build-time validation with at least one registered sink.");
                _validationNotice = null;
                _validationNoticeTone = LoggingInspectorTone.Neutral;
            }

            string sinkList = sinkCount == 0
                ? "No sinks"
                : BuildSinkList(unityOn, consoleOn, fileOn);
            RebuildHeaderPresentation(mixedSelection, sinkList);
            RebuildProcessingPresentation();
            RebuildRegistrationPresentation(sinkCount, sinkMixed, sinkList);
            RebuildFilePresentation();
            RebuildFilteringPresentation();
        }

        internal static LoggingSettingsAssetRole ClassifyAssetRole(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return LoggingSettingsAssetRole.InMemory;
            }

            if (string.Equals(
                    assetPath,
                    LoggingSettingsBuildProcessor.CanonicalSettingsAssetPath,
                    StringComparison.Ordinal))
            {
                return LoggingSettingsAssetRole.ProjectDefault;
            }

            if (string.Equals(
                    assetPath,
                    LoggingSettingsBuildOverrideTransaction.GeneratedSettingsAssetPath,
                    StringComparison.Ordinal))
            {
                return LoggingSettingsAssetRole.BuildOverride;
            }

            return LoggingSettingsAssetRole.Profile;
        }

        private LoggingInspectorStatus ResolveIdentityStatus()
        {
            string firstPath = string.Empty;
            bool mixedPaths = false;
            if (targets != null)
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    string path = targets[i] != null
                        ? AssetDatabase.GetAssetPath(targets[i])
                        : string.Empty;
                    if (i == 0)
                    {
                        firstPath = path;
                    }
                    else if (!string.Equals(firstPath, path, StringComparison.Ordinal))
                    {
                        mixedPaths = true;
                        break;
                    }
                }
            }

            if (mixedPaths)
            {
                return new LoggingInspectorStatus(
                    LoggingInspectorTone.Neutral,
                    "MIXED ASSETS",
                    "Selected LoggingSettings assets live at different paths and therefore have different roles.");
            }

            LoggingSettingsAssetRole role = ClassifyAssetRole(firstPath);
            switch (role)
            {
                case LoggingSettingsAssetRole.ProjectDefault:
                    return new LoggingInspectorStatus(
                        LoggingInspectorTone.Ready,
                        "DEFAULT",
                        "Project default asset at "
                        + LoggingSettingsBuildProcessor.CanonicalSettingsAssetPath
                        + ". Automatic bootstrap resolves it from Resources when no explicit settings or provider is supplied.");
                case LoggingSettingsAssetRole.BuildOverride:
                    return new LoggingInspectorStatus(
                        LoggingInspectorTone.Warning,
                        "BUILD OVERRIDE",
                        "Temporary generated build override at "
                        + LoggingSettingsBuildOverrideTransaction.GeneratedSettingsAssetPath
                        + ". It belongs to the build transaction; do not edit or commit it.");
                case LoggingSettingsAssetRole.Profile:
                    return new LoggingInspectorStatus(
                        LoggingInspectorTone.Info,
                        "PROFILE",
                        "Profile asset at "
                        + firstPath
                        + ". It is not auto-loaded; select it through LoggingSettingsResolver.SetProvider or pass it to LoggingBootstrap.Initialize/Reinitialize.");
                default:
                    return new LoggingInspectorStatus(
                        LoggingInspectorTone.Neutral,
                        "IN-MEMORY",
                        "Unsaved or runtime-created LoggingSettings instance; it is not loaded from the canonical Resources path.");
            }
        }

        private void RebuildHeaderPresentation(
            bool mixedSelection,
            string sinkList)
        {
            if (mixedSelection)
            {
                _subtitle = "Multiple LoggingSettings assets selected";
                return;
            }

            string execution = FormatEnum(_executionMode);
            string severity = FormatEnum(_minimumSeverity);
            _subtitle = execution + "  •  " + sinkList + "  •  min " + severity;
        }

        private void RebuildProcessingPresentation()
        {
            if (_executionMode.hasMultipleDifferentValues)
            {
                _processingStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Neutral,
                    "MIXED",
                    "Execution mode differs between selected assets.");
            }
            else
            {
                _processingStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Info,
                    GetExecutionShortLabel(_executionMode),
                    "Execution mode: " + FormatEnum(_executionMode));
            }

            _processingSummary = _maxQueuedMessages.hasMultipleDifferentValues
                || _maxQueuedCharacters.hasMultipleDifferentValues
                ? "Mixed queue capacity"
                : FormatCount(_maxQueuedMessages.intValue)
                    + " queued  ·  "
                    + FormatCompact(_maxQueuedCharacters.intValue)
                    + " chars";

            _executionSummary = FormatEnum(_executionMode);

            if (_maxQueuedMessages.hasMultipleDifferentValues
                || _maxQueuedCharacters.hasMultipleDifferentValues
                || _maxMessageCharacters.hasMultipleDifferentValues)
            {
                _queueLimitsSummary = "Mixed limits";
            }
            else
            {
                _queueLimitsSummary = FormatCount(_maxQueuedMessages.intValue)
                    + " queued  ·  "
                    + FormatCompact(_maxQueuedCharacters.intValue)
                    + " chars  ·  "
                    + FormatCount(_maxMessageCharacters.intValue)
                    + " msg cap";
            }

            _filterBudgetSummary = _maxFilterCategories.hasMultipleDifferentValues
                || _maxFilterCharacters.hasMultipleDifferentValues
                ? "Mixed budget"
                : FormatCount(_maxFilterCategories.intValue)
                    + " categories  ·  "
                    + FormatCompact(_maxFilterCharacters.intValue)
                    + " chars";

            _criticalReserveSummary = _reservedCriticalMessages.hasMultipleDifferentValues
                || _reservedCriticalCharacters.hasMultipleDifferentValues
                ? "Mixed reserve"
                : FormatCount(_reservedCriticalMessages.intValue)
                    + " msgs  ·  "
                    + FormatCompact(_reservedCriticalCharacters.intValue)
                    + " chars @ "
                    + FormatEnum(_criticalSeverity);

            _backpressureSummary = _overflowPolicy.hasMultipleDifferentValues
                || _enqueueBlockTimeoutMs.hasMultipleDifferentValues
                || _shutdownDrainTimeoutMs.hasMultipleDifferentValues
                ? "Mixed policy"
                : FormatEnum(_overflowPolicy)
                    + "  ·  block "
                    + FormatCount(_enqueueBlockTimeoutMs.intValue)
                    + " ms  ·  drain "
                    + FormatCount(_shutdownDrainTimeoutMs.intValue)
                    + " ms";
        }

        private void RebuildRegistrationPresentation(
            int sinkCount,
            bool sinkMixed,
            string sinkList)
        {
            if (sinkMixed)
            {
                _registrationStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Neutral,
                    "MIXED",
                    "Sink registration differs between selected assets.");
                _registrationSummary = "Mixed sink registration";
            }
            else if (sinkCount == 0)
            {
                _registrationStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Warning,
                    "NO SINKS",
                    "At least one sink must register; otherwise initialization returns NoSinksConfigured.");
                _registrationSummary = "None registered";
            }
            else
            {
                _registrationStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Ready,
                    sinkCount == 1 ? "1 SINK" : sinkCount + " SINKS",
                    "Registered sinks: " + sinkList);
                _registrationSummary = sinkList;
            }

            _unityHandoffSummary = _unityConsoleMaxQueuedMessages.hasMultipleDifferentValues
                || _unityConsoleMaxQueuedCharacters.hasMultipleDifferentValues
                || _unityConsoleOverflowPolicy.hasMultipleDifferentValues
                ? "Mixed handoff limits"
                : FormatCount(_unityConsoleMaxQueuedMessages.intValue)
                    + " queued  ·  "
                    + FormatCompact(_unityConsoleMaxQueuedCharacters.intValue)
                    + " chars  ·  "
                    + FormatEnum(_unityConsoleOverflowPolicy);
        }

        private void RebuildFilePresentation()
        {
            if (_registerFileLogSink.hasMultipleDifferentValues)
            {
                _fileStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Neutral,
                    "MIXED",
                    "File sink registration differs between selected assets.");
                _fileSummary = "Mixed file sink state";
                return;
            }

            if (!_registerFileLogSink.boolValue)
            {
                _fileStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Disabled,
                    "OFF",
                    "File sink is not registered; file output is not configured.");
                _fileSummary = "File sink disabled";
                return;
            }

            _fileStatus = new LoggingInspectorStatus(
                LoggingInspectorTone.Ready,
                "ON",
                "File sink is registered.");

            string target;
            if (_usePersistentDataPath.hasMultipleDifferentValues)
            {
                target = "mixed path mode";
            }
            else if (_usePersistentDataPath.boolValue)
            {
                target = _fileName.hasMultipleDifferentValues
                    ? "(mixed name)"
                    : string.IsNullOrWhiteSpace(_fileName.stringValue)
                        ? "(unnamed)"
                        : _fileName.stringValue.Trim();
            }
            else
            {
                target = "custom path";
            }

            string maintenance = FormatEnum(_fileMaintenanceMode);
            string size = _maxFileBytes.hasMultipleDifferentValues
                ? "mixed size"
                : FormatStorage(_maxFileBytes.longValue);
            string archives = _maxArchiveFiles.hasMultipleDifferentValues
                ? "mixed"
                : FormatCount(_maxArchiveFiles.intValue);
            _fileSummary = target
                + "  ·  "
                + maintenance
                + "  ·  "
                + size
                + " × "
                + archives;
        }

        private void RebuildFilteringPresentation()
        {
            if (_minimumSeverity.hasMultipleDifferentValues)
            {
                _filterStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Neutral,
                    "MIXED",
                    "Minimum severity differs between selected assets.");
            }
            else
            {
                string severity = FormatEnum(_minimumSeverity);
                _filterStatus = new LoggingInspectorStatus(
                    LoggingInspectorTone.Info,
                    severity.ToUpperInvariant(),
                    "Minimum severity: " + severity);
            }

            _filterSummary = _categoryFilter.hasMultipleDifferentValues
                ? "Mixed categories"
                : GetCategoryDisplay(_categoryFilter.enumValueIndex);
        }

        private static bool IsEnabledOrMixed(SerializedProperty property)
        {
            return property.hasMultipleDifferentValues || property.boolValue;
        }

        private static string FormatEnum(SerializedProperty property)
        {
            if (property.hasMultipleDifferentValues)
            {
                return "Mixed";
            }

            int index = property.enumValueIndex;
            string[] names = property.enumNames;
            return index >= 0 && index < names.Length
                ? names[index]
                : "Unknown";
        }

        private static string GetExecutionShortLabel(SerializedProperty property)
        {
            switch ((LoggingSettings.ExecutionMode)property.enumValueIndex)
            {
                case LoggingSettings.ExecutionMode.Automatic:
                    return "AUTO";
                case LoggingSettings.ExecutionMode.Threaded:
                    return "THREADED";
                case LoggingSettings.ExecutionMode.SingleThreaded:
                    return "SINGLE";
                default:
                    return "UNKNOWN";
            }
        }

        private static string GetCategoryDisplay(int enumIndex)
        {
            switch ((LogCategoryFilterMode)enumIndex)
            {
                case LogCategoryFilterMode.All:
                    return "All categories";
                case LogCategoryFilterMode.AllowList:
                    return "Allow list";
                case LogCategoryFilterMode.DenyList:
                    return "Deny list";
                default:
                    return "Unknown";
            }
        }

        private static string BuildSinkList(bool unityOn, bool consoleOn, bool fileOn)
        {
            var builder = new StringBuilder(40);
            AppendSink(builder, unityOn, "Unity Console");
            AppendSink(builder, consoleOn, "Process Console");
            AppendSink(builder, fileOn, "File");
            return builder.ToString();
        }

        private static void AppendSink(StringBuilder builder, bool enabled, string name)
        {
            if (!enabled)
            {
                return;
            }

            if (builder.Length > 0)
            {
                builder.Append(" + ");
            }

            builder.Append(name);
        }

        private static string FormatCount(int value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        private static string FormatCompact(int value)
        {
            if (value >= 1000000)
            {
                return (value / 1000000f).ToString("0.#", CultureInfo.InvariantCulture) + "M";
            }

            if (value >= 1000)
            {
                return (value / 1000f).ToString("0.#", CultureInfo.InvariantCulture) + "K";
            }

            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string FormatStorage(long bytes)
        {
            const long kilobyte = 1024L;
            const long megabyte = kilobyte * 1024L;
            const long gigabyte = megabyte * 1024L;
            if (bytes >= gigabyte)
            {
                return (bytes / (float)gigabyte).ToString("0.#", CultureInfo.InvariantCulture) + " GB";
            }

            if (bytes >= megabyte)
            {
                return (bytes / (float)megabyte).ToString("0.#", CultureInfo.InvariantCulture) + " MB";
            }

            if (bytes >= kilobyte)
            {
                return (bytes / (float)kilobyte).ToString("0.#", CultureInfo.InvariantCulture) + " KB";
            }

            return bytes.ToString(CultureInfo.InvariantCulture) + " B";
        }

        private void ValidateTargets()
        {
            try
            {
                foreach (UnityEngine.Object selected in targets)
                {
                    LoggingSettingsBuildProcessor.ValidateSettings((LoggingSettings)selected);
                }

                EditorUtility.DisplayDialog("Logging Settings", "All selected settings are valid.", "OK");
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog("Logging Settings Validation", exception.Message, "OK");
            }
        }
    }
}
