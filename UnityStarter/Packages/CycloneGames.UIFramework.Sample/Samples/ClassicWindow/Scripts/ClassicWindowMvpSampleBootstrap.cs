using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.Logging;
using CycloneGames.UIFramework.Samples;
using UnityEngine;
using CycloneGames.UIFramework.Runtime;

namespace CycloneGames.UIFramework.Samples.ClassicWindow
{
    public sealed class ClassicWindowMvpSampleBootstrap : MonoBehaviour
    {
        private static readonly LogChannel Log = UIFrameworkSamplesLog.Channel;

        [SerializeField] private UIRoot uiRoot;
        [SerializeField] private UIWindowConfiguration firstWindowConfiguration;

        private IUIService _uiService;

        private void Start()
        {
            RunAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTask RunAsync(CancellationToken lifetimeToken)
        {
            try
            {
                if (uiRoot == null || firstWindowConfiguration == null)
                {
                    throw new InvalidOperationException(
                        "MVP sample requires explicit UIRoot and UIWindowConfiguration references.");
                }

                var presenterBinder = new UIPresenterBinder(initialCapacity: 1);
                presenterBinder.Register<SampleClassicPresenter>(firstWindowConfiguration.WindowId);

                var options = new UIServiceOptions
                {
                    InitialWindowCapacity = 4,
                    MaxActiveWindows = 8,
                    MaxInstantiatesPerFrame = 1,
                };
                IUIWindowBinder[] binders = { presenterBinder };

                _uiService = new UIService(
                    uiRoot,
                    assetProvider: null,
                    options: options,
                    binders: binders);

                await _uiService.OpenAsync(
                    firstWindowConfiguration,
                    cancellationToken: lifetimeToken);
                await UniTask.WaitUntilCanceled(lifetimeToken);
            }
            catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                Log.Error(
                    exception,
                    "[UIFrameworkMvpSample] Startup failed.");
            }
            finally
            {
                await ShutdownServiceAsync();
            }
        }

        private async UniTask ShutdownServiceAsync()
        {
            IUIService service = _uiService;
            _uiService = null;
            if (service == null)
            {
                return;
            }

            try
            {
                await service.ShutdownAsync(UIShutdownMode.Immediate, CancellationToken.None);
            }
            catch (Exception exception)
            {
                Log.Error(
                    exception,
                    "[UIFrameworkMvpSample] Shutdown failed.");
            }
            finally
            {
                if (!service.IsDisposed)
                {
                    service.Dispose();
                }
            }
        }
    }
}
