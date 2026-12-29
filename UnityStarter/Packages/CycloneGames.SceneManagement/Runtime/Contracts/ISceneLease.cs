using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Ownership handle for one loaded scene. It is intentionally not disposable: the provider keeps the
    /// authoritative handle, so releasing through a wrapper would leak provider-side tracking.
    /// </summary>
    public interface ISceneLease
    {
        string SceneID { get; }

        Scene Scene { get; }

        bool IsLoaded { get; }

        UniTask UnloadAsync(CancellationToken cancellationToken);
    }
}
