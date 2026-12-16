using System;
using System.Threading.Tasks;

using NUnit.Framework;

using CycloneGames.AssetManagement.Runtime;

namespace CycloneGames.AssetManagement.Tests.Editor
{
    public sealed class ManifestReleasePlanTests
    {
        [Test]
        public async Task StageAll_PreparesInOrder_ActivatesAndConsumesStages()
        {
            var module = new ResourcesModule();
            await module.InitializeAsync();
            try
            {
                IAssetPackage code = await CreateResourcesPackageAsync(module, "ReleaseCode");
                IAssetPackage content = await CreateResourcesPackageAsync(module, "ReleaseContent");
                var requests = new[]
                {
                    new AssetManifestStageRequest(code, "code-1", 30),
                    new AssetManifestStageRequest(content, "content-1", 30),
                };

                AssetManifestReleasePlan plan = await AssetManifestReleasePlan.StageAllAsync(requests);
                Assert.That(plan.PackageCount, Is.EqualTo(2));
                Assert.That(plan.GetStage(0).PackageVersion, Is.EqualTo("code-1"));
                Assert.That(plan.GetStage(1).PackageVersion, Is.EqualTo("content-1"));
                Assert.That(plan.GetStage(0).IsUpToDate, Is.True);

                Assert.IsTrue(await plan.ActivateAllAsync());
                Assert.That(plan.IsDisposed, Is.True);
                Assert.That(requests[0].Package, Is.Not.Null);
                Assert.Throws<ObjectDisposedException>(() => plan.GetStage(0));
                Assert.That(plan.PackageCount, Is.EqualTo(0));
                Assert.CatchAsync<ObjectDisposedException>(
                    async () => await plan.ActivateAllAsync());
                Assert.DoesNotThrow(() => plan.Dispose());
            }
            finally
            {
                await module.DestroyAsync();
            }
        }

        [Test]
        public async Task StageAll_DisposeReleasesUnconsumedStages()
        {
            var module = new ResourcesModule();
            await module.InitializeAsync();
            try
            {
                IAssetPackage package = await CreateResourcesPackageAsync(module, "ReleaseDispose");
                var requests = new[]
                {
                    new AssetManifestStageRequest(package, "release-1"),
                };

                AssetManifestReleasePlan plan = await AssetManifestReleasePlan.StageAllAsync(requests);
                IAssetManifestStage stage = plan.GetStage(0);
                plan.Dispose();
                Assert.That(plan.IsDisposed, Is.True);
                Assert.That(stage.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => plan.Dispose());
            }
            finally
            {
                await module.DestroyAsync();
            }
        }

        [Test]
        public async Task StageAll_RejectsDuplicateAndUnsupportedPackages()
        {
            var module = new ResourcesModule();
            await module.InitializeAsync();
            try
            {
                IAssetPackage first = await CreateResourcesPackageAsync(module, "ReleaseDuplicate");
                IAssetPackage second = await CreateResourcesPackageAsync(module, "ReleaseOther");
                var duplicate = new[]
                {
                    new AssetManifestStageRequest(first, "v1"),
                    new AssetManifestStageRequest(first, "v2"),
                };
                Assert.CatchAsync<ArgumentException>(
                    async () => await AssetManifestReleasePlan.StageAllAsync(duplicate));

                var unsupportedPackage = new RecordingAssetPackage { NameValue = "Unsupported" };
                var unsupported = new[]
                {
                    new AssetManifestStageRequest(unsupportedPackage, "v1"),
                };
                Assert.CatchAsync<ArgumentException>(
                    async () => await AssetManifestReleasePlan.StageAllAsync(unsupported));

                Assert.That(await first.InitializeAsync(new AssetPackageInitOptions()), Is.True);
                Assert.That(await second.InitializeAsync(new AssetPackageInitOptions()), Is.True);
            }
            finally
            {
                await module.DestroyAsync();
            }
        }

        [Test]
        public void StageRequest_ValidatesInputs()
        {
            var package = new RecordingAssetPackage { NameValue = "Unsupported" };
            Assert.Throws<ArgumentNullException>(
                () => new AssetManifestStageRequest(null, "v1"));
            Assert.Throws<ArgumentException>(
                () => new AssetManifestStageRequest(package, " "));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AssetManifestStageRequest(package, "v1", 0));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AssetManifestStageRequest(package, "v1", 3_601));
        }

        private static async Task<IAssetPackage> CreateResourcesPackageAsync(
            ResourcesModule module,
            string packageName)
        {
            IAssetPackage package = module.CreatePackage(packageName);
            Assert.That(await package.InitializeAsync(new AssetPackageInitOptions()), Is.True);
            return package;
        }
    }
}
