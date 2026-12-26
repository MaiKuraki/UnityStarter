using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    internal sealed class URPCompositionMaterialLease
        : IUIPresentationResourceLease
    {
        private readonly Material material;
        private bool released;

        internal URPCompositionMaterialLease(
            UIPresentationKey resourceKey,
            Material material)
        {
            ResourceKey = resourceKey;
            this.material = material;
        }

        public UIPresentationKey ResourceKey { get; }

        public UnityEngine.Object Resource => released ? null : material;

        public bool IsReleased => released;

        public void Release()
        {
            released = true;
        }

        public void Dispose()
        {
            Release();
        }
    }
}
