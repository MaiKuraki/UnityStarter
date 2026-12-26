using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace CycloneGames.UIFramework.Runtime
{
    public enum WindowStateCallbackType
    {
        OnStartOpen,
        OnFinishedOpen,
        OnStartClose,
        OnFinishedClose
    }

    public readonly struct UIWindowBindingContext
    {
        public UIWindowBindingContext(UIWindow window, IUIService uiService)
            : this(window, uiService, null, null, default)
        {
        }

        public UIWindowBindingContext(
            UIWindow window,
            IUIService uiService,
            string openerId,
            object openContext,
            CancellationToken lifetimeToken)
        {
            Window = window != null ? window : throw new ArgumentNullException(nameof(window));
            UIService = uiService ?? throw new ArgumentNullException(nameof(uiService));
            OpenerId = openerId ?? string.Empty;
            OpenContext = openContext;
            LifetimeToken = lifetimeToken;
        }

        public UIWindow Window { get; }

        public IUIService UIService { get; }

        public string OpenerId { get; }

        public object OpenContext { get; }

        public CancellationToken LifetimeToken { get; }

        public bool TryGetOpenContext<TContext>(out TContext context)
        {
            if (OpenContext is TContext typedContext)
            {
                context = typedContext;
                return true;
            }

            context = default;
            return false;
        }
    }

    public interface IUIWindowBinding : IDisposable
    {
        void OnWindowStateChanged(WindowStateCallbackType state);
    }

    public interface IAsyncUIWindowBinding : IUIWindowBinding
    {
        UniTask OnWindowStateChangedAsync(
            WindowStateCallbackType state,
            CancellationToken cancellationToken);
    }

    public interface IUIWindowBinder
    {
        IUIWindowBinding Bind(UIWindowBindingContext context);
    }
}
