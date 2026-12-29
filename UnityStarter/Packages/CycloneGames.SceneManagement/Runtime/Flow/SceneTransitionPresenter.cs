using System.Threading;
using Cysharp.Threading.Tasks;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Presenter for hosts without a transition mask, including dedicated servers. It creates no UI, locks no
    /// input and completes every call immediately, so a flow driven by this presenter can never leave a half
    /// transparent mask behind. Cancellation stays the flow's responsibility: there is nothing here to
    /// interrupt.
    /// </summary>
    public sealed class NullSceneTransitionPresenter : ISceneTransitionPresenter
    {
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
        }
    }
}
