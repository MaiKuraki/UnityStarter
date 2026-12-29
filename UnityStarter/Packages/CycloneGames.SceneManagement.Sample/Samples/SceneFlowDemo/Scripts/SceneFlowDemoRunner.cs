using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.Logging;
using CycloneGames.SceneManagement.Runtime;
using CycloneGames.Logging.Unity;
using UnityEngine;

namespace CycloneGames.SceneManagement.Samples.SceneFlowDemo
{
    /// <summary>
    /// Entry point of the demo. Open the demo scene and enter Play mode: it ensures a persistent scene, switches
    /// between two streaming scenes, shows a pre-commit cancellation and a rejected transition, and writes every
    /// step to the sample log.
    /// </summary>
    public sealed class SceneFlowDemoRunner : MonoBehaviour
    {
        private static readonly LogChannel Log = SceneManagementSamplesLog.Channel;

        [SerializeField] private string titleSceneID = "demo-title";
        [SerializeField] private string gameplaySceneID = "demo-gameplay";
        [SerializeField] private string gameplaySubSceneID = "demo-gameplay-lighting";
        [SerializeField] private string unregisteredSceneID = "demo-unregistered";

        private void Start()
        {
            RunAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTask RunAsync(CancellationToken cancellationToken)
        {
            EnsureLogBackend();

            var options = new SceneFlowOptions(PersistentSceneMode.RuntimeEmpty, null);
            var leaseProvider = new SceneFlowDemoSceneLeaseProvider();
            var registry = new SceneLifecycleRegistry();
            var presenter = new SceneFlowDemoTransitionPresenter();
            var memoryReclaim = new NullSceneMemoryReclaim();
            var diagnostics = new NullSceneFlowDiagnostics();
            var rootHost = new SceneRootHost();
            var persistentSceneProvider = new PersistentSceneProvider(
                options,
                leaseProvider,
                rootHost,
                diagnostics);

            Register(registry, titleSceneID, new SceneFlowDemoSceneLifecycle(titleSceneID));
            Register(
                registry,
                gameplaySceneID,
                new SceneFlowDemoSceneLifecycle(gameplaySceneID, leaseProvider, gameplaySubSceneID));

            var flow = new SceneFlow(
                leaseProvider,
                persistentSceneProvider,
                registry,
                presenter,
                memoryReclaim,
                diagnostics,
                options);

            await persistentSceneProvider.EnsureAsync(cancellationToken);
            Log.Info("persistent scene ready");

            Report("title", await flow.SwitchToAsync(titleSceneID, cancellationToken));
            Report("gameplay", await flow.SwitchToAsync(gameplaySceneID, cancellationToken));
            Report("back to title", await flow.SwitchToAsync(titleSceneID, cancellationToken));

            using (var cancelled = new CancellationTokenSource())
            {
                cancelled.Cancel();
                Report("cancelled before commit", await flow.SwitchToAsync(titleSceneID, cancelled.Token));
            }

            Report("unregistered target", await flow.SwitchToAsync(unregisteredSceneID, cancellationToken));

            // The persistent scene and the current streaming scene stay loaded until play mode ends: the flow
            // always holds one streaming scene after the first switch, and releasing the persistent scene is a
            // shutdown step that belongs after the streaming scene is gone.
            Log.Info("demo finished");
        }

        private static void EnsureLogBackend()
        {
            if (!LogRuntime.HasWriter)
            {
                LoggingBootstrap.Initialize();
            }
        }

        private static void Register(ISceneLifecycleRegistry registry, string sceneID, ISceneLifecycle lifecycle)
        {
            if (!registry.Register(sceneID, lifecycle))
            {
                Log.Warning("scene ID is already registered: " + sceneID);
            }
        }

        private static void Report(string step, in SceneTransitionResult result)
        {
            Log.Info(step + " result: " + result.Status + " " + result.FailureCode);
        }
    }
}
