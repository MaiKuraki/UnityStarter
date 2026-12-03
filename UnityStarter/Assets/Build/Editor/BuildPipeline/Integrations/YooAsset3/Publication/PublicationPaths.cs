using System;
using System.Globalization;
using System.IO;
using Build.Pipeline.Editor;

namespace Build.Pipeline.Integrations.YooAsset3.Publication
{
    internal static class PublicationPaths
    {
        private const string WorkDirectoryName = "work";
        private const string BundledWorkDirectoryName = "bundled";
        private const string UnusedBundledDirectoryName = "unused-bundled";
        private const string SourceQualificationDirectoryName = "source-qualification";
        private const string InstalledDirectoryName = "installed";
        private const string InstalledMetaFileName = "installed.meta";
        private const string OriginalMetaFileName = "original.meta";
        private const string OperationIndexFormat = "D3";

        internal static string GetProviderStateRoot(string projectRoot)
        {
            return Path.GetFullPath(Path.Combine(
                projectRoot,
                PublicationProtocol.StateRootRelativePath.Replace('/', Path.DirectorySeparatorChar)));
        }

        internal static string GetStateRoot(
            string projectRoot,
            string invocationId)
        {
            return Path.Combine(
                GetProviderStateRoot(projectRoot),
                NormalizeInvocationId(invocationId));
        }

        internal static string GetStreamingAssetsRoot(string projectRoot)
        {
            return Path.GetFullPath(Path.Combine(projectRoot, "Assets", "StreamingAssets"));
        }

        internal static string GetStateRelativePath(string invocationId)
        {
            return PublicationProtocol.StateRootRelativePath + "/" + NormalizeInvocationId(invocationId);
        }

        internal static string GetPublicationId(string invocationId)
        {
            return PublicationProtocol.PublicationIdPrefix + NormalizeInvocationId(invocationId);
        }

        internal static string NormalizeInvocationId(string invocationId)
        {
            BuildIdentityPolicy.ValidateBuildIdentifier(
                invocationId,
                "YooAsset content invocation id");
            BuildPathPolicy.ValidatePortableFileName(
                invocationId,
                "YooAsset content invocation state directory",
                BuildIdentityPolicy.MaximumBuildIdentifierCharacters);
            return invocationId;
        }

        internal static bool IsValidInvocationId(string invocationId)
        {
            try
            {
                NormalizeInvocationId(invocationId);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        internal static string GetActiveJournalPath(string stateRoot)
        {
            return Path.Combine(stateRoot, PublicationProtocol.ActiveJournalFileName);
        }

        internal static string GetWorkParent(string stateRoot)
        {
            return Path.GetFullPath(Path.Combine(stateRoot, WorkDirectoryName));
        }

        internal static string GetWorkRoot(string stateRoot, string transactionId)
        {
            return Path.GetFullPath(Path.Combine(GetWorkParent(stateRoot), transactionId));
        }

        internal static string GetOperationSuffix(string transactionId, int operationIndex)
        {
            return transactionId + "-" +
                   operationIndex.ToString(OperationIndexFormat, CultureInfo.InvariantCulture);
        }

        internal static string GetBundledWorkDirectory(string workRoot, int packageIndex)
        {
            return Path.GetFullPath(Path.Combine(
                workRoot,
                BundledWorkDirectoryName,
                packageIndex.ToString(OperationIndexFormat, CultureInfo.InvariantCulture)));
        }

        internal static string GetUnusedBundledWorkDirectory(string workRoot, string packageName)
        {
            return Path.Combine(workRoot, UnusedBundledDirectoryName, packageName);
        }

        internal static string GetSourceQualificationRoot(PublicationJournal journal)
        {
            return Path.GetFullPath(Path.Combine(
                journal.workRoot,
                SourceQualificationDirectoryName));
        }

        internal static SourceQualificationPaths GetSourceQualificationPaths(
            PublicationJournal journal,
            int operationIndex)
        {
            string operationRoot = Path.GetFullPath(Path.Combine(
                GetSourceQualificationRoot(journal),
                operationIndex.ToString(OperationIndexFormat, CultureInfo.InvariantCulture)));
            return new SourceQualificationPaths(
                operationRoot,
                Path.Combine(operationRoot, InstalledDirectoryName),
                Path.Combine(operationRoot, InstalledMetaFileName),
                Path.Combine(operationRoot, OriginalMetaFileName));
        }

        internal static void ValidateSourceQualificationPath(
            PublicationJournal journal,
            string path)
        {
            if (!PublicationSafety.IsStrictDescendant(journal.workRoot, path))
            {
                throw new InvalidOperationException(
                    $"YooAsset source qualification holding path escaped its transaction work root: '{path}'.");
            }

            PublicationSafety.ValidateNoPathRedirection(journal.projectRoot, path);
        }
    }
}
