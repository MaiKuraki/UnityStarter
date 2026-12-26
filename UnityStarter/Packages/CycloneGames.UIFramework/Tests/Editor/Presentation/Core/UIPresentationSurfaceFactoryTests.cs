using System;
using System.Collections.Generic;
using System.Threading;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using NUnit.Framework;
using UnityEngine;

using Cysharp.Threading.Tasks;
namespace CycloneGames.UIFramework.Tests.Editor.Presentation
{
    public sealed class UIPresentationSurfaceFactoryTests
    {
        [Test]
        public void Factory_FailsClosedAndReportsStructuredFailures()
        {
            var registry = new UIPresentationBackendRegistry();
            var sink = new RecordingFailureSink();
            var factory = new UIPresentationSurfaceFactory(registry, sink);
            var host = new GameObject("FactoryHost", typeof(RectTransform));
            var profile = CreateConfig<UIPresentationProfile>();
            var config = CreateConfig<TestConfig>();
            try
            {
                UIPresentationKey backendKey = UIPresentationKey.Create("acme.ui.presentation.backend.factory");
                var backend = new TestBackend(
                    backendKey,
                    UIPresentationKeySet.Create(
                        UIPresentationCapabilityKeys.ViewportIsolation));
                registry.Register(backend);
                SetField(profile, "profileId", "cyclone-games.ui.profile.factory");
                SetField(profile, "backendKey", backendKey.Value);
                SetField(
                    profile,
                    "requiredCapabilityKeys",
                    new[] { UIPresentationCapabilityKeys.ViewportIsolation.Value });
                SetField(profile, "optInCapabilityKeys", Array.Empty<string>());
                SetField(profile, "backendConfig", config);

                UIPresentationSurfaceSpec spec = CreateSpec(
                    (RectTransform)host.transform,
                    profile);
                UIPresentationSurfaceResult created = factory.CreateSurface(in spec);
                Assert.That(created.Succeeded, Is.True);
                Assert.That(backend.ValidateCalls, Is.EqualTo(1));
                Assert.That(factory.ActivateSurface(in spec, created.Surface).Succeeded, Is.True);
                Assert.That(
                    factory.ActivateSurface(in spec, null).Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.InvalidRequest));

                UIPresentationSurfaceSpec missingProfileSpec = CreateSpec(
                    (RectTransform)host.transform,
                    null);
                UIPresentationSurfaceResult missingProfile =
                    factory.CreateSurface(in missingProfileSpec);
                Assert.That(
                    missingProfile.Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.UnknownProfile));

                SetField(profile, "backendKey", "acme.ui.presentation.backend.unknown");
                UIPresentationSurfaceResult unknownBackend =
                    factory.CreateSurface(in spec);
                Assert.That(
                    unknownBackend.Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.UnknownBackend));

                SetField(profile, "backendKey", backendKey.Value);
                SetField(
                    profile,
                    "requiredCapabilityKeys",
                    new[] { UIPresentationCapabilityKeys.PauseControl.Value });
                UIPresentationSurfaceResult missingCapability =
                    factory.CreateSurface(in spec);
                Assert.That(
                    missingCapability.Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.MissingRequiredCapability));

                SetField(
                    profile,
                    "requiredCapabilityKeys",
                    new[] { UIPresentationCapabilityKeys.ViewportIsolation.Value });
                config.Valid = false;
                Assert.That(
                    factory.CreateSurface(in spec).Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.InvalidConfiguration));
                config.Valid = true;
                backend.RejectValidation = true;
                Assert.That(
                    factory.CreateSurface(in spec).Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.Unsupported));
                backend.RejectValidation = false;
                backend.RejectCreate = true;
                Assert.That(
                    factory.CreateSurface(in spec).Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.BudgetRejected));

                Assert.That(sink.Reports.Count, Is.GreaterThanOrEqualTo(7));
                UIPresentationFailureReport report = sink.Reports[0];
                Assert.That(report.WindowId, Is.EqualTo("window.test"));
                Assert.That(report.ProfileId, Is.EqualTo("cyclone-games.ui.profile.factory"));
                Assert.That(report.BackendKey, Is.EqualTo(backendKey));
                Assert.That(report.SlotId, Is.EqualTo("slot.test"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(profile);
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Factory_CameraStackRoutingOptInRequiresDeclaredBackendCapability()
        {
            var sink = new RecordingFailureSink();
            var host = new GameObject("RoutingFactoryHost", typeof(RectTransform));
            var profile = CreateConfig<UIPresentationProfile>();
            var config = CreateConfig<TestConfig>();
            try
            {
                SetField(profile, "profileId", "cyclone-games.ui.profile.camera-stack");
                SetField(profile, "backendKey", "acme.ui.presentation.backend.camera-stack");
                SetField(
                    profile,
                    "requiredCapabilityKeys",
                    new[] { UIPresentationCapabilityKeys.ViewportIsolation.Value });
                SetField(
                    profile,
                    "optInCapabilityKeys",
                    new[] { UIPresentationCapabilityKeys.CameraStackRouting.Value });
                SetField(profile, "backendConfig", config);

                var registry = new UIPresentationBackendRegistry();
                UIPresentationKey backendKey = UIPresentationKey.Create(
                    "acme.ui.presentation.backend.camera-stack");
                var backend = new TestBackend(
                    backendKey,
                    UIPresentationKeySet.Create(
                        UIPresentationCapabilityKeys.ViewportIsolation));
                Assert.That(registry.Register(backend).Succeeded, Is.True);
                var factory = new UIPresentationSurfaceFactory(registry, sink);
                UIPresentationSurfaceSpec spec = CreateSpec(
                    (RectTransform)host.transform,
                    profile);

                UIPresentationSurfaceResult missing = factory.CreateSurface(in spec);
                Assert.That(missing.Succeeded, Is.False);
                Assert.That(
                    missing.Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.MissingRequiredCapability));
                Assert.That(backend.ValidateCalls, Is.Zero);
                Assert.That(sink.Reports.Count, Is.EqualTo(1));

                var declaredRegistry = new UIPresentationBackendRegistry();
                var declaredBackend = new TestBackend(
                    backendKey,
                    UIPresentationKeySet.Create(
                        UIPresentationCapabilityKeys.ViewportIsolation,
                        UIPresentationCapabilityKeys.CameraStackRouting));
                Assert.That(declaredRegistry.Register(declaredBackend).Succeeded, Is.True);
                var declaredFactory = new UIPresentationSurfaceFactory(
                    declaredRegistry,
                    sink);
                UIPresentationSurfaceResult created =
                    declaredFactory.CreateSurface(in spec);
                Assert.That(created.Succeeded, Is.True);
                Assert.That(declaredBackend.ValidateCalls, Is.EqualTo(1));
                Assert.That(
                    declaredBackend.LastRequest.RequiredCapabilities.Contains(
                        UIPresentationCapabilityKeys.CameraStackRouting),
                    Is.True);
                Assert.That(
                    created.Surface.Capabilities.Contains(
                        UIPresentationCapabilityKeys.CameraStackRouting),
                    Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(profile);
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private sealed class TestConfig : UIPresentationBackendConfig
        {
            public bool Valid = true;
            public int ValidateCalls;
            public UIPresentationParameterSet Parameters =
                UIPresentationParameterSet.Empty;

            public override UIPresentationResult Validate()
            {
                ValidateCalls++;
                return Valid
                    ? UIPresentationResult.Success
                    : UIPresentationResult.Fail(
                        UIPresentationErrorKeys.InvalidConfiguration,
                        "test config invalid");
            }

            public override UIPresentationParameterSet CollectParameters()
            {
                return Parameters;
            }
        }

        private sealed class TestBackend : IUIPresentationBackend
        {
            public TestBackend(
                UIPresentationKey key,
                UIPresentationKeySet capabilities)
            {
                BackendKey = key;
                DeclaredCapabilities = capabilities;
            }

            public UIPresentationKey BackendKey { get; }

            public UIPresentationKeySet DeclaredCapabilities { get; }

            public int ValidateCalls { get; private set; }

            public bool RejectValidation { get; set; }

            public bool RejectCreate { get; set; }

            public UIPresentationRequest LastRequest { get; private set; }

            public UIPresentationResult ValidateConfiguration(
                in UIPresentationRequest request,
                IUIPresentationBackendConfig config)
            {
                ValidateCalls++;
                if (RejectValidation)
                {
                    return UIPresentationResult.Fail(
                        UIPresentationErrorKeys.Unsupported,
                        "validation rejected");
                }

                return config == null
                    ? UIPresentationResult.Fail(
                        UIPresentationErrorKeys.InvalidConfiguration,
                        "config required")
                    : config.Validate();
            }

            public UIPresentationSurfaceResult CreateSurface(
                in UIPresentationRequest request,
                IUIPresentationBackendConfig config)
            {
                LastRequest = request;
                if (RejectCreate)
                {
                    return UIPresentationSurfaceResult.Fail(
                        new UIPresentationFailure(
                            UIPresentationErrorKeys.BudgetRejected,
                            "create rejected"));
                }

                return UIPresentationSurfaceResult.Success(
                    new TestSurface(
                        request.SlotId,
                        DeclaredCapabilities));
            }
        }

        private sealed class TestSurface
            : IUIPresentationSurface,
              IUIPresentationPointerSurface,
              IUIPresentationDiagnosticsSurface
        {
            private readonly UIPresentationKeySet capabilities;
            private IUIPresentationPointerListener listener;
            private UIPresentationSurfaceStatus status =
                UIPresentationSurfaceStatus.Inactive;
            private UIPresentationTargetToken lastTarget;

            public TestSurface(
                string slotId,
                UIPresentationKeySet capabilities)
            {
                SlotId = slotId;
                this.capabilities = capabilities;
            }

            public string SlotId { get; }

            public UIPresentationSurfaceStatus Status => status;

            public UIPresentationKeySet Capabilities => capabilities;

            public UIPresentationResult Activate()
            {
                status = UIPresentationSurfaceStatus.Active;
                return UIPresentationResult.Success;
            }

            public void Release()
            {
                status = UIPresentationSurfaceStatus.Inactive;
            }

            public void Dispose()
            {
                status = UIPresentationSurfaceStatus.Disposed;
            }

            public bool HandlePointerEvent(
                in UIPresentationPointerEvent pointerEvent)
            {
                if (status != UIPresentationSurfaceStatus.Active
                    || pointerEvent.Phase != UIPresentationPointerKeys.PhaseClick
                    || !pointerEvent.Target.IsValid)
                {
                    return false;
                }

                lastTarget = pointerEvent.Target;
                listener?.OnPresentationPointerEvent(in pointerEvent);
                return true;
            }

            public void SetPointerListener(IUIPresentationPointerListener value)
            {
                listener = value;
            }

            public UIPresentationSurfaceDiagnostics GetDiagnostics()
            {
                return new UIPresentationSurfaceDiagnostics(
                    SlotId,
                    status,
                    capabilities,
                    true,
                    false,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    lastTarget,
                    UIPresentationKey.None);
            }
        }

        private sealed class RecordingFailureSink : IUIPresentationFailureSink
        {
            public readonly List<UIPresentationFailureReport> Reports =
                new List<UIPresentationFailureReport>();

            public void Report(in UIPresentationFailureReport report)
            {
                Reports.Add(report);
            }
        }

        private static T CreateConfig<T>()
            where T : ScriptableObject
        {
            return ScriptableObject.CreateInstance<T>();
        }

        private static void SetField(UnityEngine.Object target, string name, object value)
        {
            var serialized = new UnityEditor.SerializedObject(target);
            var property = serialized.FindProperty(name);
            Assert.That(property, Is.Not.Null, name);
            if (value is string text)
            {
                property.stringValue = text;
            }
            else if (value is string[] array)
            {
                property.arraySize = array.Length;
                for (int index = 0; index < array.Length; index++)
                {
                    property.GetArrayElementAtIndex(index).stringValue = array[index];
                }
            }
            else if (value is UnityEngine.Object reference)
            {
                property.objectReferenceValue = reference;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static UIPresentationSurfaceSpec CreateSpec(
            RectTransform hostRoot,
            UIPresentationProfile profile)
        {
            return new UIPresentationSurfaceSpec(
                "window.test",
                profile,
                "slot.test",
                hostRoot,
                new UIPresentationViewportSize(512, 288, 24),
                31,
                new UIPresentationRefreshPolicy(
                    UIPresentationRefreshModeKeys.Continuous,
                    1),
                UIPresentationKeySet.Create(
                    UIPresentationCapabilityKeys.ViewportIsolation));
        }
    }
}
