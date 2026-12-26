using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace CycloneGames.UIFramework.Runtime
{
    public abstract class UIPresenter<TView> : IUIPresenter where TView : class
    {
        private TView _view;
        private UIWindow _window;
        private IUIService _uiService;

        protected TView View => _view;

        protected IUINavigationService NavigationService => _uiService?.NavigationService;

        void IUIPresenter.SetView(UIWindow view)
        {
            if (view == null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            if (!(view is TView typedView))
            {
                throw new InvalidOperationException(
                    $"View type mismatch. Presenter expects {typeof(TView).Name}, but received {view.GetType().Name}.");
            }

            _window = view;
            _view = typedView;

            try
            {
                OnViewBound();
            }
            catch
            {
                _view = null;
                _window = null;
                throw;
            }
        }

        void IUIPresenter.SetUIService(IUIService uiService)
        {
            _uiService = uiService ?? throw new ArgumentNullException(nameof(uiService));
        }

        protected virtual void OnViewBound()
        {
        }

        public virtual void OnViewOpening()
        {
        }

        public virtual void OnViewOpened()
        {
        }

        public virtual void OnViewClosing()
        {
        }

        public virtual void OnViewClosed()
        {
        }

        public virtual void Dispose()
        {
            _view = null;
            _window = null;
            _uiService = null;
        }

        protected UniTask<UIWindow> NavigateToAsync(
            string targetWindow,
            object context = null,
            CancellationToken cancellationToken = default)
        {
            if (_uiService == null)
            {
                throw new InvalidOperationException("IUIService is not bound.");
            }

            return _uiService.OpenAsync(
                targetWindow,
                new UIOpenOptions(_window?.WindowId, context),
                cancellationToken);
        }

        protected async UniTask NavigateBackAsync(
            ChildClosePolicy policy = ChildClosePolicy.Reparent,
            CancellationToken cancellationToken = default)
        {
            if (_uiService == null)
            {
                throw new InvalidOperationException("IUIService is not bound.");
            }

            string currentWindow = _window?.WindowId;
            if (string.IsNullOrEmpty(currentWindow))
            {
                return;
            }

            await _uiService.CloseAsync(currentWindow, policy, cancellationToken);
        }
    }
}
