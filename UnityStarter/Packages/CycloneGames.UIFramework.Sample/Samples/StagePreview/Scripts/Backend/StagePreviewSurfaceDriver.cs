using UnityEngine;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    internal sealed class StagePreviewSurfaceDriver : MonoBehaviour
    {
        private StagePreviewSurface surface;

        internal void Bind(StagePreviewSurface owner)
        {
            surface = owner;
        }

        private void Update()
        {
            StagePreviewSurface current = surface;
            if (current != null)
            {
                current.Advance(Time.deltaTime);
            }
        }

        private void OnDestroy()
        {
            StagePreviewSurface current = surface;
            surface = null;
            if (current != null)
            {
                current.Dispose();
            }
        }
    }
}
