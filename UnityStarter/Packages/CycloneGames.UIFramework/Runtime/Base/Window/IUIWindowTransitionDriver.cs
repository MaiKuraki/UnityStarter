using System.Threading;
using Cysharp.Threading.Tasks;

namespace CycloneGames.UIFramework.Runtime
{
    // A driver must observe ct: stop and dispose its own tween/animation handles on cancellation and
    // leave no callbacks touching the window once the returned UniTask completes. Restoring pre-transition
    // interactable/blocksRaycasts on cancellation is not a driver duty; session cancellation/failure
    // rollback (ForceClosed, binding/lease disposal and window destruction) belongs to UIService.
    public interface IUIWindowTransitionDriver
    {
        UniTask PlayOpenAsync(UIWindow window, CancellationToken ct);
        UniTask PlayCloseAsync(UIWindow window, CancellationToken ct);
    }
}
