#if CYCLONEGAMES_HAS_LOGGING
using System;
using System.Collections.Generic;
using System.Text;

using NUnit.Framework;

using CycloneGames.Logging;
using CycloneGames.SceneManagement.Runtime;

namespace CycloneGames.SceneManagement.Integrations.Logging.Tests.Editor
{
    public sealed class LoggingSceneFlowDiagnosticsTests
    {
        private const string SceneID = "streaming-a";
        private const string Category = "CycloneGames.SceneManagement";

        [Test]
        public void Constructor_RejectsAMissingWriter()
        {
            Assert.Throws<ArgumentNullException>(() => new LoggingSceneFlowDiagnostics(null));
        }

        [Test]
        public void PortEvents_ReachTheWriterInCallOrder()
        {
            RecordingLogWriter writer = new RecordingLogWriter();
            LoggingSceneFlowDiagnostics diagnostics = new LoggingSceneFlowDiagnostics(writer);

            diagnostics.OnTransitionStarted(SceneID);
            diagnostics.OnCommitPointReached(SceneID);
            diagnostics.OnTransitionFinished(new SceneTransitionResult(
                SceneTransitionStatus.Succeeded,
                SceneFailureCode.None,
                SceneID));

            Assert.That(writer.Records, Is.EqualTo(new[]
            {
                "Info|" + Category + "|Transition started: " + SceneID,
                "Info|" + Category + "|Commit point reached: " + SceneID,
                "Info|" + Category + "|Transition finished: status=Succeeded, failureCode=None, target=" + SceneID,
            }));
            Assert.That(writer.ExceptionRecords, Is.Empty);
        }

        [Test]
        public void TransitionFinished_MapsEveryStatusToASeverity()
        {
            AssertSeverity(
                new SceneTransitionResult(SceneTransitionStatus.Succeeded, SceneFailureCode.None, SceneID),
                "Info");
            AssertSeverity(
                new SceneTransitionResult(SceneTransitionStatus.CancelledPreCommit, SceneFailureCode.None, SceneID),
                "Info");
            AssertSeverity(
                new SceneTransitionResult(SceneTransitionStatus.ConcurrentTransition, SceneFailureCode.None, SceneID),
                "Warning");
            AssertSeverity(
                new SceneTransitionResult(SceneTransitionStatus.Failed, SceneFailureCode.LeaseLoadFailed, SceneID),
                "Error");
            AssertSeverity(
                new SceneTransitionResult(SceneTransitionStatus.None, SceneFailureCode.None, SceneID),
                "Warning");
        }

        [Test]
        public void PortException_IsForwardedAsAnExceptionRecordInsteadOfBeingDropped()
        {
            RecordingLogWriter writer = new RecordingLogWriter();
            LoggingSceneFlowDiagnostics diagnostics = new LoggingSceneFlowDiagnostics(writer);
            InvalidOperationException failure = new InvalidOperationException("provider rejected the address");

            diagnostics.OnPortException(SceneID, SceneFailureCode.LeaseLoadFailed, failure);

            Assert.That(writer.Records, Is.Empty);
            Assert.That(writer.ExceptionRecords, Is.EqualTo(new[]
            {
                "Error|" + Category + "|Port exception: scene=" + SceneID + ", failureCode=LeaseLoadFailed",
            }));
            Assert.That(writer.LastException, Is.SameAs(failure));
        }

        [Test]
        public void PortException_WithoutAnExceptionIsStillReportedAndNeverThrows()
        {
            RecordingLogWriter writer = new RecordingLogWriter();
            LoggingSceneFlowDiagnostics diagnostics = new LoggingSceneFlowDiagnostics(writer);

            Assert.DoesNotThrow(() => diagnostics.OnPortException(SceneID, SceneFailureCode.PresenterShowFailed, null));

            Assert.That(writer.Records, Is.EqualTo(new[]
            {
                "Error|" + Category + "|Port exception: scene=" + SceneID + ", failureCode=PresenterShowFailed",
            }));
            Assert.That(writer.ExceptionRecords, Is.Empty);
        }

        [Test]
        public void AdmissionBelongsToTheWriterAndIsNotPreFilteredByTheAdapter()
        {
            RecordingLogWriter writer = new RecordingLogWriter { Enabled = false };
            LoggingSceneFlowDiagnostics diagnostics = new LoggingSceneFlowDiagnostics(writer);

            diagnostics.OnTransitionStarted(SceneID);
            diagnostics.OnPortException(SceneID, SceneFailureCode.LeaseLoadFailed, new InvalidOperationException());

            Assert.That(writer.Records, Is.EqualTo(new[]
            {
                "Info|" + Category + "|Transition started: " + SceneID,
            }));
            Assert.That(writer.ExceptionRecords.Count, Is.EqualTo(1));
        }

        [Test]
        public void AFailingBackendNeverFaultsThePort()
        {
            RecordingLogWriter writer = new RecordingLogWriter { ThrowOnCall = true };
            LoggingSceneFlowDiagnostics diagnostics = new LoggingSceneFlowDiagnostics(writer);

            Assert.DoesNotThrow(() =>
            {
                diagnostics.OnTransitionStarted(SceneID);
                diagnostics.OnCommitPointReached(SceneID);
                diagnostics.OnTransitionFinished(new SceneTransitionResult(
                    SceneTransitionStatus.Failed,
                    SceneFailureCode.LeaseLoadFailed,
                    SceneID));
                diagnostics.OnPortException(SceneID, SceneFailureCode.LeaseLoadFailed, new InvalidOperationException());
            });
        }

        private static void AssertSeverity(SceneTransitionResult result, string expectedSeverity)
        {
            RecordingLogWriter writer = new RecordingLogWriter();
            LoggingSceneFlowDiagnostics diagnostics = new LoggingSceneFlowDiagnostics(writer);

            diagnostics.OnTransitionFinished(in result);

            Assert.That(writer.Records.Count, Is.EqualTo(1));
            Assert.That(writer.Records[0], Does.StartWith(expectedSeverity + "|" + Category + "|"));
        }

        private sealed class RecordingLogWriter : ILogWriter
        {
            internal readonly List<string> Records = new List<string>();
            internal readonly List<string> ExceptionRecords = new List<string>();

            internal bool Enabled { get; set; } = true;

            internal bool ThrowOnCall { get; set; }

            internal Exception LastException { get; private set; }

            public bool IsEnabled(LogSeverity severity, string category)
            {
                Guard();
                return Enabled;
            }

            public void Write(
                LogSeverity severity,
                string category,
                string message,
                string filePath = "",
                int lineNumber = 0,
                string memberName = "")
            {
                Guard();
                Records.Add(severity + "|" + category + "|" + message);
            }

            public void Write(
                LogSeverity severity,
                string category,
                Action<StringBuilder> messageBuilder,
                string filePath = "",
                int lineNumber = 0,
                string memberName = "")
            {
                Guard();
                Records.Add(severity + "|" + category + "|builder");
            }

            public void Write<TState>(
                LogSeverity severity,
                string category,
                TState state,
                Action<TState, StringBuilder> messageBuilder,
                string filePath = "",
                int lineNumber = 0,
                string memberName = "")
            {
                Guard();
                Records.Add(severity + "|" + category + "|builder");
            }

            public void WriteException(
                LogSeverity severity,
                string category,
                Exception exception,
                string message = null,
                string filePath = "",
                int lineNumber = 0,
                string memberName = "")
            {
                Guard();
                LastException = exception;
                ExceptionRecords.Add(severity + "|" + category + "|" + message);
            }

            private void Guard()
            {
                if (ThrowOnCall)
                {
                    throw new InvalidOperationException("backend failure");
                }
            }
        }
    }
}
#endif
