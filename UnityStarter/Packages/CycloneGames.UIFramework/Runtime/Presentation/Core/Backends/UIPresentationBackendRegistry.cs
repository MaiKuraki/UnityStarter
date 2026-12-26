using System;
using System.Collections.Generic;
using System.Threading;

namespace CycloneGames.UIFramework.Presentation
{
    public sealed class UIPresentationBackendRegistry
    {
        private const string NullBackendDetail =
            "Presentation backend is required.";
        private const string InvalidKeyDetail =
            "Presentation backend key must be a canonical presentation key.";
        private const string DuplicateKeyDetail =
            "Presentation backend key is already registered.";
        private const string DisposedDetail =
            "Presentation backend registry has been cleared.";
        private const string ThreadViolationDetail =
            "Presentation backend registry requires the Unity main thread.";
        private const string MissingCapabilityDetail =
            "Presentation backend does not declare all required capabilities.";

        private readonly Dictionary<UIPresentationKey, IUIPresentationBackend> backends =
            new Dictionary<UIPresentationKey, IUIPresentationBackend>();
        private readonly int mainThreadId;
        private bool cleared;

        public UIPresentationBackendRegistry()
        {
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        public UIPresentationResult Register(IUIPresentationBackend backend)
        {
            if (!IsMainThread())
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.ThreadViolation,
                    ThreadViolationDetail);
            }

            if (cleared)
            {
                return DisposedResult();
            }

            if (backend == null)
            {
                return InvalidRequestResult(NullBackendDetail);
            }

            UIPresentationKey backendKey = backend.BackendKey;
            if (!backendKey.IsValid)
            {
                return InvalidRequestResult(InvalidKeyDetail);
            }

            if (backends.ContainsKey(backendKey))
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.BackendAlreadyRegistered,
                    DuplicateKeyDetail);
            }

            backends.Add(backendKey, backend);
            return UIPresentationResult.Success;
        }

        public bool TryGet(
            UIPresentationKey backendKey,
            out IUIPresentationBackend backend)
        {
            backend = null;
            if (!IsMainThread() || cleared || !backendKey.IsValid)
            {
                return false;
            }

            return backends.TryGetValue(backendKey, out backend);
        }

        public UIPresentationResult Negotiate(
            IUIPresentationBackend backend,
            UIPresentationKeySet required)
        {
            if (!IsMainThread())
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.ThreadViolation,
                    ThreadViolationDetail);
            }

            if (cleared)
            {
                return DisposedResult();
            }

            if (backend == null)
            {
                return InvalidRequestResult(NullBackendDetail);
            }

            UIPresentationKeySet missing =
                required.MissingFrom(backend.DeclaredCapabilities);
            if (!missing.IsEmpty)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.MissingRequiredCapability,
                    MissingCapabilityDetail);
            }

            return UIPresentationResult.Success;
        }

        public void Clear()
        {
            if (!IsMainThread())
            {
                throw new InvalidOperationException(ThreadViolationDetail);
            }

            if (cleared)
            {
                return;
            }

            cleared = true;
            backends.Clear();
        }

        private bool IsMainThread()
        {
            return Thread.CurrentThread.ManagedThreadId == mainThreadId;
        }

        private static UIPresentationResult DisposedResult()
        {
            return UIPresentationResult.Fail(
                UIPresentationErrorKeys.Disposed,
                DisposedDetail);
        }

        private static UIPresentationResult InvalidRequestResult(string detail)
        {
            return UIPresentationResult.Fail(
                UIPresentationErrorKeys.InvalidRequest,
                detail);
        }
    }
}
