using CycloneGames.Logging;
using CycloneGames.Logging.Pipeline;
using UnityEngine;

namespace CycloneGames.Logging.Unity
{
    /// <summary>
    /// Unity authoring bridge for the pure C# logging pipeline.
    /// Runtime state is copied from this asset during bootstrap and is never stored in it.
    /// </summary>
    [CreateAssetMenu(fileName = "LoggingSettings", menuName = "CycloneGames/Logging/Settings", order = 0)]
    public sealed class LoggingSettings : ScriptableObject
    {
        public const string SettingsResourcePath = "CycloneGames.Logging.Unity/LoggingSettings";
        public const string BuildOverrideResourcePath = "CycloneGames.Logging.Unity/LoggingSettingsBuildOverride";

        public enum ExecutionMode : byte
        {
            Automatic = 0,
            Threaded = 1,
            SingleThreaded = 2
        }

        // Section grouping lives in LoggingSettingsEditor; omit [Header] to avoid duplicate PropertyField headers.
        [Tooltip("Selects Automatic, Threaded, or SingleThreaded dispatch. WebGL Players always run single-threaded.")]
        public ExecutionMode executionMode = ExecutionMode.Automatic;

        [Tooltip("Maximum number of records retained in the bounded pipeline queue.")]
        public int maxQueuedMessages = LogPipelineOptions.DefaultMaxQueuedMessages;
        [Tooltip("Approximate character budget retained by queued records.")]
        public int maxQueuedCharacters = LogPipelineOptions.DefaultMaxQueuedCharacters;

        [Tooltip("Maximum copied characters per message before truncation.")]
        public int maxMessageCharacters = LogPipelineOptions.DefaultMaxMessageCharacters;
        [Tooltip("Maximum copied characters per category identifier.")]
        public int maxCategoryCharacters = LogPipelineOptions.DefaultMaxCategoryCharacters;
        [Tooltip("Maximum copied characters per source file path.")]
        public int maxSourcePathCharacters = LogPipelineOptions.DefaultMaxSourcePathCharacters;
        [Tooltip("Maximum copied characters per member name.")]
        public int maxMemberNameCharacters = LogPipelineOptions.DefaultMaxMemberNameCharacters;

        [Tooltip("Maximum number of allow/deny category filter entries.")]
        public int maxFilterCategories = LogPipelineOptions.DefaultMaxFilterCategories;
        [Tooltip("Total character budget retained by allow/deny filter snapshots.")]
        public int maxFilterCharacters = LogPipelineOptions.DefaultMaxFilterCharacters;

        [Tooltip("Queue slots kept for records at or above the critical severity.")]
        public int reservedCriticalMessages = LogPipelineOptions.DefaultReservedCriticalMessages;
        [Tooltip("Character budget kept for records at or above the critical severity.")]
        public int reservedCriticalCharacters = LogPipelineOptions.DefaultReservedCriticalCharacters;

        [Tooltip("Maximum records waiting in the Unity Console handoff queue.")]
        public int unityConsoleMaxQueuedMessages = UnityConsoleLogSinkOptions.DefaultMaxQueuedMessages;
        [Tooltip("Character budget retained by the Unity Console handoff queue.")]
        public int unityConsoleMaxQueuedCharacters = UnityConsoleLogSinkOptions.DefaultMaxQueuedCharacters;
        [Tooltip("DropNewest or DropOldest. The Unity Console handoff cannot block producer threads.")]
        public LogQueueOverflowPolicy unityConsoleOverflowPolicy = LogQueueOverflowPolicy.DropNewest;

        [Tooltip("Maximum milliseconds shutdown may spend draining queued records.")]
        public int shutdownDrainTimeoutMs = LogPipelineOptions.DefaultShutdownDrainTimeoutMs;
        [Tooltip("Maximum milliseconds a producer may block when overflowPolicy is Block.")]
        public int enqueueBlockTimeoutMs = 1;
        [Tooltip("Milliseconds between queue maintenance passes.")]
        public int maintenanceIntervalMs = LogPipelineOptions.DefaultMaintenanceIntervalMs;
        [Tooltip("Consecutive sink failures before the sink is quarantined.")]
        public int sinkFailureThreshold = LogPipelineOptions.DefaultSinkFailureThreshold;
        [Tooltip("DropNewest, DropOldest, or bounded Block. Block can stall a producer thread.")]
        public LogQueueOverflowPolicy overflowPolicy = LogQueueOverflowPolicy.DropNewest;

        [Tooltip("Severity that may use reserved queue capacity. This is not an absolute delivery guarantee.")]
        public LogSeverity criticalSeverity = LogSeverity.Error;

        [Tooltip("Registers the bounded worker-to-main-thread handoff to Unity Console.")]
        public bool registerUnityConsoleLogSink = true;
        [Tooltip("Registers the process console sink using stdout/stderr.")]
        public bool registerConsoleLogSink;
        [Tooltip("Registers the bounded file sink with rotation and flush controls.")]
        public bool registerFileLogSink;

        [Tooltip("Writes beneath Application.persistentDataPath using fileName.")]
        public bool usePersistentDataPath = true;
        [Tooltip("Portable leaf file name inside Application.persistentDataPath. Directory separators and traversal are rejected.")]
        public string fileName = "App.log";
        [Tooltip("Explicit opt-in required before customFilePath is used.")]
        public bool allowCustomFilePath;
        [Tooltip("Fully qualified absolute directory for the file sink. The target platform owns permission, quota, retention, and cleanup validation.")]
        public string customFilePath = string.Empty;
        [Tooltip("None ignores file growth, WarnOnly reports it, and Rotate bounds it.")]
        public FileMaintenanceMode fileMaintenanceMode = FileMaintenanceMode.Rotate;
        [Tooltip("Maximum active log file size in bytes before rotation.")]
        public long maxFileBytes = 10L * 1024L * 1024L;
        [Tooltip("Maximum rotated archive files retained.")]
        public int maxArchiveFiles = 5;
        [Tooltip("Queued file records buffered before a batched flush.")]
        public int fileFlushBatchSize = 64;
        [Tooltip("Maximum milliseconds between file flushes.")]
        public int fileFlushIntervalMs = 1000;
        [Tooltip("Forces an operating-system durable flush when a Fatal record arrives. Error and above already flush immediately; durable applies only to Fatal.")]
        public bool durableFlushOnFatal = true;
        [Tooltip("FileName hides source directories, None removes the path, and FullPath discloses build-machine or layout information.")]
        public LogSourcePathMode fileSourcePathMode = LogSourcePathMode.FileName;

        [Tooltip("Inclusive minimum severity accepted by the pipeline.")]
        public LogSeverity minimumSeverity = LogSeverity.Info;
        [Tooltip("All accepts every category; AllowList and DenyList require runtime filter entries owned by composition code.")]
        public LogCategoryFilterMode categoryFilter = LogCategoryFilterMode.All;

        // Build-only provenance is serialized into the temporary Resources override so an
        // interrupted Editor transaction can prove ownership before deleting the asset.
        [SerializeField, HideInInspector] private string buildOverrideTransactionId = string.Empty;
        [SerializeField, HideInInspector] private string buildOverrideProjectToken = string.Empty;
        [SerializeField, HideInInspector] private string buildOverridePayloadHash = string.Empty;

        internal void SetBuildOverrideProvenance(string transactionId, string projectToken, string payloadHash)
        {
            buildOverrideTransactionId = transactionId ?? string.Empty;
            buildOverrideProjectToken = projectToken ?? string.Empty;
            buildOverridePayloadHash = payloadHash ?? string.Empty;
        }

        internal void ClearBuildOverrideProvenance()
        {
            buildOverrideTransactionId = string.Empty;
            buildOverrideProjectToken = string.Empty;
            buildOverridePayloadHash = string.Empty;
        }

        internal bool TryGetBuildOverrideProvenance(
            out string transactionId,
            out string projectToken,
            out string payloadHash)
        {
            transactionId = buildOverrideTransactionId;
            projectToken = buildOverrideProjectToken;
            payloadHash = buildOverridePayloadHash;
            return !string.IsNullOrEmpty(transactionId) &&
                   !string.IsNullOrEmpty(projectToken) &&
                   !string.IsNullOrEmpty(payloadHash);
        }
    }
}
