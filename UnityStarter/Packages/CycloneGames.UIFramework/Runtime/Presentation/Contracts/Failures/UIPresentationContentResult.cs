using System;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationContentResult
    {
        private readonly IUIPresentationContentSession session;
        private readonly UIPresentationFailure failure;

        private UIPresentationContentResult(
            IUIPresentationContentSession session,
            UIPresentationFailure failure)
        {
            this.session = session;
            this.failure = failure;
        }

        public static UIPresentationContentResult Success(
            IUIPresentationContentSession session)
        {
            if (session == null)
            {
                throw new ArgumentNullException(nameof(session));
            }

            return new UIPresentationContentResult(
                session,
                UIPresentationFailure.None);
        }

        public static UIPresentationContentResult Fail(
            UIPresentationFailure failure)
        {
            if (!failure.IsFailure)
            {
                throw new ArgumentException(
                    "Failure result requires a non-None failure.",
                    nameof(failure));
            }

            return new UIPresentationContentResult(null, failure);
        }

        public bool Succeeded => !failure.IsFailure && session != null;

        public IUIPresentationContentSession Session => session;

        public UIPresentationFailure Failure => failure;
    }
}
