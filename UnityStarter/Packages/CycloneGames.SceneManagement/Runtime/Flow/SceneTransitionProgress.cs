using System;
using System.Threading;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Per transition bridge from the lifecycle progress sink to the presenter. The normalized progress it
    /// forwards never regresses inside one channel, because a mask or a bar that moves backwards reads as a
    /// stall; the reported state and scene ID still reach the presenter unchanged. A presenter failure is
    /// never swallowed so the flow can map it to a failure code. The channel is created once per transition,
    /// so reporting itself stays allocation free.
    /// </summary>
    internal sealed class SceneTransitionProgressChannel : ISceneTransitionProgressSink
    {
        private readonly ISceneTransitionPresenter presenter;
        private readonly int ownerThreadID;
        private float forwardedProgress;

        internal SceneTransitionProgressChannel(ISceneTransitionPresenter presenter)
        {
            this.presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
            ownerThreadID = Thread.CurrentThread.ManagedThreadId;
        }

        public void Report(in SceneTransitionProgress progress)
        {
            GuardOwnerThread();

            if (progress.NormalizedProgress >= forwardedProgress)
            {
                presenter.ReportProgress(in progress);

                // The baseline advances only after a successful forward, so a failing presenter never makes
                // the channel skip a value it has not presented yet.
                forwardedProgress = progress.NormalizedProgress;
                return;
            }

            SceneTransitionProgress clamped = new SceneTransitionProgress(
                progress.SceneID,
                progress.State,
                forwardedProgress);
            presenter.ReportProgress(in clamped);
        }

        private void GuardOwnerThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != ownerThreadID)
            {
                throw new InvalidOperationException(
                    "Transition progress must be reported on the thread that created the channel.");
            }
        }
    }
}
