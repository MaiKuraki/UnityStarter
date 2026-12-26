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
    public sealed class UIPresentationBackendRegistryTests
    {
        [Test]
        public void Registry_RegistersNegotiatesAndClearsTerminally()
        {
            var registry = new UIPresentationBackendRegistry();
            UIPresentationKey key = UIPresentationKey.Create("acme.ui.presentation.backend.test");
            var backend = new TestBackend(
                key,
                UIPresentationKeySet.Create(
                    UIPresentationCapabilityKeys.ViewportIsolation));
            Assert.That(registry.Register(backend).Succeeded, Is.True);
            Assert.That(
                registry.Register(backend).Failure.ErrorKey,
                Is.EqualTo(UIPresentationErrorKeys.BackendAlreadyRegistered));
            Assert.That(
                registry.Register(new TestBackend(UIPresentationKey.None, UIPresentationKeySet.Empty))
                    .Failure.ErrorKey,
                Is.EqualTo(UIPresentationErrorKeys.InvalidRequest));
            Assert.That(registry.TryGet(key, out IUIPresentationBackend found), Is.True);
            Assert.That(found, Is.SameAs(backend));
            Assert.That(
                registry.Negotiate(
                    backend,
                    UIPresentationKeySet.Create(
                        UIPresentationCapabilityKeys.ViewportIsolation,
                        UIPresentationCapabilityKeys.PauseControl))
                    .Failure.ErrorKey,
                Is.EqualTo(UIPresentationErrorKeys.MissingRequiredCapability));
            Assert.That(
                registry.Negotiate(
                    backend,
                    UIPresentationKeySet.Create(
                        UIPresentationCapabilityKeys.ViewportIsolation))
                    .Succeeded,
                Is.True);

            registry.Clear();
            Assert.That(
                registry.Register(backend).Failure.ErrorKey,
                Is.EqualTo(UIPresentationErrorKeys.Disposed));
            Assert.That(registry.TryGet(key, out _), Is.False);
        }

        [Test]
        public void Registry_OffMainThreadFailsWithoutStateChange()
        {
            var registry = new UIPresentationBackendRegistry();
            UIPresentationKey key = UIPresentationKey.Create("acme.ui.presentation.backend.thread");
            var backend = new TestBackend(key, UIPresentationKeySet.Empty);
            UIPresentationResult result = default;
            var thread = new Thread(() => result = registry.Register(backend));
            thread.Start();
            thread.Join();
            Assert.That(result.Failure.ErrorKey, Is.EqualTo(UIPresentationErrorKeys.ThreadViolation));
            Assert.That(registry.TryGet(key, out _), Is.False);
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
    }
}
