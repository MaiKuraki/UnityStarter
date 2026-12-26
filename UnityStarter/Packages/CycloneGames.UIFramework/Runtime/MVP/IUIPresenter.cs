using System;

namespace CycloneGames.UIFramework.Runtime
{
    public interface IUIPresenter : IDisposable
    {
        void SetView(UIWindow view);

        void SetUIService(IUIService uiService);

        void OnViewOpening();

        void OnViewOpened();

        void OnViewClosing();

        void OnViewClosed();
    }
}
