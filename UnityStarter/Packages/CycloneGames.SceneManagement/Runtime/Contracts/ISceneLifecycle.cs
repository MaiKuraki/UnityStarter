using System.Threading;
using Cysharp.Threading.Tasks;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Four-phase streaming scene lifecycle. OnExitAsync must release everything the streaming scene
    /// acquired, including its SubScene leases, before the flow unloads the streaming scene lease;
    /// OnFinalizeAsync runs after unload and must stay idempotent because the fallback path calls it for a
    /// partially initialized streaming scene.
    /// </summary>
    public interface ISceneLifecycle
    {
        UniTask OnInitializeAsync(
            ISceneLease lease,
            ISceneTransitionProgressSink progress,
            CancellationToken cancellationToken);

        UniTask OnEnterAsync(ISceneLease lease, CancellationToken cancellationToken);

        UniTask OnExitAsync(ISceneLease lease, CancellationToken cancellationToken);

        UniTask OnFinalizeAsync(ISceneLease lease, CancellationToken cancellationToken);
    }
}
