using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using CycloneGames.UIFramework.Samples.StagePreview;
using NUnit.Framework;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Tests.Editor
{
    [TestFixture]
    public sealed class StagePreviewProviderTests
    {
        private readonly List<UnityEngine.Object> ownedObjects =
            new List<UnityEngine.Object>();
        private readonly List<GameObject> ownedGameObjects =
            new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int index = ownedGameObjects.Count - 1;
                 index >= 0;
                 index--)
            {
                if (ownedGameObjects[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(ownedGameObjects[index]);
                }
            }

            ownedGameObjects.Clear();
            for (int index = ownedObjects.Count - 1; index >= 0; index--)
            {
                if (ownedObjects[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(ownedObjects[index]);
                }
            }

            ownedObjects.Clear();
        }

        [Test]
        public async Task Providers_FailClosedAndReleaseOwnedResources()
        {
            StagePreviewResourceProvider resources = SampleTestPaths.LoadAsset<StagePreviewResourceProvider>(
                "Samples/StagePreview/Config/StagePreviewResources.asset");
            Assert.IsTrue(resources.IsAvailable);
            var request = new UIPresentationResourceRequest(
                "sample-stage",
                StagePreviewKeys.StageMaterial);
            UIPresentationResourceLeaseResult resolved =
                resources.Resolve(in request);
            Assert.IsTrue(resolved.Succeeded);
            Assert.IsNotNull(resolved.Lease);
            Assert.AreSame(resources.StageMaterial, resolved.Lease.Resource);
            Assert.IsFalse(resolved.Lease.IsReleased);
            resolved.Lease.Release();
            resolved.Lease.Release();
            Assert.IsTrue(resolved.Lease.IsReleased);
            Assert.IsNull(resolved.Lease.Resource);
            Assert.IsNotNull(resources.StageMaterial);

            var defaultBindingRequest = new UIPresentationResourceRequest(
                string.Empty,
                StagePreviewKeys.StageMaterial);
            UIPresentationResourceLeaseResult defaultResolved =
                resources.Resolve(in defaultBindingRequest);
            Assert.IsTrue(defaultResolved.Succeeded);
            defaultResolved.Lease.Dispose();

            var wrongBinding = new UIPresentationResourceRequest(
                "other-binding",
                StagePreviewKeys.StageMaterial);
            Assert.AreEqual(
                UIPresentationErrorKeys.InvalidConfiguration,
                resources.Resolve(in wrongBinding).Failure.ErrorKey);
            var wrongKey = new UIPresentationResourceRequest(
                "sample-stage",
                UIPresentationKey.Create(
                    "cyclone-games.ui.sample.resource.missing"));
            Assert.AreEqual(
                UIPresentationErrorKeys.ResourceUnavailable,
                resources.Resolve(in wrongKey).Failure.ErrorKey);

            using (var cancelled = new CancellationTokenSource())
            {
                cancelled.Cancel();
                UIPresentationResourceLeaseResult preloadCancelled =
                    await resources.PreloadAsync(
                        wrongBinding,
                        cancelled.Token);
                Assert.AreEqual(
                    UIPresentationErrorKeys.Cancelled,
                    preloadCancelled.Failure.ErrorKey);
            }

            UIPresentationResourceLeaseResult preloaded =
                await resources.PreloadAsync(
                    request,
                    CancellationToken.None);
            Assert.IsTrue(preloaded.Succeeded);
            preloaded.Lease.Release();

            StagePreviewResourceProvider emptyResources =
                ScriptableObject.CreateInstance<StagePreviewResourceProvider>();
            ownedObjects.Add(emptyResources);
            Assert.IsFalse(emptyResources.IsAvailable);
            Assert.AreEqual(
                UIPresentationErrorKeys.ResourceUnavailable,
                emptyResources.Resolve(in request).Failure.ErrorKey);

            RectTransform host = CreateHost();
            StagePreviewContentProvider content = SampleTestPaths.LoadAsset<StagePreviewContentProvider>(
                "Samples/StagePreview/Config/StagePreviewContent.asset");
            Assert.IsTrue(content.IsAvailable);
            var contentRequest = new UIPresentationContentRequest(
                StagePreviewKeys.StageContent,
                content.ContentId,
                host,
                UIPresentationVisualRoleKeys.Model);
            UIPresentationContentResult acquired =
                await content.AcquireAsync(
                    contentRequest,
                    CancellationToken.None);
            Assert.IsTrue(acquired.Succeeded);
            IUIPresentationContentSession session = acquired.Session;
            Assert.IsNotNull(session.Root);
            GameObject acquiredRoot = session.Root;
            Assert.IsTrue(session.Mount(host, UIPresentationVisualRoleKeys.Model).Succeeded);
            Assert.IsTrue(session.IsMounted);
            Assert.AreSame(host, acquiredRoot.transform.parent);
            Assert.IsTrue(session.SetPaused(true).Succeeded);
            Assert.IsFalse(acquiredRoot.activeSelf);
            Assert.IsTrue(session.SetPaused(false).Succeeded);
            Assert.IsTrue(acquiredRoot.activeSelf);
            Assert.IsTrue(session.Unmount().Succeeded);
            Assert.IsFalse(session.IsMounted);
            Assert.IsNull(acquiredRoot.transform.parent);
            session.Release();
            Assert.IsTrue(session.IsReleased);
            Assert.IsNull(session.Root);
            Assert.IsTrue(acquiredRoot == null);
            session.Release();
            Assert.AreEqual(
                UIPresentationErrorKeys.Disposed,
                session.Mount(host, UIPresentationVisualRoleKeys.Model).Failure.ErrorKey);

            using (var cancelled = new CancellationTokenSource())
            {
                cancelled.Cancel();
                UIPresentationContentResult cancelledResult =
                    await content.AcquireAsync(
                        contentRequest,
                        cancelled.Token);
                Assert.IsFalse(cancelledResult.Succeeded);
                Assert.IsNull(cancelledResult.Session);
                Assert.AreEqual(
                    UIPresentationErrorKeys.Cancelled,
                    cancelledResult.Failure.ErrorKey);
            }

            UIPresentationContentResult unsupported =
                await content.AcquireAsync(
                    new UIPresentationContentRequest(
                        UIPresentationKey.Create(
                            "cyclone-games.ui.sample.content.unknown"),
                        content.ContentId,
                        host,
                        UIPresentationVisualRoleKeys.Model),
                    CancellationToken.None);
            Assert.AreEqual(
                UIPresentationErrorKeys.Unsupported,
                unsupported.Failure.ErrorKey);
            UIPresentationContentResult unknownId =
                await content.AcquireAsync(
                    new UIPresentationContentRequest(
                        StagePreviewKeys.StageContent,
                        "missing-id",
                        host,
                        UIPresentationVisualRoleKeys.Model),
                    CancellationToken.None);
            Assert.AreEqual(
                UIPresentationErrorKeys.InvalidRequest,
                unknownId.Failure.ErrorKey);
            UIPresentationContentResult invalidRole =
                await content.AcquireAsync(
                    new UIPresentationContentRequest(
                        StagePreviewKeys.StageContent,
                        content.ContentId,
                        host,
                        UIPresentationKey.None),
                    CancellationToken.None);
            Assert.AreEqual(
                UIPresentationErrorKeys.InvalidRequest,
                invalidRole.Failure.ErrorKey);

            StagePreviewContentProvider emptyContent =
                ScriptableObject.CreateInstance<StagePreviewContentProvider>();
            ownedObjects.Add(emptyContent);
            Assert.IsFalse(emptyContent.IsAvailable);
            UIPresentationContentResult emptyResult =
                await emptyContent.AcquireAsync(
                    contentRequest,
                    CancellationToken.None);
            Assert.AreEqual(
                UIPresentationErrorKeys.ResourceUnavailable,
                emptyResult.Failure.ErrorKey);
        }

        private RectTransform CreateHost()
        {
            var host = new GameObject(
                "SampleStageTestHost",
                typeof(RectTransform),
                typeof(Canvas));
            host.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            host.GetComponent<RectTransform>().sizeDelta =
                new Vector2(512f, 512f);
            ownedGameObjects.Add(host);
            return host.GetComponent<RectTransform>();
        }
    }
}
