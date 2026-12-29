using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class SceneTransitionProgressChannelTests
    {
        [Test]
        public void Constructor_RejectsAMissingPresenter()
        {
            Assert.Throws<ArgumentNullException>(() => new SceneTransitionProgressChannel(null));
        }

        [Test]
        public void Report_ForwardsProgressToThePresenter()
        {
            RecordingPresenter presenter = new RecordingPresenter();
            SceneTransitionProgressChannel channel = new SceneTransitionProgressChannel(presenter);

            channel.Report(new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 0.25f));

            Assert.That(presenter.ReportCount, Is.EqualTo(1));
            Assert.That(presenter.LastProgress.SceneID, Is.EqualTo("streaming-scene"));
            Assert.That(presenter.LastProgress.State, Is.EqualTo(SceneFlowState.Commit));
            Assert.That(presenter.LastProgress.NormalizedProgress, Is.EqualTo(0.25f));
        }

        [Test]
        public void Report_KeepsTheNormalizedProgressMonotonic()
        {
            RecordingPresenter presenter = new RecordingPresenter();
            SceneTransitionProgressChannel channel = new SceneTransitionProgressChannel(presenter);

            channel.Report(new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 0.6f));
            channel.Report(new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 0.2f));
            channel.Report(new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 0.6f));

            Assert.That(presenter.ReportCount, Is.EqualTo(3));
            Assert.That(presenter.Reported[0].NormalizedProgress, Is.EqualTo(0.6f));
            Assert.That(presenter.Reported[1].NormalizedProgress, Is.EqualTo(0.6f));
            Assert.That(presenter.Reported[2].NormalizedProgress, Is.EqualTo(0.6f));
        }

        [Test]
        public void Report_KeepsTheReportedStateWhenClamping()
        {
            RecordingPresenter presenter = new RecordingPresenter();
            SceneTransitionProgressChannel channel = new SceneTransitionProgressChannel(presenter);

            channel.Report(new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 0.8f));
            channel.Report(new SceneTransitionProgress("streaming-scene", SceneFlowState.Recovering, 0.1f));

            Assert.That(presenter.ReportCount, Is.EqualTo(2));
            Assert.That(presenter.LastProgress.State, Is.EqualTo(SceneFlowState.Recovering));
            Assert.That(presenter.LastProgress.SceneID, Is.EqualTo("streaming-scene"));
            Assert.That(presenter.LastProgress.NormalizedProgress, Is.EqualTo(0.8f));
        }

        [Test]
        public void Report_KeepsTheBoundaryValues()
        {
            RecordingPresenter presenter = new RecordingPresenter();
            SceneTransitionProgressChannel channel = new SceneTransitionProgressChannel(presenter);

            channel.Report(new SceneTransitionProgress("streaming-scene", SceneFlowState.PreCommit, 0f));
            channel.Report(new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 1f));

            Assert.That(presenter.Reported[0].NormalizedProgress, Is.EqualTo(0f));
            Assert.That(presenter.Reported[1].NormalizedProgress, Is.EqualTo(1f));
        }

        [Test]
        public void Report_PropagatesAPresenterFailureAndKeepsTheBaseline()
        {
            RecordingPresenter presenter = new RecordingPresenter();
            presenter.ReportFailure = new InvalidOperationException("presenter failed");
            SceneTransitionProgressChannel channel = new SceneTransitionProgressChannel(presenter);

            Assert.Throws<InvalidOperationException>(
                () => channel.Report(new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 0.7f)));

            presenter.ReportFailure = null;
            channel.Report(new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 0.3f));

            Assert.That(presenter.ReportCount, Is.EqualTo(1));
            Assert.That(presenter.LastProgress.NormalizedProgress, Is.EqualTo(0.3f));
        }

        [Test]
        public void Report_FromAnotherThreadIsRejected()
        {
            RecordingPresenter presenter = new RecordingPresenter();
            SceneTransitionProgressChannel channel = new SceneTransitionProgressChannel(presenter);
            SceneTransitionProgress progress = new SceneTransitionProgress(
                "streaming-scene",
                SceneFlowState.Commit,
                0.5f);
            Exception captured = null;

            Thread worker = new Thread(() =>
            {
                try
                {
                    channel.Report(in progress);
                }
                catch (Exception exception)
                {
                    captured = exception;
                }
            });

            worker.Start();
            worker.Join();

            Assert.That(captured, Is.TypeOf<InvalidOperationException>());
            Assert.That(presenter.ReportCount, Is.Zero);
        }

        [Test]
        public void Reporting_AllocatesNothing()
        {
            RecordingPresenter presenter = new RecordingPresenter();
            SceneTransitionProgressChannel channel = new SceneTransitionProgressChannel(presenter);
            SceneTransitionProgress rising = new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 0.9f);
            SceneTransitionProgress regressing = new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 0.1f);

            for (int index = 0; index < 256; index++)
            {
                channel.Report(in rising);
                channel.Report(in regressing);
            }

            long allocations = AllocationProbe.Measure(() =>
            {
                for (int index = 0; index < 1024; index++)
                {
                    channel.Report(in rising);
                    channel.Report(in regressing);
                }
            });

            Assert.That(allocations, Is.Zero, "Progress reporting must stay allocation free.");
        }

        private sealed class RecordingPresenter : ISceneTransitionPresenter
        {
            private readonly SceneTransitionProgress[] reported = new SceneTransitionProgress[8];

            public int ReportCount { get; private set; }

            public Exception ReportFailure { get; set; }

            public SceneTransitionProgress LastProgress => reported[ReportCount - 1];

            public SceneTransitionProgress[] Reported => reported;

            public UniTask ShowAsync(string targetSceneID, CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }

            public UniTask HideAsync(CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }

            public UniTask RecoverAsync(SceneFailureCode failureCode, CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }

            public void ReportProgress(in SceneTransitionProgress progress)
            {
                if (ReportFailure != null)
                {
                    throw ReportFailure;
                }

                if (ReportCount < reported.Length)
                {
                    reported[ReportCount] = progress;
                }

                ReportCount++;
            }
        }
    }
}
