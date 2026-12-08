using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Build.Pipeline.Editor;
using Build.Pipeline.Integrations.Obfuz.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    [TestFixture]
    public sealed class ObfuzDynamicKeyPackageTests
    {
        private string projectRoot;
        private string testRoot;

        [SetUp]
        public void SetUp()
        {
            projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            ObfuzDynamicKeyPackageTransaction.RecoverPending(projectRoot);
            testRoot = Path.Combine(
                projectRoot,
                "Temp",
                "ObfuzDynamicKeyPackageTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(testRoot)
                && Directory.Exists(testRoot))
            {
                Directory.Delete(testRoot, recursive: true);
            }
        }

        [Test]
        public void Package_BuildsExpectedIdentityAndRoundTrips()
        {
            byte[] secretKey = CreateSecretKey(0x31);
            byte[] package = ObfuzDynamicSecretKeyPackage.Create(
                secretKey,
                "StandaloneWindows64",
                "IL2CPP",
                new[]
                {
                    "Fixture.HotUpdate",
                    "Fixture.Cheat"
                });
            try
            {
                bool valid = ObfuzDynamicSecretKeyPackage.TryRead(
                    new ArraySegment<byte>(package),
                    ObfuzDynamicSecretKeyPackage.ComputeKeyId(secretKey),
                    "StandaloneWindows64",
                    "IL2CPP",
                    new[]
                    {
                        "Fixture.Cheat",
                        "Fixture.HotUpdate"
                    },
                    out byte[] resolvedKey,
                    out ObfuzDynamicSecretKeyPackageMetadata metadata,
                    out string error);
                try
                {
                    Assert.That(valid, Is.True, error);
                    Assert.That(resolvedKey, Is.EqualTo(secretKey));
                    Assert.That(metadata.KeyId, Is.EqualTo(
                        ObfuzDynamicSecretKeyPackage.ComputeKeyId(secretKey)));
                    Assert.That(metadata.Target, Is.EqualTo(
                        "StandaloneWindows64"));
                    Assert.That(metadata.ScriptingBackend, Is.EqualTo("IL2CPP"));
                    Assert.That(
                        metadata.AssemblyScope,
                        Is.EqualTo(new[]
                        {
                            "Fixture.Cheat",
                            "Fixture.HotUpdate"
                        }));
                }
                finally
                {
                    Clear(resolvedKey);
                }
            }
            finally
            {
                Clear(secretKey);
                Clear(package);
            }
        }

        [Test]
        public void Package_TamperFailsChecksumWithoutExposingKey()
        {
            byte[] secretKey = CreateSecretKey(0x42);
            byte[] package = ObfuzDynamicSecretKeyPackage.Create(
                secretKey,
                "Android",
                "IL2CPP",
                new[] { "Fixture.HotUpdate" });
            try
            {
                package[package.Length - 1] ^= 0x01;
                bool valid = ObfuzDynamicSecretKeyPackage.TryRead(
                    new ArraySegment<byte>(package),
                    ObfuzDynamicSecretKeyPackage.ComputeKeyId(secretKey),
                    "Android",
                    "IL2CPP",
                    new[] { "Fixture.HotUpdate" },
                    out byte[] resolvedKey,
                    out _,
                    out string error);
                try
                {
                    Assert.That(valid, Is.False);
                    Assert.That(error, Does.Contain("checksum"));
                    Assert.That(
                        error,
                        Does.Not.Contain(
                            Convert.ToBase64String(secretKey)));
                }
                finally
                {
                    Clear(resolvedKey);
                }
            }
            finally
            {
                Clear(secretKey);
                Clear(package);
            }
        }

        [Test]
        public void Resolver_RejectsOverLimitSourceAndClearsBuffer()
        {
            byte[] oversized = new byte[1025];
            var source = new MemoryPackageSource(oversized);
            int installCount = 0;
            var resolver = CreateResolver(
                source,
                "expected-key",
                _ => installCount++,
                1024);

            InvalidDataException exception = Assert.ThrowsAsync<InvalidDataException>(
                async () => await resolver.InitializeAsync(CancellationToken.None));

            Assert.That(exception.Message, Does.Contain("1024"));
            Assert.That(installCount, Is.Zero);
            Assert.That(resolver.IsInitialized, Is.False);
            Assert.That(source.DeliveredBuffers.Count, Is.EqualTo(1));
            Assert.That(IsClear(source.DeliveredBuffers[0]), Is.True);
            Clear(oversized);
        }

        [Test]
        public void Resolver_RejectsWrongKeyIdBeforeInstall()
        {
            byte[] packageKey = CreateSecretKey(0x53);
            byte[] expectedKey = CreateSecretKey(0x64);
            byte[] package = ObfuzDynamicSecretKeyPackage.Create(
                packageKey,
                "StandaloneWindows64",
                "IL2CPP",
                new[] { "Fixture.HotUpdate" });
            try
            {
                var source = new MemoryPackageSource(package);
                int installCount = 0;
                var resolver = new ObfuzDynamicSecretKeyResolver(
                    source,
                    ObfuzDynamicSecretKeyPackage.ComputeKeyId(expectedKey),
                    "StandaloneWindows64",
                    "IL2CPP",
                    new[] { "Fixture.HotUpdate" },
                    _ => installCount++);

                InvalidDataException exception =
                    Assert.ThrowsAsync<InvalidDataException>(
                        async () => await resolver.InitializeAsync(
                            CancellationToken.None));

                Assert.That(exception.Message, Does.Contain("identity"));
                Assert.That(installCount, Is.Zero);
                Assert.That(IsClear(source.DeliveredBuffers[0]), Is.True);
            }
            finally
            {
                Clear(packageKey);
                Clear(expectedKey);
                Clear(package);
            }
        }

        [Test]
        public async Task Resolver_DuplicateInitializationReadsAndInstallsOnce()
        {
            byte[] key = CreateSecretKey(0x75);
            byte[] package = CreatePackage(key);
            try
            {
                var source = new MemoryPackageSource(package);
                int installCount = 0;
                var resolver = CreateResolver(
                    source,
                    ObfuzDynamicSecretKeyPackage.ComputeKeyId(key),
                    _ => installCount++);

                Task<ObfuzDynamicSecretKeyInitialization> first =
                    resolver.InitializeAsync(CancellationToken.None);
                Task<ObfuzDynamicSecretKeyInitialization> second =
                    resolver.InitializeAsync(CancellationToken.None);
                ObfuzDynamicSecretKeyInitialization firstResult =
                    await first;
                ObfuzDynamicSecretKeyInitialization secondResult =
                    await second;
                ObfuzDynamicSecretKeyInitialization thirdResult =
                    await resolver.InitializeAsync(CancellationToken.None);

                Assert.That(firstResult.KeyId, Is.EqualTo(secondResult.KeyId));
                Assert.That(firstResult.KeyId, Is.EqualTo(thirdResult.KeyId));
                Assert.That(source.ReadCount, Is.EqualTo(1));
                Assert.That(installCount, Is.EqualTo(1));
                Assert.That(resolver.IsInitialized, Is.True);
                Assert.That(IsClear(source.DeliveredBuffers[0]), Is.True);
            }
            finally
            {
                Clear(key);
                Clear(package);
            }
        }

        [Test]
        public void Resolver_FailedInstallNeverLoadsProtectedAssembly()
        {
            byte[] key = CreateSecretKey(0x86);
            byte[] package = CreatePackage(key);
            try
            {
                var source = new MemoryPackageSource(package);
                int installCount = 0;
                var resolver = CreateResolver(
                    source,
                    ObfuzDynamicSecretKeyPackage.ComputeKeyId(key),
                    _ =>
                    {
                        installCount++;
                        throw new InvalidOperationException(
                            "synthetic installer failure");
                    });
                bool loaded = false;

                InvalidOperationException exception =
                    Assert.ThrowsAsync<InvalidOperationException>(
                        async () => await resolver.InitializeAndLoadAsync(
                            () =>
                            {
                                loaded = true;
                                return true;
                            },
                            CancellationToken.None));
                Assert.That(
                    exception.Message,
                    Does.Contain("before protected assembly loading"));
                Assert.That(loaded, Is.False);
                Assert.That(installCount, Is.EqualTo(1));
                Assert.That(resolver.IsInitialized, Is.False);

                Assert.ThrowsAsync<InvalidOperationException>(
                    async () => await resolver.InitializeAsync(
                        CancellationToken.None));
                Assert.That(source.ReadCount, Is.EqualTo(1));
                Assert.That(installCount, Is.EqualTo(1));
            }
            finally
            {
                Clear(key);
                Clear(package);
            }
        }

        [Test]
        public async Task Resolver_InstallsKeyBeforeSuccessfulProtectedLoad()
        {
            byte[] key = CreateSecretKey(0x97);
            byte[] package = CreatePackage(key);
            try
            {
                var order = new List<string>(2);
                var source = new MemoryPackageSource(package);
                var resolver = CreateResolver(
                    source,
                    ObfuzDynamicSecretKeyPackage.ComputeKeyId(key),
                    _ => order.Add("install"));

                int result = await resolver.InitializeAndLoadAsync(
                    () =>
                    {
                        order.Add("load");
                        return 17;
                    },
                    CancellationToken.None);

                Assert.That(result, Is.EqualTo(17));
                Assert.That(order, Is.EqualTo(new[] { "install", "load" }));
            }
            finally
            {
                Clear(key);
                Clear(package);
            }
        }

        [Test]
        public void FileSource_RejectsPackageAboveBudget()
        {
            string path = Path.Combine(testRoot, "oversized.bin");
            File.WriteAllBytes(path, new byte[513]);
            var source = new FileObfuzDynamicSecretKeyPackageSource(path);

            Assert.ThrowsAsync<InvalidDataException>(
                async () => await source.ReadAsync(
                    512,
                    CancellationToken.None));
        }

        [Test]
        public void Transaction_PublishesValidatedPackageAndRemovesJournal()
        {
            byte[] key = CreateSecretKey(0xA8);
            byte[] package = CreatePackage(key);
            string target = Path.Combine(
                testRoot,
                "DynamicKeyPackage.bin");
            string relativePath = Path.GetRelativePath(
                    projectRoot,
                    target)
                .Replace('\\', '/');
            try
            {
                var transaction = ObfuzDynamicKeyPackageTransaction.Stage(
                    projectRoot,
                    relativePath,
                    package);
                try
                {
                    Assert.That(File.Exists(target), Is.False);
                    transaction.CommitForTesting();
                }
                finally
                {
                    transaction.Dispose();
                }

                Assert.That(File.Exists(target), Is.True);
                Assert.That(File.ReadAllBytes(target), Is.EqualTo(package));
                Assert.That(
                    File.Exists(
                        ObfuzDynamicKeyPackageTransaction
                            .GetActiveJournalPathForTesting(projectRoot)),
                    Is.False);
            }
            finally
            {
                Clear(key);
                Clear(package);
            }
        }

        [Test]
        public void Transaction_RollsBackPublishedPackageToOriginal()
        {
            byte[] key = CreateSecretKey(0xB9);
            byte[] package = CreatePackage(key);
            string target = Path.Combine(
                testRoot,
                "DynamicKeyPackage.bin");
            string relativePath = Path.GetRelativePath(
                    projectRoot,
                    target)
                .Replace('\\', '/');
            byte[] original = { 1, 2, 3, 4 };
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.WriteAllBytes(target, original);
                var transaction = ObfuzDynamicKeyPackageTransaction.Stage(
                    projectRoot,
                    relativePath,
                    package);
                try
                {
                    transaction.Publish();
                    Assert.That(File.ReadAllBytes(target), Is.EqualTo(package));
                }
                finally
                {
                    transaction.Dispose();
                }

                Assert.That(File.ReadAllBytes(target), Is.EqualTo(original));
            }
            finally
            {
                Clear(key);
                Clear(package);
            }
        }

        [Test]
        public void Transaction_DisposeBeforePublish_PreservesIdenticalOriginal()
        {
            byte[] key = CreateSecretKey(0xD4);
            byte[] package = CreatePackage(key);
            string target = Path.Combine(
                testRoot,
                "DynamicKeyPackage.bin");
            string relativePath = Path.GetRelativePath(
                    projectRoot,
                    target)
                .Replace('\\', '/');
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.WriteAllBytes(target, package);
                var transaction = ObfuzDynamicKeyPackageTransaction.Stage(
                    projectRoot,
                    relativePath,
                    package);
                transaction.Dispose();

                Assert.That(File.Exists(target), Is.True);
                Assert.That(File.ReadAllBytes(target), Is.EqualTo(package));
                Assert.That(
                    File.Exists(
                        ObfuzDynamicKeyPackageTransaction
                            .GetActiveJournalPathForTesting(projectRoot)),
                    Is.False);
            }
            finally
            {
                Clear(key);
                Clear(package);
            }
        }

        [Test]
        public void Transaction_RollsBackPublishedIdenticalPackage()
        {
            byte[] key = CreateSecretKey(0xD5);
            byte[] package = CreatePackage(key);
            string target = Path.Combine(
                testRoot,
                "DynamicKeyPackage.bin");
            string relativePath = Path.GetRelativePath(
                    projectRoot,
                    target)
                .Replace('\\', '/');
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.WriteAllBytes(target, package);
                var transaction = ObfuzDynamicKeyPackageTransaction.Stage(
                    projectRoot,
                    relativePath,
                    package);
                try
                {
                    transaction.Publish();
                }
                finally
                {
                    transaction.Dispose();
                }

                Assert.That(File.Exists(target), Is.True);
                Assert.That(File.ReadAllBytes(target), Is.EqualTo(package));
                Assert.That(
                    File.Exists(
                        ObfuzDynamicKeyPackageTransaction
                            .GetActiveJournalPathForTesting(projectRoot)),
                    Is.False);
            }
            finally
            {
                Clear(key);
                Clear(package);
            }
        }

        [Test]
        public void Transaction_JournalContainsNoKeyPlaintext()
        {
            byte[] key = CreateSecretKey(0xCA);
            byte[] package = CreatePackage(key);
            string target = Path.Combine(
                testRoot,
                "DynamicKeyPackage.bin");
            string relativePath = Path.GetRelativePath(
                    projectRoot,
                    target)
                .Replace('\\', '/');
            try
            {
                var transaction = ObfuzDynamicKeyPackageTransaction.Stage(
                    projectRoot,
                    relativePath,
                    package);
                try
                {
                    string journal = File.ReadAllText(
                        ObfuzDynamicKeyPackageTransaction
                            .GetActiveJournalPathForTesting(projectRoot));
                    Assert.That(
                        journal,
                        Does.Not.Contain(
                            Convert.ToBase64String(key)));
                    Assert.That(journal, Does.Not.Contain("keyMaterial"));
                    Assert.That(
                        journal,
                        Does.Contain("packageSha256"));
                }
                finally
                {
                    transaction.Dispose();
                }
            }
            finally
            {
                Clear(key);
                Clear(package);
            }
        }

        private ObfuzDynamicSecretKeyResolver CreateResolver(
            IObfuzDynamicSecretKeyPackageSource source,
            string expectedKeyId,
            Action<byte[]> installSecretKey,
            int maximumPackageBytes = 64 * 1024)
        {
            return new ObfuzDynamicSecretKeyResolver(
                source,
                expectedKeyId,
                "StandaloneWindows64",
                "IL2CPP",
                new[] { "Fixture.HotUpdate" },
                installSecretKey,
                maximumPackageBytes);
        }

        private static byte[] CreatePackage(byte[] key)
        {
            return ObfuzDynamicSecretKeyPackage.Create(
                key,
                "StandaloneWindows64",
                "IL2CPP",
                new[] { "Fixture.HotUpdate" });
        }

        private static byte[] CreateSecretKey(byte marker)
        {
            var key = new byte[1024];
            for (int index = 0; index < key.Length; index++)
            {
                key[index] = (byte)((index * 31 + marker) & 0xFF);
            }

            return key;
        }

        private static bool IsClear(byte[] bytes)
        {
            for (int index = 0; index < bytes.Length; index++)
            {
                if (bytes[index] != 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static void Clear(byte[] bytes)
        {
            if (bytes != null)
            {
                Array.Clear(bytes, 0, bytes.Length);
            }
        }

        private sealed class MemoryPackageSource
            : IObfuzDynamicSecretKeyPackageSource
        {
            private readonly byte[] package;

            internal MemoryPackageSource(byte[] package)
            {
                this.package = package
                    ?? throw new ArgumentNullException(nameof(package));
            }

            internal int ReadCount { get; private set; }
            internal List<byte[]> DeliveredBuffers { get; } =
                new List<byte[]>();

            public Task<ArraySegment<byte>> ReadAsync(
                int maximumBytes,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ReadCount++;
                byte[] copy = (byte[])package.Clone();
                DeliveredBuffers.Add(copy);
                return Task.FromResult(
                    new ArraySegment<byte>(copy));
            }
        }
    }
}
