using System;
using System.Threading.Tasks;

using NUnit.Framework;

using CycloneGames.AssetManagement.Runtime;

namespace CycloneGames.AssetManagement.Tests.Editor
{
    public sealed class ManifestStagingContractTests
    {
        [Test]
        public async Task ResourcesStaging_IsSingleUseAndDisposesTheLease()
        {
            var module = new ResourcesModule();
            await module.InitializeAsync();
            try
            {
                IAssetPackage package = module.CreatePackage("StagingResourcesTests");
                Assert.IsTrue(await package.InitializeAsync(new AssetPackageInitOptions()));
                var staging = package as IAssetManifestStaging;
                Assert.That(staging, Is.Not.Null);

                IAssetManifestStage first = await staging.StageManifestAsync("release-1");
                Assert.That(first.PackageVersion, Is.EqualTo("release-1"));
                Assert.That(first.IsDisposed, Is.False);
                Assert.That(first.IsUpToDate, Is.True);
                Assert.That(first.TryGetManifestDigest(out _, out _), Is.False);

                Assert.ThrowsAsync<InvalidOperationException>(
                    async () => await staging.StageManifestAsync("release-2"));

                Assert.IsTrue(await staging.ActivateManifestAsync(first));
                Assert.That(first.IsDisposed, Is.True);
                Assert.Throws<ObjectDisposedException>(() => _ = first.PackageVersion);
                Assert.DoesNotThrow(() => first.Dispose());

                IAssetManifestStage second = await staging.StageManifestAsync("release-2");
                second.Dispose();
                Assert.That(second.IsDisposed, Is.True);

                IAssetManifestStage third = await staging.StageManifestAsync("release-3");
                Assert.IsTrue(await staging.ActivateManifestAsync(third));
                Assert.ThrowsAsync<InvalidOperationException>(
                    async () => await staging.ActivateManifestAsync(third));
            }
            finally
            {
                await module.DestroyAsync();
            }
        }

        [Test]
        public async Task ResourcesStaging_DestroyDisposesAnUnconsumedLease()
        {
            var module = new ResourcesModule();
            await module.InitializeAsync();
            IAssetPackage package = module.CreatePackage("StagingDestroyResourcesTests");
            Assert.IsTrue(await package.InitializeAsync(new AssetPackageInitOptions()));
            var staging = (IAssetManifestStaging)package;

            IAssetManifestStage stage = await staging.StageManifestAsync("release-1");
            await module.DestroyAsync();
            Assert.That(stage.IsDisposed, Is.True);
        }

        [Test]
        public async Task ResourcesStaging_RejectsCancellationAndInvalidVersions()
        {
            var module = new ResourcesModule();
            await module.InitializeAsync();
            try
            {
                IAssetPackage package = module.CreatePackage("StagingValidationResourcesTests");
                Assert.IsTrue(await package.InitializeAsync(new AssetPackageInitOptions()));
                var staging = (IAssetManifestStaging)package;

                Assert.ThrowsAsync<ArgumentException>(
                    async () => await staging.StageManifestAsync(" "));
                using var cancellation = new System.Threading.CancellationTokenSource();
                cancellation.Cancel();
                Assert.CatchAsync<OperationCanceledException>(
                    async () => await staging.StageManifestAsync("release-1", cancellationToken: cancellation.Token));
            }
            finally
            {
                await module.DestroyAsync();
            }
        }
    }
}
