using System.Threading;
using Cysharp.Threading.Tasks;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Loads streaming scene and SubScene leases. Loading is additive by contract and the flow owns Active
    /// Scene switching. The returned lease must already be activated on the provider side: a provider that
    /// gates activation during the load has to finish that gate before returning, because the flow makes the
    /// returned scene active right after the load and a scene that is still suspended fails with
    /// <see cref="SceneFailureCode.ActiveSceneSwitchFailed"/>. Failures are raised as exceptions and are never
    /// reported as a null lease.
    /// </summary>
    public interface ISceneLeaseProvider
    {
        UniTask<ISceneLease> LoadAsync(SceneLoadRequest request, CancellationToken cancellationToken);
    }
}
