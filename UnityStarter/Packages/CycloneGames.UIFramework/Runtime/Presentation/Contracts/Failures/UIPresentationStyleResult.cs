using System;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationStyleResult
    {
        private readonly UIPresentationParameterSet parameters;
        private readonly UIPresentationFailure failure;

        private UIPresentationStyleResult(
            UIPresentationParameterSet parameters,
            UIPresentationFailure failure)
        {
            this.parameters = parameters;
            this.failure = failure;
        }

        public static UIPresentationStyleResult Success(
            UIPresentationParameterSet parameters)
        {
            return new UIPresentationStyleResult(
                parameters,
                UIPresentationFailure.None);
        }

        public static UIPresentationStyleResult Fail(
            UIPresentationFailure failure)
        {
            if (!failure.IsFailure)
            {
                throw new ArgumentException(
                    "Failure result requires a non-None failure.",
                    nameof(failure));
            }

            return new UIPresentationStyleResult(
                UIPresentationParameterSet.Empty,
                failure);
        }

        public bool Succeeded => !failure.IsFailure;

        public UIPresentationParameterSet Parameters => parameters;

        public UIPresentationFailure Failure => failure;
    }
}
