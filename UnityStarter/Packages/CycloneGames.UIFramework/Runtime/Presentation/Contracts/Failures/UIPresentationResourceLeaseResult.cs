using System;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationResourceLeaseResult
    {
        private readonly IUIPresentationResourceLease lease;
        private readonly UIPresentationFailure failure;

        private UIPresentationResourceLeaseResult(
            IUIPresentationResourceLease lease,
            UIPresentationFailure failure)
        {
            this.lease = lease;
            this.failure = failure;
        }

        public static UIPresentationResourceLeaseResult Success(
            IUIPresentationResourceLease lease)
        {
            if (lease == null)
            {
                throw new ArgumentNullException(nameof(lease));
            }

            return new UIPresentationResourceLeaseResult(
                lease,
                UIPresentationFailure.None);
        }

        public static UIPresentationResourceLeaseResult Fail(
            UIPresentationFailure failure)
        {
            if (!failure.IsFailure)
            {
                throw new ArgumentException(
                    "Failure result requires a non-None failure.",
                    nameof(failure));
            }

            return new UIPresentationResourceLeaseResult(null, failure);
        }

        public bool Succeeded => !failure.IsFailure && lease != null;

        public IUIPresentationResourceLease Lease => lease;

        public UIPresentationFailure Failure => failure;
    }
}
