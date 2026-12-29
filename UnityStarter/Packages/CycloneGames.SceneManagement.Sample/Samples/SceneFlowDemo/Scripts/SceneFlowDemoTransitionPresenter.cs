using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.Logging;
using CycloneGames.SceneManagement.Runtime;

namespace CycloneGames.SceneManagement.Samples.SceneFlowDemo
{
    /// <summary>
    /// Presenter that stands in for a loading mask. It only writes to the sample log; a project binds its
    /// loading UI, input lock and progress here.
    /// </summary>
    public sealed class SceneFlowDemoTransitionPresenter : ISceneTransitionPresenter
    {
        private static readonly LogChannel Log = SceneManagementSamplesLog.Channel;

        public UniTask ShowAsync(string targetSceneID, CancellationToken cancellationToken)
        {
            Log.Info("mask shown for " + targetSceneID);
            return UniTask.CompletedTask;
        }

        public UniTask HideAsync(CancellationToken cancellationToken)
        {
            Log.Info("mask hidden");
            return UniTask.CompletedTask;
        }

        public UniTask RecoverAsync(SceneFailureCode failureCode, CancellationToken cancellationToken)
        {
            Log.Info("mask recovered after " + failureCode);
            return UniTask.CompletedTask;
        }

        public void ReportProgress(in SceneTransitionProgress progress)
        {
            Log.Info(
                "progress " + progress.SceneID + " " + progress.State + " " + progress.NormalizedProgress);
        }
    }
}
