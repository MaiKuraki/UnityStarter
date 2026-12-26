using System.Threading;
using Cysharp.Threading.Tasks;

namespace CycloneGames.UIFramework.Runtime
{
    public interface IUIWindowTransitionDriver
    {
        UniTask PlayOpenAsync(UIWindow window, CancellationToken ct);
        UniTask PlayCloseAsync(UIWindow window, CancellationToken ct);
    }
}


