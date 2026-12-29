using System.Threading;
using Cysharp.Threading.Tasks;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Memory policy for hosts that do not reclaim between streaming scenes, including dedicated servers. It
    /// completes immediately and never unloads unused assets and never forces a collection, so the transition
    /// carries no hidden allocation or stall.
    /// </summary>
    public sealed class NullSceneMemoryReclaim : ISceneMemoryReclaim
    {
        public UniTask ExecuteAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }
    }
}
