using System.Threading;
using Cysharp.Threading.Tasks;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Transition mask, input lock and progress presentation. Every failure must propagate as an exception:
    /// a presenter that swallows a failure leaves a half transparent mask and a locked input.
    /// </summary>
    public interface ISceneTransitionPresenter
    {
        UniTask ShowAsync(string targetSceneID, CancellationToken cancellationToken);

        UniTask HideAsync(CancellationToken cancellationToken);

        UniTask RecoverAsync(SceneFailureCode failureCode, CancellationToken cancellationToken);

        void ReportProgress(in SceneTransitionProgress progress);
    }
}
