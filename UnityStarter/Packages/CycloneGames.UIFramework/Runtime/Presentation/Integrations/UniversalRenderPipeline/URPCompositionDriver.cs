using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    internal sealed class URPCompositionDriver : MonoBehaviour
    {
        private URPCompositionHandle handle;

        internal void Bind(URPCompositionHandle owner)
        {
            handle = owner;
        }

        private void Update()
        {
            if (handle != null)
            {
                handle.Tick();
            }
        }

        private void OnDestroy()
        {
            handle = null;
        }
    }
}
