namespace Build.Pipeline.Integrations.YooAsset3.Publication
{
    /// <summary>
    /// Fail-closed limits for one publication transaction; these are not project settings.
    /// </summary>
    internal static class PublicationBudgets
    {
        private const int EstimatedMaximumJournalBytesPerOperation = 8 * 1024;
        private const int JournalEnvelopeBytes = 64 * 1024;

        internal const int MaximumOperationCount =
            YooAsset3Limits.MaximumPublicationOperationCount;
        internal const int MaximumJournalBytes =
            MaximumOperationCount * EstimatedMaximumJournalBytesPerOperation +
            JournalEnvelopeBytes;
        internal const int MaximumBundledPackageDirectoryCount =
            YooAsset3Limits.MaximumCollectorPackageCount;
        internal const int MaximumCopiedEntries = 250000;
        internal const int MaximumCopyDepth = 64;
        internal const long MaximumCopiedBytes = 256L * 1024L * 1024L * 1024L;
        internal const long MaximumSiblingMetaBytes = 1024L * 1024L;
    }
}
