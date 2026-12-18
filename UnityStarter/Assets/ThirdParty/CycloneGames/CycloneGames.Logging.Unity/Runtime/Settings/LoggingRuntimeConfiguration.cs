using System;
using System.IO;
using CycloneGames.Logging;
using CycloneGames.Logging.Pipeline;
using UnityEngine;

namespace CycloneGames.Logging.Unity
{
    [Flags]
    internal enum LoggingPlatformCapabilities : uint
    {
        None = 0,
        SupportsThreading = 1u << 0,
        SupportsFileSink = 1u << 1,
        SupportsBlockingOverflow = 1u << 2,
        SupportsUnityConsoleSink = 1u << 3,
        All = SupportsThreading
            | SupportsFileSink
            | SupportsBlockingOverflow
            | SupportsUnityConsoleSink
    }

    internal static class LoggingPlatformPolicy
    {
        internal static LoggingPlatformCapabilities Current
        {
            get
            {
                LoggingPlatformCapabilities capabilities = LoggingPlatformCapabilities.All;
#if UNITY_WEBGL && !UNITY_EDITOR
                capabilities &= ~(LoggingPlatformCapabilities.SupportsThreading
                    | LoggingPlatformCapabilities.SupportsFileSink
                    | LoggingPlatformCapabilities.SupportsBlockingOverflow);
#endif
#if UNITY_SERVER
                capabilities &= ~LoggingPlatformCapabilities.SupportsUnityConsoleSink;
#endif
                return capabilities;
            }
        }
    }

    // Immutable snapshot of resolved settings after platform capability normalization.
    internal sealed class LoggingRuntimeConfiguration
    {
        internal readonly LogPipelineOptions PipelineOptions;
        internal readonly UnityConsoleLogSinkOptions UnityConsoleOptions;
        internal readonly bool UseUnityConsole;
        internal readonly bool UseProcessConsole;
        internal readonly bool UseFileSink;
        internal readonly bool UseThreadedPipeline;
        internal readonly bool HasFilteringOverride;
        internal readonly LogSeverity MinimumSeverity;
        internal readonly LogCategoryFilterMode CategoryFilter;
        internal readonly bool UsePersistentDataPath;
        internal readonly string FileName;
        internal readonly bool AllowCustomFilePath;
        internal readonly string CustomFilePath;
        internal readonly FileMaintenanceMode MaintenanceMode;
        internal readonly long MaxFileBytes;
        internal readonly int MaxArchiveFiles;
        internal readonly int FileFlushBatchSize;
        internal readonly int FileFlushIntervalMs;
        internal readonly bool DurableFlushOnFatal;
        internal readonly LogSourcePathMode FileSourcePathMode;
        internal readonly LoggingConfigurationAdjustment Adjustments;

        private LoggingRuntimeConfiguration(
            LogPipelineOptions pipelineOptions,
            UnityConsoleLogSinkOptions unityConsoleOptions,
            bool useUnityConsole,
            bool useProcessConsole,
            bool useFileSink,
            bool useThreadedPipeline,
            bool hasFilteringOverride,
            LogSeverity minimumSeverity,
            LogCategoryFilterMode categoryFilter,
            bool usePersistentDataPath,
            string fileName,
            bool allowCustomFilePath,
            string customFilePath,
            FileMaintenanceMode fileMaintenanceMode,
            long maxFileBytes,
            int maxArchiveFiles,
            int fileFlushBatchSize,
            int fileFlushIntervalMs,
            bool durableFlushOnFatal,
            LogSourcePathMode fileSourcePathMode,
            LoggingConfigurationAdjustment adjustments)
        {
            PipelineOptions = pipelineOptions;
            UnityConsoleOptions = unityConsoleOptions;
            UseUnityConsole = useUnityConsole;
            UseProcessConsole = useProcessConsole;
            UseFileSink = useFileSink;
            UseThreadedPipeline = useThreadedPipeline;
            HasFilteringOverride = hasFilteringOverride;
            MinimumSeverity = minimumSeverity;
            CategoryFilter = categoryFilter;
            UsePersistentDataPath = usePersistentDataPath;
            FileName = fileName;
            AllowCustomFilePath = allowCustomFilePath;
            CustomFilePath = customFilePath;
            MaintenanceMode = fileMaintenanceMode;
            MaxFileBytes = maxFileBytes;
            MaxArchiveFiles = maxArchiveFiles;
            FileFlushBatchSize = fileFlushBatchSize;
            FileFlushIntervalMs = fileFlushIntervalMs;
            DurableFlushOnFatal = durableFlushOnFatal;
            FileSourcePathMode = fileSourcePathMode;
            Adjustments = adjustments;
        }

        internal static LoggingRuntimeConfiguration Create(
            LoggingSettingsResolution resolution,
            LoggingPlatformCapabilities capabilities)
        {
            LoggingSettings settings = resolution.Settings;
            bool hasSettings = settings != null;
            LoggingConfigurationAdjustment adjustments = LoggingConfigurationAdjustment.None;

            if (hasSettings
                && settings.overflowPolicy == LogQueueOverflowPolicy.Block
                && (capabilities & LoggingPlatformCapabilities.SupportsBlockingOverflow) == 0)
            {
                adjustments |= LoggingConfigurationAdjustment.BlockingOverflowReplacedWithDropNewest;
                EmergencyLogWriter.TryWrite(
                    "Block overflow policy is unavailable on this platform and was replaced with DropNewest.");
            }

            LogPipelineOptions pipelineOptions = CreatePipelineOptions(settings, capabilities);

            bool useUnity = !hasSettings || settings.registerUnityConsoleLogSink;
            bool useConsole = hasSettings && settings.registerConsoleLogSink;
            bool useFile = hasSettings && settings.registerFileLogSink;
            if ((capabilities & LoggingPlatformCapabilities.SupportsUnityConsoleSink) == 0)
            {
                if (hasSettings && useUnity)
                {
                    adjustments |= LoggingConfigurationAdjustment.UnityConsoleSinkDisabledForPlatform;
                }

                useUnity = false;
                if (!hasSettings)
                {
                    useConsole = true;
                }
            }

            if ((capabilities & LoggingPlatformCapabilities.SupportsFileSink) == 0)
            {
                if (useFile)
                {
                    adjustments |= LoggingConfigurationAdjustment.FileSinkDisabledForPlatform;
                }

                useFile = false;
            }

            bool useThreaded = ResolveThreading(settings, hasSettings, capabilities, ref adjustments);

            UnityConsoleLogSinkOptions unityConsoleOptions = useUnity
                ? CreateUnityConsoleOptions(settings, pipelineOptions)
                : null;

            bool hasFilteringOverride = hasSettings;
            LogSeverity minimumSeverity = hasSettings ? settings.minimumSeverity : LogSeverity.Info;
            LogCategoryFilterMode categoryFilter = hasSettings
                ? settings.categoryFilter
                : LogCategoryFilterMode.All;

            return new LoggingRuntimeConfiguration(
                pipelineOptions,
                unityConsoleOptions,
                useUnity,
                useConsole,
                useFile,
                useThreaded,
                hasFilteringOverride,
                minimumSeverity,
                categoryFilter,
                !hasSettings || settings.usePersistentDataPath,
                hasSettings && settings.fileName != null ? settings.fileName : string.Empty,
                hasSettings && settings.allowCustomFilePath,
                hasSettings && settings.customFilePath != null ? settings.customFilePath : string.Empty,
                hasSettings ? settings.fileMaintenanceMode : FileMaintenanceMode.Rotate,
                hasSettings ? settings.maxFileBytes : 10L * 1024L * 1024L,
                hasSettings ? settings.maxArchiveFiles : 5,
                hasSettings ? settings.fileFlushBatchSize : 64,
                hasSettings ? settings.fileFlushIntervalMs : 1000,
                hasSettings && settings.durableFlushOnFatal,
                hasSettings ? settings.fileSourcePathMode : LogSourcePathMode.FileName,
                adjustments);
        }

        internal FileLogSinkOptions CreateFileOptions()
        {
            return FileLogSinkOptions.CreateValidated(new FileLogSinkOptions
            {
                MaintenanceMode = MaintenanceMode,
                MaxFileBytes = MaxFileBytes,
                MaxArchiveFiles = MaxArchiveFiles,
                FlushBatchSize = FileFlushBatchSize,
                FlushIntervalMs = FileFlushIntervalMs,
                DurableFlushOnFatal = DurableFlushOnFatal,
                SourcePathMode = FileSourcePathMode
            });
        }

        internal string ResolveFilePath()
        {
            if (UsePersistentDataPath)
            {
                ValidatePortableFileName(FileName);
                string root = Path.GetFullPath(Application.persistentDataPath);
                string combined = Path.GetFullPath(Path.Combine(root, FileName));
                string parent = Path.GetDirectoryName(combined);
                if (!string.Equals(
                        root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                        parent?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                        GetPathComparison()))
                {
                    throw new InvalidOperationException(
                        "Logging fileName must remain directly inside Application.persistentDataPath.");
                }

                return combined;
            }

            if (!AllowCustomFilePath || string.IsNullOrWhiteSpace(CustomFilePath))
            {
                throw new InvalidOperationException(
                    "A custom logging path requires allowCustomFilePath and a non-empty customFilePath.");
            }

            if (!Path.IsPathFullyQualified(CustomFilePath))
            {
                throw new InvalidOperationException(
                    "Logging customFilePath must be a fully-qualified absolute path.");
            }

            return Path.GetFullPath(CustomFilePath);
        }

        private static LogPipelineOptions CreatePipelineOptions(
            LoggingSettings settings,
            LoggingPlatformCapabilities capabilities)
        {
            if (settings == null)
            {
                return LogPipelineOptions.CreateValidated(null);
            }

            LogQueueOverflowPolicy overflowPolicy = settings.overflowPolicy;
            if (overflowPolicy == LogQueueOverflowPolicy.Block
                && (capabilities & LoggingPlatformCapabilities.SupportsBlockingOverflow) == 0)
            {
                overflowPolicy = LogQueueOverflowPolicy.DropNewest;
            }

            return LogPipelineOptions.CreateValidated(new LogPipelineOptions
            {
                MaxQueuedMessages = settings.maxQueuedMessages,
                MaxQueuedCharacters = settings.maxQueuedCharacters,
                MaxMessageCharacters = settings.maxMessageCharacters,
                MaxCategoryCharacters = settings.maxCategoryCharacters,
                MaxSourcePathCharacters = settings.maxSourcePathCharacters,
                MaxMemberNameCharacters = settings.maxMemberNameCharacters,
                MaxFilterCategories = settings.maxFilterCategories,
                MaxFilterCharacters = settings.maxFilterCharacters,
                ReservedCriticalMessages = settings.reservedCriticalMessages,
                ReservedCriticalCharacters = settings.reservedCriticalCharacters,
                ShutdownDrainTimeoutMs = settings.shutdownDrainTimeoutMs,
                EnqueueBlockTimeoutMs = settings.enqueueBlockTimeoutMs,
                MaintenanceIntervalMs = settings.maintenanceIntervalMs,
                SinkFailureThreshold = settings.sinkFailureThreshold,
                OverflowPolicy = overflowPolicy,
                CriticalSeverity = settings.criticalSeverity
            });
        }

        private static UnityConsoleLogSinkOptions CreateUnityConsoleOptions(
            LoggingSettings settings,
            LogPipelineOptions processingOptions)
        {
            var options = new UnityConsoleLogSinkOptions
            {
                MaximumRetainedEntryCharacters = UnityConsoleLogSinkOptions.EstimateRetainedCharacters(
                    processingOptions.MaxMessageCharacters,
                    processingOptions.MaxCategoryCharacters,
                    processingOptions.MaxSourcePathCharacters),
                ReservedCriticalMessages = processingOptions.ReservedCriticalMessages,
                ReservedCriticalCharacters = processingOptions.ReservedCriticalCharacters,
                CriticalSeverity = processingOptions.CriticalSeverity
            };

            if (settings != null)
            {
                options.MaxQueuedMessages = settings.unityConsoleMaxQueuedMessages;
                options.MaxQueuedCharacters = settings.unityConsoleMaxQueuedCharacters;
                options.OverflowPolicy = settings.unityConsoleOverflowPolicy;
            }

            return UnityConsoleLogSinkOptions.CreateValidated(options);
        }

        private static bool ResolveThreading(
            LoggingSettings settings,
            bool hasSettings,
            LoggingPlatformCapabilities capabilities,
            ref LoggingConfigurationAdjustment adjustments)
        {
            LoggingSettings.ExecutionMode mode = hasSettings
                ? settings.executionMode
                : LoggingSettings.ExecutionMode.Automatic;
            if ((capabilities & LoggingPlatformCapabilities.SupportsThreading) == 0)
            {
                if (hasSettings && mode == LoggingSettings.ExecutionMode.Threaded)
                {
                    adjustments |= LoggingConfigurationAdjustment.ThreadingDisabledForPlatform;
                }

                return false;
            }

            switch (mode)
            {
                case LoggingSettings.ExecutionMode.SingleThreaded:
                    return false;
                case LoggingSettings.ExecutionMode.Threaded:
                case LoggingSettings.ExecutionMode.Automatic:
                    return true;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(mode),
                        mode,
                        "Unknown logging execution mode.");
            }
        }

        private static void ValidatePortableFileName(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)
                || Path.IsPathRooted(fileName)
                || fileName == "."
                || fileName == ".."
                || fileName.IndexOf('/') >= 0
                || fileName.IndexOf('\\') >= 0
                || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new InvalidOperationException(
                    "Logging fileName must be a portable file name without directory segments.");
            }
        }

        private static StringComparison GetPathComparison()
        {
            return Application.platform == RuntimePlatform.WindowsPlayer
                || Application.platform == RuntimePlatform.WindowsEditor
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
        }
    }
}
