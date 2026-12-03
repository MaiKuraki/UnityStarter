namespace Build.Pipeline.Integrations.YooAsset3.Publication
{
    /// <summary>
    /// Durable transaction identity. These values are persisted and must remain stable for recovery.
    /// </summary>
    internal static class PublicationProtocol
    {
        internal const string PublicationIdPrefix = "asset-content:yooasset:";
        internal const string StateRootRelativePath = ".buildpipeline/transactions/yooasset3";
        internal const string JournalDocumentType = "yooasset-publication-transaction";
        internal const string ActiveJournalFileName = "active.json";
        internal const string StagePrefix = ".yoo-stage-";
        internal const string BackupPrefix = ".yoo-backup-";

        internal const string PreparedPhase = "Prepared";
        internal const string CommittingPhase = "Committing";
        internal const string RollingBackPhase = "RollingBack";
        internal const string RollbackRefreshPendingPhase = "RollbackRefreshPending";
        internal const string ActivationRefreshPendingPhase = "ActivationRefreshPending";
        internal const string DownstreamActivePhase = "DownstreamActive";
        internal const string SourceQualificationSuspendingPhase = "SourceQualificationSuspending";
        internal const string SourceQualificationSuspendedPhase = "SourceQualificationSuspended";
        internal const string SourceQualificationResumingPhase = "SourceQualificationResuming";
        internal const string AwaitingDecisionPhase = "AwaitingDecision";
        internal const string RefreshPendingPhase = "RefreshPending";
        internal const string CommittedPhase = "Committed";

        internal const string PreparedState = "Prepared";
        internal const string BackupPendingState = "BackupPending";
        internal const string BackedUpState = "BackedUp";
        internal const string InstalledState = "Installed";
    }
}
