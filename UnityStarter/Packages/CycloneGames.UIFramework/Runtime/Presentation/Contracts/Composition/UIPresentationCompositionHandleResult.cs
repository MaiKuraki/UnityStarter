using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.Composition
{
    public readonly struct UIPresentationCompositionHandleResult
    {
        private readonly IUIPresentationCompositionHandle handle;
        private readonly UIPresentationFailure failure;

        private UIPresentationCompositionHandleResult(
            IUIPresentationCompositionHandle handle,
            UIPresentationFailure failure)
        {
            this.handle = handle;
            this.failure = failure;
        }

        public static UIPresentationCompositionHandleResult Success(
            IUIPresentationCompositionHandle handle)
        {
            if (handle == null)
            {
                throw new ArgumentNullException(nameof(handle));
            }

            return new UIPresentationCompositionHandleResult(
                handle,
                UIPresentationFailure.None);
        }

        public static UIPresentationCompositionHandleResult Fail(
            UIPresentationFailure failure)
        {
            if (!failure.IsFailure)
            {
                throw new ArgumentException(
                    "Failure result requires a non-None failure.",
                    nameof(failure));
            }

            return new UIPresentationCompositionHandleResult(null, failure);
        }

        public bool Succeeded => !failure.IsFailure && handle != null;

        public IUIPresentationCompositionHandle Handle => handle;

        public UIPresentationFailure Failure => failure;
    }
}
