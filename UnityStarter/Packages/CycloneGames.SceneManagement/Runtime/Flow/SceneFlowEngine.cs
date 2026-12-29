using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// The two engine surfaces a transition cannot express through a project port: making a scene active and
    /// waiting for one rendered frame. This is the single engine seam allowed under Runtime/Flow; it exists so
    /// the flow stays drivable where the editor cannot activate a scene or pump the player loop, while the
    /// default implementation keeps the scene API shim as the only place that touches the engine.
    /// </summary>
    internal interface ISceneFlowEngine
    {
        void Activate(Scene scene);

        UniTask WaitForRenderedFrameAsync(CancellationToken cancellationToken);
    }

    internal sealed class UnitySceneFlowEngine : ISceneFlowEngine
    {
        public void Activate(Scene scene)
        {
            SceneActiveScenePolicy.Activate(scene);
        }

        public UniTask WaitForRenderedFrameAsync(CancellationToken cancellationToken)
        {
            return UnitySceneApiCompat.WaitForRenderedFrameAsync(cancellationToken);
        }
    }
}
