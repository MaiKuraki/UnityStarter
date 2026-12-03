namespace Build.Pipeline.Integrations.YooAsset3
{
    /// <summary>
    /// Package-scale limits shared by YooAsset planning and publication.
    /// </summary>
    internal static class YooAsset3Limits
    {
        internal const int MaximumPackageProfileCount = 128;
        internal const int MaximumCollectorPackageCount = 1024;
        internal const int PublicationOperationsPerPackage = 2;
        internal const int MaximumPublicationOperationCount =
            MaximumPackageProfileCount * PublicationOperationsPerPackage;
    }
}
