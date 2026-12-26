using System;
using System.Collections.Generic;
using System.Threading;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.UIFramework.Tests.Editor.Presentation
{
    public sealed class UIPresentationCompositionContractTests
    {
        [Test]
        public void Requests_TokenAndPointerEvent_ValidateOpenInputs()
        {
            var go = new GameObject("UIPresentationContractTest", typeof(RectTransform));
            try
            {
                var host = (RectTransform)go.transform;
                UIPresentationKeySet required = UIPresentationKeySet.Create(
                    UIPresentationCapabilityKeys.ViewportIsolation);
                var request = new UIPresentationRequest(
                    "cyclone-games.ui.profile.test",
                    "cyclone-games.ui.stage.test",
                    host,
                    new UIPresentationViewportSize(512, 288, 24),
                    31,
                    new UIPresentationRefreshPolicy(UIPresentationRefreshModeKeys.Continuous, 1),
                    required);
                Assert.That(request.TryValidate(out UIPresentationFailure failure), Is.True);
                Assert.That(failure.IsFailure, Is.False);
                Assert.That(request.ProfileId, Is.EqualTo("cyclone-games.ui.profile.test"));
                Assert.That(request.RequiredCapabilities, Is.EqualTo(required));

                var invalid = new UIPresentationRequest(
                    string.Empty,
                    "cyclone-games.ui.stage.test",
                    host,
                    new UIPresentationViewportSize(512, 288, 24),
                    31,
                    new UIPresentationRefreshPolicy(UIPresentationRefreshModeKeys.Continuous, 1),
                    UIPresentationKeySet.Empty);
                Assert.That(invalid.TryValidate(out UIPresentationFailure invalidFailure), Is.False);
                Assert.That(invalidFailure.ErrorKey, Is.EqualTo(UIPresentationErrorKeys.InvalidRequest));

                var composition = new UIPresentationCompositionRequest(
                    host,
                    new UIPresentationViewportSize(1024, 576, 24),
                    UIPresentationKeySet.Create(UIPresentationFeatureKeys.FullScreenComposition),
                    UIPresentationParameterSet.Empty,
                    new UIPresentationRefreshPolicy(UIPresentationRefreshModeKeys.DirtyFrame, 2),
                    "default");
                Assert.That(composition.Validate().Succeeded, Is.True);
                Assert.That(
                    new UIPresentationCompositionRequest(
                        host,
                        new UIPresentationViewportSize(1024, 576, 24),
                        UIPresentationKeySet.Empty,
                        UIPresentationParameterSet.Empty,
                        new UIPresentationRefreshPolicy(UIPresentationRefreshModeKeys.DirtyFrame, 2),
                        "  bad").Validate().Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.InvalidConfiguration));

                var token = new UIPresentationTargetToken(42UL);
                Assert.That(token.IsValid, Is.True);
                Assert.That(token == new UIPresentationTargetToken(42UL), Is.True);
                Assert.That(UIPresentationTargetToken.None.IsValid, Is.False);

                var pointerEvent = new UIPresentationPointerEvent(
                    0,
                    UIPresentationPointerKeys.PhaseDrag,
                    UIPresentationPointerKeys.ButtonPrimary,
                    token,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.1f, 0f),
                    0f,
                    false);
                Assert.That(pointerEvent.IsValid, Is.True);
                Assert.That(pointerEvent.Target, Is.EqualTo(token));
                Assert.That(pointerEvent.Phase, Is.EqualTo(UIPresentationPointerKeys.PhaseDrag));
                Assert.That(pointerEvent.NormalizedDelta.x, Is.EqualTo(0.1f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PublicSurface_IsMinimalAndOptionalCapabilitiesAreSeparate()
        {
            Type surface = typeof(IUIPresentationSurface);
            Assert.That(surface.GetInterfaces(), Does.Contain(typeof(IDisposable)));
            Assert.That(surface.GetProperty("SlotId"), Is.Not.Null);
            Assert.That(surface.GetProperty("Status"), Is.Not.Null);
            Assert.That(surface.GetProperty("Capabilities"), Is.Not.Null);
            Assert.That(surface.GetMethod("Activate"), Is.Not.Null);
            Assert.That(surface.GetMethod("Release"), Is.Not.Null);
            Assert.That(surface.GetProperty("IsPaused"), Is.Null);
            Assert.That(surface.GetProperty("RefreshCount"), Is.Null);
            Assert.That(surface.GetMethod("AttachVisual"), Is.Null);
            Assert.That(surface.GetMethod("HandlePointerClick"), Is.Null);

            Assert.That(typeof(IUIPresentationPauseSurface).IsInterface, Is.True);
            Assert.That(typeof(IUIPresentationPointerSurface).IsInterface, Is.True);
            Assert.That(typeof(IUIPresentationVisualMountSurface).IsInterface, Is.True);
            Assert.That(typeof(IUIPresentationDiagnosticsSurface).IsInterface, Is.True);

            Type handle = typeof(CycloneGames.UIFramework.Presentation.Composition.IUIPresentationCompositionHandle);
            Assert.That(handle.GetProperty("ViewportRoot"), Is.Not.Null);
            Assert.That(handle.GetProperty("ContentRoot"), Is.Not.Null);
            Assert.That(handle.GetMethod("SetVisible"), Is.Null);
            Assert.That(handle.GetMethod("RequestRedraw"), Is.Null);
            Assert.That(handle.GetMethod("RotateVisual"), Is.Null);
        }

        private sealed class TestHost : IUIPresentationCompositionHost
        {
            public TestHost(bool available = true)
            {
                IsAvailable = available;
            }

            public bool IsAvailable { get; set; }

            public int ActiveHandleCount { get; private set; }

            public int MaxActiveHandles { get; set; } = 2;

            public bool SupportsResult { get; set; } = true;

            public int CreateCalls { get; private set; }

            internal void NotifyReleased()
            {
                if (ActiveHandleCount > 0)
                {
                    ActiveHandleCount--;
                }
            }

            public bool Supports(in UIPresentationCompositionRequest request)
            {
                return SupportsResult;
            }

            public UIPresentationCompositionHandleResult CreateHandle(
                in UIPresentationCompositionRequest request)
            {
                CreateCalls++;
                if (ActiveHandleCount >= MaxActiveHandles)
                {
                    return UIPresentationCompositionHandleResult.Fail(
                        new UIPresentationFailure(
                            UIPresentationErrorKeys.BudgetRejected,
                            "budget"));
                }

                ActiveHandleCount++;
                return UIPresentationCompositionHandleResult.Success(
                    new TestHandle(this, request.Viewport));
            }
        }

        private sealed class TestHandle
            : IUIPresentationCompositionHandle,
              IUIPresentationCompositionVisibilityControl,
              IUIPresentationCompositionRefreshControl,
              IUIPresentationCompositionRotationControl
        {
            private readonly TestHost host;

            public TestHandle(
                TestHost host,
                UIPresentationViewportSize viewport)
            {
                this.host = host;
                Viewport = viewport;
            }

            public bool IsActive { get; private set; } = true;

            public RectTransform ViewportRoot => null;

            public Transform ContentRoot => null;

            public UIPresentationViewportSize Viewport { get; }

            public bool Disposed { get; private set; }

            public bool Visible { get; private set; } = true;

            public bool Paused { get; private set; }

            public int RedrawCount { get; private set; }

            public bool RotateResult { get; set; } = true;

            public void SetVisible(bool visible)
            {
                Visible = visible;
            }

            public void SetPaused(bool paused)
            {
                Paused = paused;
            }

            public void RequestRedraw()
            {
                RedrawCount++;
            }

            public bool RotateVisual(float yawDegrees)
            {
                return RotateResult && yawDegrees != 0f;
            }

            public void Release()
            {
                Dispose();
            }

            public void Dispose()
            {
                if (Disposed)
                {
                    return;
                }

                Disposed = true;
                IsActive = false;
                host.NotifyReleased();
            }
        }

        private sealed class TestCompositionConfig
            : UIPresentationCompositionConfig
        {
            public bool AllowParameters;
            public UIPresentationParameterSet Parameters =
                UIPresentationParameterSet.Empty;

            public override UIPresentationResult Validate()
            {
                return base.Validate();
            }

            public override UIPresentationParameterSet CollectParameters()
            {
                return AllowParameters ? Parameters : base.CollectParameters();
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

        [Test]
        public void CompositionBackend_ValidatesFeaturesParametersAndHost()
        {
            var host = new TestHost();
            var backend = new UIPresentationCompositionBackend(host);
            var config = CreateConfig<TestCompositionConfig>();
            var requestHost = new GameObject("CompositionHost", typeof(RectTransform));
            try
            {
                Assert.That(backend.BackendKey, Is.EqualTo(UIPresentationBackendKeys.FullScreenComposition));
                config.AllowParameters = true;
                UIPresentationParameterSet parameters = UIPresentationParameterSet.Create(
                    new UIPresentationParameterEntry(
                        UIPresentationKey.Create("cyclone-games.ui.presentation.parameter.test"),
                        UIPresentationParameterValue.FromFloat(1f)));
                config.Parameters = parameters;
                var request = new UIPresentationRequest(
                    "cyclone-games.ui.profile.composition",
                    "slot.composition",
                    (RectTransform)requestHost.transform,
                    new UIPresentationViewportSize(1024, 576, 24),
                    0,
                    new UIPresentationRefreshPolicy(UIPresentationRefreshModeKeys.DirtyFrame, 2),
                    UIPresentationKeySet.Create(
                        UIPresentationCapabilityKeys.FullScreenComposition,
                        UIPresentationCapabilityKeys.DepthInterleaving));
                Assert.That(backend.ValidateConfiguration(in request, config).Succeeded, Is.True);
                Assert.That(
                    backend.CreateSurface(in request, config).Succeeded,
                    Is.True);

                UIPresentationRequest missingComposition = new UIPresentationRequest(
                    "cyclone-games.ui.profile.composition",
                    "slot.composition",
                    (RectTransform)requestHost.transform,
                    new UIPresentationViewportSize(1024, 576, 24),
                    0,
                    new UIPresentationRefreshPolicy(UIPresentationRefreshModeKeys.DirtyFrame, 2),
                    UIPresentationKeySet.Create(
                        UIPresentationCapabilityKeys.ViewportIsolation));
                Assert.That(
                    backend.ValidateConfiguration(in missingComposition, config).Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.MissingRequiredCapability));

                UIPresentationRequest shallowDepth = new UIPresentationRequest(
                    "cyclone-games.ui.profile.composition",
                    "slot.composition",
                    (RectTransform)requestHost.transform,
                    new UIPresentationViewportSize(1024, 576, 16),
                    0,
                    new UIPresentationRefreshPolicy(UIPresentationRefreshModeKeys.DirtyFrame, 2),
                    UIPresentationKeySet.Create(
                        UIPresentationCapabilityKeys.FullScreenComposition,
                        UIPresentationCapabilityKeys.DepthInterleaving));
                Assert.That(
                    backend.ValidateConfiguration(in shallowDepth, config).Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.InvalidConfiguration));

                host.IsAvailable = false;
                Assert.That(
                    backend.ValidateConfiguration(in request, config).Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.ResourceUnavailable));
                host.IsAvailable = true;
                host.SupportsResult = false;
                Assert.That(
                    backend.ValidateConfiguration(in request, config).Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.Unsupported));

                Assert.That(
                    backend.ValidateConfiguration(in request, null).Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.InvalidConfiguration));
                config.AllowParameters = false;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(requestHost);
            }
        }

        [Test]
        public void CompositionSurface_ForwardsOptionalControlsAndPointer()
        {
            var host = new TestHost();
            var backend = new UIPresentationCompositionBackend(host);
            var config = CreateConfig<UIPresentationCompositionConfig>();
            var hostGo = new GameObject("CompositionSurfaceHost", typeof(RectTransform));
            var listener = new TestPointerListener();
            try
            {
                var request = new UIPresentationRequest(
                    "cyclone-games.ui.profile.composition",
                    "slot.composition",
                    (RectTransform)hostGo.transform,
                    new UIPresentationViewportSize(1024, 576, 24),
                    0,
                    new UIPresentationRefreshPolicy(UIPresentationRefreshModeKeys.DirtyFrame, 2),
                    UIPresentationKeySet.Create(
                        UIPresentationCapabilityKeys.FullScreenComposition));
                UIPresentationSurfaceResult created =
                    backend.CreateSurface(in request, config);
                Assert.That(created.Succeeded, Is.True);
                IUIPresentationSurface surface = created.Surface;
                Assert.That(created.Surface is IUIPresentationPauseSurface, Is.True);
                Assert.That(created.Surface is IUIPresentationVisualMountSurface, Is.False);
                Assert.That(surface.Activate().Succeeded, Is.True);

                var visibility = (IUIPresentationVisibilitySurface)surface;
                var pause = (IUIPresentationPauseSurface)surface;
                var refresh = (IUIPresentationRefreshSurface)surface;
                var rotation = (IUIPresentationVisualRotationSurface)surface;
                var pointer = (IUIPresentationPointerSurface)surface;
                var diagnostics = (IUIPresentationDiagnosticsSurface)surface;
                visibility.SetHostVisible(false);
                Assert.That(visibility.IsHostVisible, Is.False);
                pause.SetPaused(true);
                Assert.That(pause.IsPaused, Is.True);
                refresh.RequestRedraw();
                Assert.That(refresh.RedrawRequestCount, Is.EqualTo(1));
                Assert.That(rotation.RotateVisual(15f), Is.True);
                Assert.That(rotation.RotateVisual(0f), Is.False);

                pointer.SetPointerListener(listener);
                var pointerEvent = new UIPresentationPointerEvent(
                    0,
                    UIPresentationPointerKeys.PhaseClick,
                    UIPresentationPointerKeys.ButtonPrimary,
                    new UIPresentationTargetToken(7UL),
                    new Vector2(0.5f, 0.5f),
                    default,
                    0f,
                    false);
                Assert.That(pointer.HandlePointerEvent(in pointerEvent), Is.True);
                Assert.That(listener.Events.Count, Is.EqualTo(1));
                Assert.That(pointer.HandlePointerEvent(in pointerEvent), Is.True);
                Assert.That(listener.Events.Count, Is.EqualTo(2));
                UIPresentationSurfaceDiagnostics snapshot = diagnostics.GetDiagnostics();
                Assert.That(snapshot.ClickCount, Is.EqualTo(2));
                Assert.That(snapshot.LastTarget, Is.EqualTo(new UIPresentationTargetToken(7UL)));
                Assert.That(snapshot.Status, Is.EqualTo(UIPresentationSurfaceStatus.Active));

                surface.Release();
                Assert.That(surface.Status, Is.EqualTo(UIPresentationSurfaceStatus.Inactive));
                surface.Dispose();
                Assert.That(surface.Status, Is.EqualTo(UIPresentationSurfaceStatus.Disposed));
                Assert.That(surface.Activate().Failure.ErrorKey, Is.EqualTo(UIPresentationErrorKeys.Disposed));
                Assert.That(host.ActiveHandleCount, Is.EqualTo(0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        private sealed class TestPointerListener : IUIPresentationPointerListener
        {
            public readonly List<UIPresentationPointerEvent> Events =
                new List<UIPresentationPointerEvent>();

            public void OnPresentationPointerEvent(
                in UIPresentationPointerEvent pointerEvent)
            {
                Events.Add(pointerEvent);
            }
        }
    }
}
