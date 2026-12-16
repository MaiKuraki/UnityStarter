using System;
using System.IO;
using Build.Pipeline.Integrations.YooAsset3.Publication;
using NUnit.Framework;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class BundledPackageReconcilerTests
    {
        private string projectRoot;
        private string bundledFileRoot;

        [SetUp]
        public void SetUp()
        {
            projectRoot = Path.Combine(
                Path.GetTempPath(),
                "BuildFoundation",
                "BundledPackageReconcilerTests",
                Guid.NewGuid().ToString("N"));
            bundledFileRoot = Path.Combine(
                projectRoot,
                "Assets",
                "StreamingAssets",
                "yoo");
            Directory.CreateDirectory(bundledFileRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(projectRoot))
            {
                Directory.Delete(projectRoot, recursive: true);
            }
        }

        [Test]
        public void Prune_RemovesOwnedPackagesNotRetained()
        {
            string retained = CreateOwnedPackage("RetainedPackage");
            string removedPackage = CreateOwnedPackage("RemovedPackage");
            bool refreshed = false;

            var removed = BundledPackageReconciler.Prune(
                projectRoot,
                bundledFileRoot,
                new[] { retained },
                UnityJournalSerializer.Instance,
                () => refreshed = true);

            CollectionAssert.AreEqual(new[] { removedPackage }, removed);
            Assert.That(Directory.Exists(retained), Is.True);
            Assert.That(Directory.Exists(removedPackage), Is.False);
            Assert.That(File.Exists(removedPackage + ".meta"), Is.False);
            Assert.That(refreshed, Is.True);
        }

        [Test]
        public void Prune_WhenUnownedDirectoryExists_FailsWithoutDeletingIt()
        {
            string retained = CreateOwnedPackage("RetainedPackage");
            string unowned = Path.Combine(bundledFileRoot, "UnownedPackage");
            Directory.CreateDirectory(unowned);
            string content = Path.Combine(unowned, "content.txt");
            File.WriteAllText(content, "keep");

            Assert.Throws<InvalidOperationException>(() =>
                BundledPackageReconciler.Prune(
                    projectRoot,
                    bundledFileRoot,
                    new[] { retained },
                    UnityJournalSerializer.Instance,
                    () => { }));

            Assert.That(File.ReadAllText(content), Is.EqualTo("keep"));
        }

        [Test]
        public void Prune_HandlesMoreHistoricalPackagesThanCurrentProfileLimit()
        {
            string retained = CreateOwnedPackage("RetainedPackage");
            for (int index = 0; index < 130; index++)
            {
                CreateOwnedPackage("RemovedPackage" + index.ToString("D3"));
            }

            var removed = BundledPackageReconciler.Prune(
                projectRoot,
                bundledFileRoot,
                new[] { retained },
                UnityJournalSerializer.Instance,
                () => { });

            Assert.That(removed.Count, Is.EqualTo(130));
            Assert.That(Directory.Exists(retained), Is.True);
        }

        private string CreateOwnedPackage(string packageName)
        {
            string directory = Path.Combine(bundledFileRoot, packageName);
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "content.txt"), packageName);
            File.WriteAllText(
                directory + ".meta",
                "fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\nfolderAsset: yes\n");
            PublicationOwnership.Seal(
                projectRoot,
                directory,
                PublicationOwnership.BundledPackageKind,
                packageName,
                "1.0.0",
                "none",
                "none-decryptor",
                Guid.NewGuid().ToString("N"),
                UnityJournalSerializer.Instance);
            return directory;
        }
    }
}
