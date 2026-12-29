using System.Threading;
using Cysharp.Threading.Tasks;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Port for the project owned memory policy between unload and load. The package ships no policy of its
    /// own and never snapshots or caches resources.
    /// </summary>
    public interface ISceneMemoryReclaim
    {
        UniTask ExecuteAsync(CancellationToken cancellationToken);
    }
}
