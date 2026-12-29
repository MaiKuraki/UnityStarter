#if CYCLONEGAMES_HAS_LOGGING
using System;

using CycloneGames.Logging;
using CycloneGames.SceneManagement.Runtime;

namespace CycloneGames.SceneManagement.Integrations.Logging
{
    /// <summary>
    /// Diagnostics port over an explicitly supplied logging writer. The adapter observes only: it holds no flow
    /// state and never drops a record, because admission belongs to the writer and the writer guard contains
    /// every failure a backend may raise, so a diagnostics call can neither change a transition nor fault a
    /// fallback path. A port exception is forwarded as an exception record instead of being reduced to a message.
    /// </summary>
    public sealed class LoggingSceneFlowDiagnostics : ISceneFlowDiagnostics
    {
        private const string Category = "CycloneGames.SceneManagement";

        private readonly ILogWriter writer;

        public LoggingSceneFlowDiagnostics(ILogWriter logWriter)
        {
            writer = logWriter ?? throw new ArgumentNullException(nameof(logWriter));
        }

        public void OnTransitionStarted(string targetSceneID)
        {
            LogWriterGuard.TryWrite(writer, LogSeverity.Info, Category, "Transition started: " + targetSceneID);
        }

        public void OnCommitPointReached(string targetSceneID)
        {
            LogWriterGuard.TryWrite(writer, LogSeverity.Info, Category, "Commit point reached: " + targetSceneID);
        }

        public void OnTransitionFinished(in SceneTransitionResult result)
        {
            LogWriterGuard.TryWrite(
                writer,
                ResolveSeverity(result.Status),
                Category,
                "Transition finished: status=" + result.Status
                    + ", failureCode=" + result.FailureCode
                    + ", target=" + result.TargetSceneID);
        }

        public void OnPortException(string sceneID, SceneFailureCode failureCode, Exception exception)
        {
            string message = "Port exception: scene=" + sceneID + ", failureCode=" + failureCode;

            // The exception overload rejects a null exception while this port must never fault a fallback path,
            // so a missing exception is still reported as a plain record.
            if (exception == null)
            {
                LogWriterGuard.TryWrite(writer, LogSeverity.Error, Category, message);
                return;
            }

            LogWriterGuard.TryWriteException(writer, LogSeverity.Error, Category, exception, message);
        }

        private static LogSeverity ResolveSeverity(SceneTransitionStatus status)
        {
            switch (status)
            {
                case SceneTransitionStatus.Succeeded:
                case SceneTransitionStatus.CancelledPreCommit:
                    return LogSeverity.Info;
                case SceneTransitionStatus.ConcurrentTransition:
                    return LogSeverity.Warning;
                case SceneTransitionStatus.Failed:
                    return LogSeverity.Error;
                default:
                    return LogSeverity.Warning;
            }
        }
    }
}
#endif
