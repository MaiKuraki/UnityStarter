using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationFailureReport
    {
        public UIPresentationFailureReport(
            string windowId,
            string profileId,
            UIPresentationKey backendKey,
            string slotId,
            string exceptionType,
            UIPresentationFailure failure)
        {
            WindowId = windowId ?? string.Empty;
            ProfileId = profileId ?? string.Empty;
            BackendKey = backendKey;
            SlotId = slotId ?? string.Empty;
            ExceptionType = exceptionType ?? string.Empty;
            Failure = failure;
        }

        public string WindowId { get; }

        public string ProfileId { get; }

        public UIPresentationKey BackendKey { get; }

        public string SlotId { get; }

        public string ExceptionType { get; }

        public UIPresentationFailure Failure { get; }
    }
}
