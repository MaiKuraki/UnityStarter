using System;
using System.Threading;
using CycloneGames.Logging;
using CycloneGames.Logging.Pipeline;
using UnityEngine;

namespace CycloneGames.Logging.Unity
{
#if UNITY_6000_7_OR_NEWER
    [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class LoggingBootstrap
    {
        private enum LifecycleState : byte
        {
            Stopped = 0,
            Running = 1,
            ShutdownIncomplete = 2
        }

        private static readonly object LifecycleLock = new object();
        private static LogPipeline _ownedPipeline;
        private static LogPipeline _installedProcessWriter;
        private static int _lifecycleState;
#if UNITY_INCLUDE_TESTS
        internal static Action BeforeProcessWriterInstallTestHook;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeAutomatically()
        {
            try
            {
                LoggingInitializationResult result = Initialize();
                if (result.Status == LoggingInitializationStatus.ShutdownFailed)
                {
                    const string Message = "Automatic bootstrap is blocked because the previously owned pipeline did not finish shutting down.";
                    EmergencyLogWriter.TryWrite(Message);
                }
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                string failureType = exception.GetType().Name;
                EmergencyLogWriter.TryWrite("Automatic logging initialization failed. " + failureType);
            }
        }

        /// <summary>
        /// Initializes using the configured provider, Player build override, Resources asset, or
        /// package defaults. Must run on Unity's main thread.
        /// </summary>
        public static LoggingInitializationResult Initialize()
        {
            return InitializeWithSettings(null);
        }

        /// <summary>
        /// Initializes with explicit settings that take precedence over provider and Resources lookup.
        /// Must run on Unity's main thread.
        /// </summary>
        public static LoggingInitializationResult Initialize(LoggingSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return InitializeWithSettings(settings);
        }

        private static LoggingInitializationResult InitializeWithSettings(LoggingSettings settings)
        {
            LoggingRuntimeHost.EnsureMainThreadAccess();
            lock (LifecycleLock)
            {
                LifecycleState state = (LifecycleState)Volatile.Read(ref _lifecycleState);
                if (state == LifecycleState.ShutdownIncomplete)
                {
                    LogPipeline installed = Volatile.Read(ref _installedProcessWriter);
                    return new LoggingInitializationResult(
                        LoggingInitializationStatus.ShutdownFailed,
                        installed != null && ReferenceEquals(LogRuntime.Writer, installed));
                }

                if (state == LifecycleState.Running)
                {
                    LogPipeline installed = Volatile.Read(ref _installedProcessWriter);
                    return new LoggingInitializationResult(
                        LoggingInitializationStatus.AlreadyInitialized,
                        installed != null && ReferenceEquals(LogRuntime.Writer, installed));
                }

                if (LogRuntime.HasWriter)
                {
                    return new LoggingInitializationResult(
                        LoggingInitializationStatus.ExistingProcessWriterNotOwned,
                        false);
                }

                return InitializeCore(ResolveSettings(settings));
            }
        }

        /// <summary>
        /// Drains and shuts down the current pipeline, then initializes from the configured sources.
        /// </summary>
        public static LoggingReinitializationResult Reinitialize()
        {
            return ReinitializeWithSettings(null, LogFlushMode.Buffered);
        }

        /// <summary>
        /// Drains and shuts down the current pipeline, then initializes from the configured sources.
        /// </summary>
        public static LoggingReinitializationResult Reinitialize(LogFlushMode flushMode)
        {
            return ReinitializeWithSettings(null, flushMode);
        }

        /// <summary>
        /// Drains and shuts down the current pipeline, then initializes with explicit settings.
        /// </summary>
        public static LoggingReinitializationResult Reinitialize(
            LoggingSettings settings,
            LogFlushMode flushMode = LogFlushMode.Buffered)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return ReinitializeWithSettings(settings, flushMode);
        }

        private static LoggingReinitializationResult ReinitializeWithSettings(
            LoggingSettings settings,
            LogFlushMode flushMode)
        {
            LoggingRuntimeHost.EnsureMainThreadAccess();
            lock (LifecycleLock)
            {
                LogPipelineShutdownResult shutdown = ShutdownCore(flushMode);
                if (!shutdown.IsComplete && shutdown.Status != LogPipelineShutdownStatus.NotStarted)
                {
                    return new LoggingReinitializationResult(
                        shutdown,
                        new LoggingInitializationResult(LoggingInitializationStatus.ShutdownFailed, false));
                }

                if (LogRuntime.HasWriter)
                {
                    return new LoggingReinitializationResult(
                        shutdown,
                        new LoggingInitializationResult(
                            LoggingInitializationStatus.ExistingProcessWriterNotOwned,
                            false));
                }

                LoggingInitializationResult initialization = InitializeCore(ResolveSettings(settings));
                return new LoggingReinitializationResult(shutdown, initialization);
            }
        }

        /// <summary>
        /// Removes the owned process writer, drains the owned pipeline, and releases its sinks.
        /// </summary>
        public static LogPipelineShutdownResult Shutdown()
        {
            return Shutdown(LogFlushMode.Buffered);
        }

        /// <summary>
        /// Removes the owned process writer, drains the owned pipeline, and releases its sinks.
        /// </summary>
        public static LogPipelineShutdownResult Shutdown(LogFlushMode flushMode)
        {
            LoggingRuntimeHost.EnsureMainThreadAccess();
            lock (LifecycleLock)
            {
                return ShutdownCore(flushMode);
            }
        }

        internal static void ResetForSubsystemRegistration()
        {
            lock (LifecycleLock)
            {
                ResetProcessWriter();
                Volatile.Write(ref _ownedPipeline, null);
                Volatile.Write(ref _lifecycleState, (int)LifecycleState.Stopped);
#if UNITY_INCLUDE_TESTS
                BeforeProcessWriterInstallTestHook = null;
#endif
            }
        }

        private static LoggingSettingsResolution ResolveSettings(LoggingSettings settings)
        {
            return settings == null
                ? LoggingSettingsResolver.Resolve()
                : LoggingSettingsResolver.Resolve(settings);
        }

        private static LoggingInitializationResult InitializeCore(LoggingSettingsResolution resolution)
        {
            try
            {
                return InitializeCoreTransactional(resolution);
            }
            catch
            {
                try
                {
                    LogPipelineShutdownResult rollback = ShutdownCore(LogFlushMode.Buffered);
                    if (!rollback.IsComplete && rollback.Status != LogPipelineShutdownStatus.NotStarted)
                    {
                        EmergencyLogWriter.TryWrite(
                            "Logging initialization rollback did not complete. Ownership was retained for an explicit shutdown retry.");
                    }
                }
                catch (Exception rollbackException) when (!(rollbackException is OutOfMemoryException))
                {
                    EmergencyLogWriter.TryWrite(
                        "Logging initialization rollback failed. Ownership was retained for an explicit shutdown retry. "
                        + rollbackException.GetType().Name);
                }

                throw;
            }
        }

        private static LoggingInitializationResult InitializeCoreTransactional(
            LoggingSettingsResolution resolution)
        {
            LoggingRuntimeConfiguration configuration = LoggingRuntimeConfiguration.Create(
                resolution,
                LoggingPlatformPolicy.Current);

            if (!configuration.UseUnityConsole
                && !configuration.UseProcessConsole
                && !configuration.UseFileSink)
            {
                return new LoggingInitializationResult(
                    LoggingInitializationStatus.NoSinksConfigured,
                    false,
                    resolution,
                    configuration.Adjustments);
            }

            LogPipeline pipeline = configuration.UseThreadedPipeline
                ? LogPipelineFactory.CreateThreaded(configuration.PipelineOptions)
                : LogPipelineFactory.CreateSingleThreaded(configuration.PipelineOptions);
            Volatile.Write(ref _ownedPipeline, pipeline);
            bool registeredAny = false;
            if (configuration.UseUnityConsole)
            {
                registeredAny |= RegisterConfiguredSink(
                    pipeline,
                    new UnityConsoleLogSink(configuration.UnityConsoleOptions));
            }

            if (configuration.UseProcessConsole)
            {
                registeredAny |= RegisterConfiguredSink(pipeline, new ConsoleLogSink());
            }

            if (configuration.UseFileSink && FileLogSink.IsSupported)
            {
                try
                {
                    string filePath = configuration.ResolveFilePath();
                    FileLogSinkOptions fileOptions = configuration.CreateFileOptions();
                    var fileSink = new FileLogSink(filePath, fileOptions);
                    registeredAny |= RegisterConfiguredSink(pipeline, fileSink);
                }
                catch (Exception exception) when (!(exception is OutOfMemoryException))
                {
                    string failureType = exception.GetType().Name;
                    EmergencyLogWriter.TryWrite(
                        "File sink initialization failed; available Unity or console sinks remain active. "
                        + failureType);
                }
            }

            if (!registeredAny)
            {
                LogPipelineShutdownResult emptyShutdown = pipeline.Shutdown(LogFlushMode.Buffered);
                if (emptyShutdown.IsComplete)
                {
                    Volatile.Write(ref _ownedPipeline, null);
                    LoggingRuntimeHost.ResetAfterOwnedShutdown();
                    return new LoggingInitializationResult(
                        LoggingInitializationStatus.NoSinksConfigured,
                        false,
                        resolution,
                        configuration.Adjustments);
                }

                Volatile.Write(ref _lifecycleState, (int)LifecycleState.ShutdownIncomplete);
                return new LoggingInitializationResult(
                    LoggingInitializationStatus.ShutdownFailed,
                    false,
                    resolution,
                    configuration.Adjustments);
            }

            if (configuration.HasFilteringOverride)
            {
                pipeline.MinimumSeverity = configuration.MinimumSeverity;
                pipeline.CategoryFilter = configuration.CategoryFilter;
            }

            LoggingRuntimeHost.EnsureBootstrapInstance();
#if UNITY_INCLUDE_TESTS
            BeforeProcessWriterInstallTestHook?.Invoke();
#endif
            if (LogRuntime.TryInstallWriter(pipeline)
                || ReferenceEquals(LogRuntime.Writer, pipeline))
            {
                Volatile.Write(ref _installedProcessWriter, pipeline);
                Volatile.Write(ref _lifecycleState, (int)LifecycleState.Running);
                return new LoggingInitializationResult(
                    LoggingInitializationStatus.Initialized,
                    true,
                    resolution,
                    configuration.Adjustments);
            }

            LogPipelineShutdownResult rollback = ShutdownCore(LogFlushMode.Buffered);
            if (!rollback.IsComplete && rollback.Status != LogPipelineShutdownStatus.NotStarted)
            {
                EmergencyLogWriter.TryWrite(
                    "Logging initialization lost the process-writer race and rollback did not complete. Ownership was retained for an explicit shutdown retry.");
                return new LoggingInitializationResult(
                    LoggingInitializationStatus.ShutdownFailed,
                    false,
                    resolution,
                    configuration.Adjustments);
            }

            return new LoggingInitializationResult(
                LoggingInitializationStatus.ExistingProcessWriterNotOwned,
                false,
                resolution,
                configuration.Adjustments);
        }

        private static bool RegisterConfiguredSink(LogPipeline pipeline, ILogSink sink)
        {
            LogSinkRegistrationResult result = pipeline.RegisterSink(
                sink,
                LogSinkRegistrationMode.UniqueExactType);
            if (result.IsRegistered)
            {
                return true;
            }

            if (result.CallerRetainsOwnership)
            {
                try
                {
                    sink.Dispose();
                }
                catch (OutOfMemoryException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    EmergencyLogWriter.TryWrite(
                        "A rejected configured log sink could not be disposed. "
                        + exception.GetType().Name);
                }
            }

            return false;
        }

        private static LogPipelineShutdownResult ShutdownCore(LogFlushMode flushMode)
        {
            LogPipeline owned = Volatile.Read(ref _ownedPipeline);
            LogPipeline installed = Volatile.Read(ref _installedProcessWriter);
            ResetProcessWriter();
            LogPipelineShutdownResult result;
            if (owned == null)
            {
                result = new LogPipelineShutdownResult(LogPipelineShutdownStatus.NotStarted, 0, true);
            }
            else
            {
                result = owned.Shutdown(flushMode);
            }

            if (result.IsComplete || result.Status == LogPipelineShutdownStatus.NotStarted)
            {
                if (owned != null && result.IsComplete)
                {
                    LoggingRuntimeHost.ResetAfterOwnedShutdown();
                }

                Volatile.Write(ref _ownedPipeline, null);
                Volatile.Write(ref _lifecycleState, (int)LifecycleState.Stopped);
                return result;
            }

            if (installed != null
                && (LogRuntime.TryInstallWriter(installed)
                    || ReferenceEquals(LogRuntime.Writer, installed)))
            {
                Volatile.Write(ref _installedProcessWriter, installed);
            }

            Volatile.Write(ref _lifecycleState, (int)LifecycleState.ShutdownIncomplete);

            return result;
        }

        internal static bool TryGetOwnedPipeline(out LogPipeline pipeline)
        {
            pipeline = Volatile.Read(ref _ownedPipeline);
            return pipeline != null
                && (LifecycleState)Volatile.Read(ref _lifecycleState) == LifecycleState.Running;
        }

        private static void ResetProcessWriter()
        {
            LogPipeline installed = Interlocked.Exchange(ref _installedProcessWriter, null);
            if (installed != null)
            {
                LogRuntime.TryResetWriter(installed);
            }
        }
    }
}
