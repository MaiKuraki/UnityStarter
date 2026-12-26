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
    public sealed class StagePreviewBackendTests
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
        public void BackendAndFactory_NegotiateOpenCapabilitiesAndFailClosed()
        {
            RectTransform host = CreateHost();
            StagePreviewResourceProvider resources = SampleTestPaths.LoadAsset<StagePreviewResourceProvider>(
                "Samples/StagePreview/Config/StagePreviewResources.asset");
            StagePreviewProfile profile =
                SampleTestPaths.LoadAsset<StagePreviewProfile>(
                    "Samples/StagePreview/Config/StagePreviewProfile.asset");
            Assert.AreEqual(
                "cyclone-games.ui.sample.backend.stage-preview",
                StagePreviewKeys.StagePreviewBackend.Value);
            Assert.AreEqual(
                "cyclone-games.ui.sample.capability.spin-control",
                StagePreviewKeys.SpinControl.Value);
            Assert.AreNotEqual(
                UIPresentationBackendKeys.RenderTextureStage,
                StagePreviewKeys.StagePreviewBackend);

            var backend = new StagePreviewBackend(resources);
            Assert.AreEqual(
                StagePreviewKeys.StagePreviewBackend,
                backend.BackendKey);
            Assert.IsTrue(backend.DeclaredCapabilities.Contains(
                StagePreviewKeys.StagePreviewCapability));
            Assert.IsTrue(backend.DeclaredCapabilities.Contains(
                StagePreviewKeys.SpinControl));

            var registry = new UIPresentationBackendRegistry();
            Assert.IsTrue(registry.Register(backend).Succeeded);
            Assert.IsTrue(registry.Negotiate(
                backend,
                UIPresentationKeySet.Create(
                    UIPresentationCapabilityKeys.VisualRotation,
                    StagePreviewKeys.SpinControl,
                    StagePreviewKeys.StagePreviewCapability)).Succeeded);
            UIPresentationResult missing = registry.Negotiate(
                backend,
                UIPresentationKeySet.Create(
                    UIPresentationKey.Create(
                        "cyclone-games.ui.sample.capability.missing")));
            Assert.IsFalse(missing.Succeeded);
            Assert.AreEqual(
                UIPresentationErrorKeys.MissingRequiredCapability,
                missing.Failure.ErrorKey);

            var sink = new RecordingFailureSink();
            var factory = new UIPresentationSurfaceFactory(registry, sink);
            UIPresentationSurfaceSpec spec = CreateSpec(profile, host);
            UIPresentationSurfaceResult created = factory.CreateSurface(in spec);
            Assert.IsTrue(created.Succeeded);
            Assert.AreEqual(0, host.childCount);
            Assert.IsTrue(factory.ActivateSurface(in spec, created.Surface).Succeeded);
            Assert.AreEqual(
                UIPresentationSurfaceStatus.Active,
                created.Surface.Status);
            Assert.IsInstanceOf<IStagePreviewControlSurface>(created.Surface);
            created.Surface.Dispose();
            Assert.AreEqual(0, host.childCount);
            Assert.IsTrue(registry.Register(backend).Failure.ErrorKey
                == UIPresentationErrorKeys.BackendAlreadyRegistered);
            registry.Clear();

            var unknownCapabilityRegistry =
                new UIPresentationBackendRegistry();
            Assert.IsTrue(unknownCapabilityRegistry.Register(backend).Succeeded);
            StagePreviewProfile mutatedProfile =
                UnityEngine.Object.Instantiate(profile);
            ownedObjects.Add(mutatedProfile);
            var profileSerialized = new SerializedObject(mutatedProfile);
            SerializedProperty required =
                profileSerialized.FindProperty("requiredCapabilityKeys");
            required.arraySize++;
            required.GetArrayElementAtIndex(required.arraySize - 1).stringValue =
                "cyclone-games.ui.sample.capability.not-declared";
            profileSerialized.ApplyModifiedPropertiesWithoutUndo();
            var failingSink = new RecordingFailureSink();
            var failingFactory = new UIPresentationSurfaceFactory(
                unknownCapabilityRegistry,
                failingSink);
            UIPresentationSurfaceSpec failingSpec =
                CreateSpec(mutatedProfile, host);
            UIPresentationSurfaceResult failed =
                failingFactory.CreateSurface(in failingSpec);
            Assert.IsFalse(failed.Succeeded);
            Assert.AreEqual(
                UIPresentationErrorKeys.MissingRequiredCapability,
                failed.Failure.ErrorKey);
            Assert.AreEqual(1, failingSink.Failures.Count);
            Assert.AreEqual(
                profile.ProfileId,
                failingSink.Failures[0].ProfileId);
            Assert.AreEqual(0, host.childCount);
            unknownCapabilityRegistry.Clear();

            var unavailable = new UnavailableResourceProvider();
            var unavailableBackend = new StagePreviewBackend(unavailable);
            var request = new UIPresentationRequest(
                profile.ProfileId,
                "sample.ui.slot",
                host,
                new UIPresentationViewportSize(256, 256, 24),
                5,
                new UIPresentationRefreshPolicy(
                    UIPresentationRefreshModeKeys.Continuous,
                    1),
                UIPresentationKeySet.Empty);
            UIPresentationResult unavailableResult =
                unavailableBackend.ValidateConfiguration(
                    in request,
                    profile.BackendConfig);
            Assert.IsFalse(unavailableResult.Succeeded);
            Assert.AreEqual(
                UIPresentationErrorKeys.ResourceUnavailable,
                unavailableResult.Failure.ErrorKey);

            var manualRequest = new UIPresentationRequest(
                profile.ProfileId,
                "sample.ui.slot",
                host,
                new UIPresentationViewportSize(256, 256, 24),
                5,
                new UIPresentationRefreshPolicy(
                    UIPresentationRefreshModeKeys.Manual,
                    1),
                UIPresentationKeySet.Empty);
            UIPresentationResult manualResult =
                backend.ValidateConfiguration(
                    in manualRequest,
                    profile.BackendConfig);
            Assert.IsFalse(manualResult.Succeeded);
            Assert.AreEqual(
                UIPresentationErrorKeys.Unsupported,
                manualResult.Failure.ErrorKey);
            UIPresentationResult wrongConfig = backend.ValidateConfiguration(
                in request,
                null);
            Assert.IsFalse(wrongConfig.Succeeded);
            Assert.AreEqual(
                UIPresentationErrorKeys.InvalidConfiguration,
                wrongConfig.Failure.ErrorKey);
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

        private static UIPresentationSurfaceSpec CreateSpec(
            UIPresentationProfile profile,
            RectTransform host)
        {
            return new UIPresentationSurfaceSpec(
                "StagePreviewWindow",
                profile,
                "sample.ui.stage-preview",
                host,
                new UIPresentationViewportSize(256, 256, 24),
                5,
                new UIPresentationRefreshPolicy(
                    UIPresentationRefreshModeKeys.Continuous,
                    1),
                UIPresentationKeySet.Empty);
        }

        private sealed class RecordingFailureSink : IUIPresentationFailureSink
        {
            public readonly List<UIPresentationFailureReport> Failures =
                new List<UIPresentationFailureReport>();

            public void Report(in UIPresentationFailureReport report)
            {
                Failures.Add(report);
            }
        }

        private sealed class UnavailableResourceProvider
            : IUIPresentationResourceProvider
        {
            public bool IsAvailable => false;

            public UIPresentationResourceLeaseResult Resolve(
                in UIPresentationResourceRequest request)
            {
                return UIPresentationResourceLeaseResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.ResourceUnavailable,
                        "Simulated unavailable provider."));
            }
        }
    }
}
