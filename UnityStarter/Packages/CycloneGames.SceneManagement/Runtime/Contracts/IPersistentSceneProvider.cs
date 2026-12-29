using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Owns the persistent scene for the whole session. A streaming scene transition never unloads it, and
    /// <see cref="HasPersistentScene"/> must turn false as soon as the persistent scene is unloaded from
    /// outside so the flow can refuse to unload a streaming scene without a persistent scene.
    /// </summary>
    public interface IPersistentSceneProvider
    {
        PersistentSceneMode Mode { get; }

        bool HasPersistentScene { get; }

        Scene PersistentScene { get; }

        UniTask EnsureAsync(CancellationToken cancellationToken);

        UniTask ReplaceAsync(CancellationToken cancellationToken);

        UniTask ReleaseAsync(CancellationToken cancellationToken);
    }
}
