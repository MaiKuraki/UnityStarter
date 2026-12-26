using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.UIFramework.Presentation;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    internal sealed class StagePreviewMaterialLease : IUIPresentationResourceLease
    {
        private readonly Material material;
        private bool released;

        internal StagePreviewMaterialLease(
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
