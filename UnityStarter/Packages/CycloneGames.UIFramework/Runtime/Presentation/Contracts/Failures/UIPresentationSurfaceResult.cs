using System;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationSurfaceResult
    {
        private readonly IUIPresentationSurface surface;
        private readonly UIPresentationFailure failure;

        private UIPresentationSurfaceResult(
            IUIPresentationSurface surface,
            UIPresentationFailure failure)
        {
            this.surface = surface;
            this.failure = failure;
        }

        public static UIPresentationSurfaceResult Success(
            IUIPresentationSurface surface)
        {
            if (surface == null)
            {
                throw new ArgumentNullException(nameof(surface));
            }

            return new UIPresentationSurfaceResult(
                surface,
                UIPresentationFailure.None);
        }

        public static UIPresentationSurfaceResult Fail(
            UIPresentationFailure failure)
        {
            if (!failure.IsFailure)
            {
                throw new ArgumentException(
                    "Failure result requires a non-None failure.",
                    nameof(failure));
            }

            return new UIPresentationSurfaceResult(null, failure);
        }

        public bool Succeeded => !failure.IsFailure && surface != null;

        public IUIPresentationSurface Surface => surface;

        public UIPresentationFailure Failure => failure;
    }
}
