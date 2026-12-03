using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Build.Pipeline.Editor;

namespace Build.Pipeline.Integrations.YooAsset3.Publication
{
    internal static class BundledPackageReconciler
    {
        internal static IReadOnlyList<string> Prune(
            string projectRoot,
            string bundledFileRoot,
            IEnumerable<string> retainedPackageDirectories,
            IJournalSerializer serializer,
            Action refreshAssets)
        {
            if (retainedPackageDirectories == null)
            {
                throw new ArgumentNullException(nameof(retainedPackageDirectories));
            }

            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            string root = Path.GetFullPath(bundledFileRoot);
            PublicationSafety.ValidateNoPathRedirection(projectRoot, root);
            if (File.Exists(root))
            {
                throw new InvalidOperationException(
                    $"YooAsset bundled file root resolves to a file: '{root}'.");
            }

            if (!Directory.Exists(root))
            {
                return Array.Empty<string>();
            }

            var retained = new HashSet<string>(
                retainedPackageDirectories.Select(Path.GetFullPath),
                PublicationSafety.FileSystemPathComparer);
            var orphaned = new List<string>();
            int directoryCount = 0;
            foreach (string directory in Directory.EnumerateDirectories(
                         root,
                         "*",
                         SearchOption.TopDirectoryOnly))
            {
                directoryCount++;
                if (directoryCount > PublicationBudgets.MaximumBundledPackageDirectoryCount)
                {
                    throw new InvalidOperationException(
                        "YooAsset bundled package reconciliation exceeded the safety limit of "
                        + $"{PublicationBudgets.MaximumBundledPackageDirectoryCount} directories.");
                }

                string fullDirectory = Path.GetFullPath(directory);
                if (!PublicationSafety.IsStrictDescendant(root, fullDirectory))
                {
                    throw new InvalidOperationException(
                        $"YooAsset bundled package directory escaped its root: '{fullDirectory}'.");
                }

                if (retained.Contains(fullDirectory))
                {
                    continue;
                }

                if ((File.GetAttributes(fullDirectory) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new InvalidOperationException(
                        $"YooAsset bundled package directory cannot be a reparse point: '{fullDirectory}'.");
                }

                PublicationOwnership.PublicationSnapshot snapshot =
                    PublicationOwnership.CaptureExisting(
                        projectRoot,
                        fullDirectory,
                        PublicationOwnership.BundledPackageKind,
                        Path.GetFileName(fullDirectory),
                        serializer);
                if (!snapshot.Exists || !snapshot.Owned)
                {
                    throw new InvalidOperationException(
                        "YooAsset bundled file root contains a directory that is not owned by the build pipeline: "
                        + $"'{fullDirectory}'. Remove or relocate it before building.");
                }

                orphaned.Add(fullDirectory);
            }

            if (orphaned.Count == 0)
            {
                return Array.Empty<string>();
            }

            if (refreshAssets == null)
            {
                throw new InvalidOperationException(
                    "YooAsset removed obsolete bundled packages from Assets, but no AssetDatabase refresh callback was supplied.");
            }

            orphaned.Sort(StringComparer.Ordinal);
            foreach (string directory in orphaned)
            {
                PublicationSafety.DeleteOwnedDirectory(projectRoot, root, directory);
                PublicationSafety.DeleteOwnedFile(
                    projectRoot,
                    root,
                    directory + ".meta");
            }

            refreshAssets();
            return orphaned;
        }
    }
}
