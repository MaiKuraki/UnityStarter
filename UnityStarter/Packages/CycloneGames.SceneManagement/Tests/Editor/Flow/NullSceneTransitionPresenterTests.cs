using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class NullSceneTransitionPresenterTests
    {
        [Test]
        public void ShowHideAndRecover_CompleteImmediately()
        {
            ISceneTransitionPresenter presenter = new NullSceneTransitionPresenter();

            UniTask show = presenter.ShowAsync("streaming-scene", CancellationToken.None);
            UniTask hide = presenter.HideAsync(CancellationToken.None);
            UniTask recover = presenter.RecoverAsync(SceneFailureCode.LeaseLoadFailed, CancellationToken.None);

            Assert.That(show.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(hide.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(recover.Status, Is.EqualTo(UniTaskStatus.Succeeded));
        }

        [Test]
        public void ShowHideAndRecover_StayCompletedWithACancelledToken()
        {
            ISceneTransitionPresenter presenter = new NullSceneTransitionPresenter();
            CancellationToken cancelled = new CancellationToken(true);

            Assert.That(
                presenter.ShowAsync("streaming-scene", cancelled).Status,
                Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(presenter.HideAsync(cancelled).Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(
                presenter.RecoverAsync(SceneFailureCode.PresenterShowFailed, cancelled).Status,
                Is.EqualTo(UniTaskStatus.Succeeded));
        }

        [Test]
        public void ReportProgress_AcceptsEveryState()
        {
            ISceneTransitionPresenter presenter = new NullSceneTransitionPresenter();

            Assert.DoesNotThrow(() => presenter.ReportProgress(
                new SceneTransitionProgress("streaming-scene", SceneFlowState.PreCommit, 0f)));
            Assert.DoesNotThrow(() => presenter.ReportProgress(
                new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 1f)));
            Assert.DoesNotThrow(() => presenter.ReportProgress(
                new SceneTransitionProgress("streaming-scene", SceneFlowState.Recovering, 0.5f)));
        }

        [Test]
        public void Presenter_AllocatesNothing()
        {
            ISceneTransitionPresenter presenter = new NullSceneTransitionPresenter();
            SceneTransitionProgress progress = new SceneTransitionProgress(
                "streaming-scene",
                SceneFlowState.Commit,
                0.5f);

            for (int index = 0; index < 256; index++)
            {
                presenter.ShowAsync("streaming-scene", CancellationToken.None);
                presenter.HideAsync(CancellationToken.None);
                presenter.RecoverAsync(SceneFailureCode.None, CancellationToken.None);
                presenter.ReportProgress(in progress);
            }

            long allocations = AllocationProbe.Measure(() =>
            {
                for (int index = 0; index < 1024; index++)
                {
                    presenter.ShowAsync("streaming-scene", CancellationToken.None);
                    presenter.HideAsync(CancellationToken.None);
                    presenter.RecoverAsync(SceneFailureCode.None, CancellationToken.None);
                    presenter.ReportProgress(in progress);
                }
            });

            Assert.That(allocations, Is.Zero, "The no-op presenter must stay allocation free.");
        }
    }
}
