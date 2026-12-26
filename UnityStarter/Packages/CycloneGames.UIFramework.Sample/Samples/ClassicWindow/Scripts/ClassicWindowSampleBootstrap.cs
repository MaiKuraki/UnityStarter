using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.Logging;
using CycloneGames.UIFramework.Samples;
using UnityEngine;
using CycloneGames.UIFramework.Runtime;

namespace CycloneGames.UIFramework.Samples.ClassicWindow
{
    public sealed class ClassicWindowSampleBootstrap : MonoBehaviour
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
                if (uiRoot == null)
                {
                    throw new InvalidOperationException("UIFramework sample requires a UIRoot reference.");
                }

                if (firstWindowConfiguration == null)
                {
                    throw new InvalidOperationException(
                        "UIFramework sample requires a UIWindowConfiguration reference.");
                }

                var options = new UIServiceOptions
                {
                    InitialWindowCapacity = 4,
                    MaxActiveWindows = 8,
                    MaxInstantiatesPerFrame = 1,
                };

                _uiService = new UIService(uiRoot, options: options);
                UIWindow window = await _uiService.OpenAsync(
                    firstWindowConfiguration,
                    cancellationToken: lifetimeToken);

                Log.Info(
                    window.WindowId,
                    static (windowId, builder) => builder
                        .Append("[UIFrameworkSamples] Opened window '")
                        .Append(windowId)
                        .Append("'."));
                await UniTask.WaitUntilCanceled(lifetimeToken);
            }
            catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                Log.Error(
                    exception,
                    "[UIFrameworkSamples] Startup failed.");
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
                    "[UIFrameworkSamples] Shutdown failed.");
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
