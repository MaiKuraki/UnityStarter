using System;
using System.Threading;
using CycloneGames.UIFramework.Presentation;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    public sealed class StagePreviewContentSession
        : IUIPresentationContentSession
    {
        private const string DisposedDetail =
            "Sample stage content session has been released.";
        private const string InvalidMountDetail =
            "Sample stage content mount requires a valid anchor and role.";
        private const string ThreadViolationDetail =
            "Sample stage content session requires the Unity main thread.";

        private readonly int mainThreadId;
        private GameObject root;
        private bool mounted;
        private bool paused;
        private bool released;

        public StagePreviewContentSession(string contentId, GameObject root)
        {
            ContentId = contentId ?? string.Empty;
            this.root = root
                ?? throw new ArgumentNullException(nameof(root));
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        public string ContentId { get; }

        public bool IsMounted => mounted && !released;

        public bool IsReleased => released;

        public bool IsPaused => paused && !released;

        public GameObject Root => released ? null : root;

        public UIPresentationResult Mount(
            Transform anchor,
            UIPresentationKey role)
        {
            EnsureMainThread();
            if (released)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Disposed,
                    DisposedDetail);
            }

            if (anchor == null || !role.IsValid)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidRequest,
                    InvalidMountDetail);
            }

            GameObject current = Root;
            if (current == null)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    "Sample stage content root is unavailable.");
            }

            current.transform.SetParent(anchor, false);
            mounted = true;
            return UIPresentationResult.Success;
        }

        public UIPresentationResult SetPaused(bool value)
        {
            EnsureMainThread();
            if (released)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Disposed,
                    DisposedDetail);
            }

            paused = value;
            GameObject current = Root;
            if (current != null && current.activeSelf == paused)
            {
                current.SetActive(!paused);
            }

            return UIPresentationResult.Success;
        }

        public UIPresentationResult Unmount()
        {
            EnsureMainThread();
            if (released)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Disposed,
                    DisposedDetail);
            }

            if (mounted)
            {
                mounted = false;
                GameObject current = Root;
                if (current != null)
                {
                    current.transform.SetParent(null, false);
                }
            }

            return UIPresentationResult.Success;
        }

        public void Release()
        {
            EnsureMainThread();
            if (released)
            {
                return;
            }

            released = true;
            mounted = false;
            paused = false;
            GameObject current = root;
            root = null;
            if (current != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(current);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(current);
                }
            }
        }

        public void Dispose()
        {
            Release();
        }

        private void EnsureMainThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != mainThreadId)
            {
                throw new InvalidOperationException(ThreadViolationDetail);
            }
        }
    }
}
