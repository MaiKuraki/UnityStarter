using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    internal interface IUI3DStageActivationClient
    {
        bool TryGrantQueuedActivation();
    }

    public sealed class UI3DStagePool
    {
        private readonly Dictionary<UI3DStageTextureTier, List<RenderTexture>> idleByTier =
            new Dictionary<UI3DStageTextureTier, List<RenderTexture>>();
        private readonly Dictionary<string, StageBudget> budgets =
            new Dictionary<string, StageBudget>(StringComparer.Ordinal);
        private readonly List<RenderTexture> liveTextures =
            new List<RenderTexture>();
        private readonly int mainThreadId;
        private bool disposed;
        private int createdTextureCount;
        private int reusedTextureCount;
        private int destroyedTextureCount;
        private int activeLeaseCount;
        private int idleTextureCount;
        private int rejectedCount;
        private int queuedRequestCount;
        private int pendingCount;
        private int grantedFromQueueCount;

        public UI3DStagePool()
        {
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        private sealed class StageBudget
        {
            public int activeCount;
            public Queue<IUI3DStageActivationClient> pending;
        }

        public bool IsDisposed => disposed;

        public int ActiveLeaseCount => activeLeaseCount;

        public int IdleTextureCount => idleTextureCount;

        public int PendingCount => pendingCount;

        public int CreatedTextureCount => createdTextureCount;

        public int ReusedTextureCount => reusedTextureCount;

        public int DestroyedTextureCount => destroyedTextureCount;

        public int RejectedCount => rejectedCount;

        public int QueuedRequestCount => queuedRequestCount;

        public int GrantedFromQueueCount => grantedFromQueueCount;

        internal UI3DStageActivationStatus RequestActivation(
            IUI3DStageActivationClient client,
            string stageKey,
            int maxActiveInstances,
            UI3DStageOverflowPolicy overflowPolicy)
        {
            EnsureMainThread();
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(UI3DStagePool));
            }

            if (client == null)
            {
                throw new ArgumentNullException(nameof(client));
            }

            if (string.IsNullOrEmpty(stageKey))
            {
                throw new ArgumentException(
                    "A stage key is required for activation admission.",
                    nameof(stageKey));
            }

            StageBudget budget;
            if (!budgets.TryGetValue(stageKey, out budget))
            {
                budget = new StageBudget();
                budgets.Add(stageKey, budget);
            }

            if (budget.activeCount < maxActiveInstances)
            {
                budget.activeCount++;
                activeLeaseCount++;
                return UI3DStageActivationStatus.Active;
            }

            if (overflowPolicy == UI3DStageOverflowPolicy.Queue)
            {
                if (budget.pending == null)
                {
                    budget.pending = new Queue<IUI3DStageActivationClient>(
                        maxActiveInstances + 1);
                }

                if (!budget.pending.Contains(client))
                {
                    budget.pending.Enqueue(client);
                    pendingCount++;
                    queuedRequestCount++;
                }

                return UI3DStageActivationStatus.Queued;
            }

            rejectedCount++;
            return UI3DStageActivationStatus.Rejected;
        }

        internal void CompleteRelease(
            IUI3DStageActivationClient client,
            string stageKey)
        {
            if (disposed || string.IsNullOrEmpty(stageKey))
            {
                return;
            }

            StageBudget budget;
            if (!budgets.TryGetValue(stageKey, out budget))
            {
                return;
            }

            if (budget.activeCount > 0)
            {
                budget.activeCount--;
                if (activeLeaseCount > 0)
                {
                    activeLeaseCount--;
                }
            }

            if (budget.pending == null)
            {
                return;
            }

            while (budget.pending.Count > 0)
            {
                IUI3DStageActivationClient next = budget.pending.Dequeue();
                pendingCount--;
                if (next == null)
                {
                    continue;
                }

                budget.activeCount++;
                activeLeaseCount++;
                if (next.TryGrantQueuedActivation())
                {
                    grantedFromQueueCount++;
                    return;
                }

                budget.activeCount--;
                activeLeaseCount--;
            }
        }

        internal void CancelPending(IUI3DStageActivationClient client)
        {
            if (disposed || client == null)
            {
                return;
            }

            foreach (StageBudget budget in budgets.Values)
            {
                Queue<IUI3DStageActivationClient> pending = budget.pending;
                if (pending == null || pending.Count == 0)
                {
                    continue;
                }

                int remaining = pending.Count;
                bool removed = false;
                for (int index = 0; index < remaining; index++)
                {
                    IUI3DStageActivationClient candidate = pending.Dequeue();
                    if (ReferenceEquals(candidate, client))
                    {
                        removed = true;
                        pendingCount--;
                    }
                    else if (candidate != null)
                    {
                        pending.Enqueue(candidate);
                    }
                    else
                    {
                        pendingCount--;
                    }
                }

                if (removed)
                {
                    return;
                }
            }
        }

        internal RenderTexture AcquireTexture(
            UI3DStageTextureTier tier,
            int ownerInstanceId)
        {
            EnsureMainThread();
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(UI3DStagePool));
            }

            List<RenderTexture> idle;
            if (idleByTier.TryGetValue(tier, out idle))
            {
                while (idle.Count > 0)
                {
                    RenderTexture candidate = idle[idle.Count - 1];
                    idle.RemoveAt(idle.Count - 1);
                    if (idleTextureCount > 0)
                    {
                        idleTextureCount--;
                    }

                    if (candidate != null)
                    {
                        reusedTextureCount++;
                        return candidate;
                    }
                }
            }

            RenderTexture created = new RenderTexture(
                tier.width,
                tier.height,
                tier.depth,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB)
            {
                name = "UIEmbedded3D_" + ownerInstanceId,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1,
            };
            created.Create();
            liveTextures.Add(created);
            createdTextureCount++;
            return created;
        }

        internal void ReleaseTexture(
            UI3DStageTextureTier tier,
            RenderTexture texture,
            int idleRetentionPerTier)
        {
            if (texture == null)
            {
                return;
            }

            if (!disposed && idleRetentionPerTier > 0)
            {
                List<RenderTexture> idle;
                if (!idleByTier.TryGetValue(tier, out idle))
                {
                    idle = new List<RenderTexture>(idleRetentionPerTier);
                    idleByTier.Add(tier, idle);
                }

                if (idle.Count < idleRetentionPerTier)
                {
                    idle.Add(texture);
                    idleTextureCount++;
                    return;
                }
            }

            DestroyTexture(texture);
        }

        public void TrimIdle()
        {
            EnsureMainThread();
            if (disposed)
            {
                return;
            }

            foreach (KeyValuePair<UI3DStageTextureTier, List<RenderTexture>> pair
                     in idleByTier)
            {
                List<RenderTexture> idle = pair.Value;
                for (int index = 0; index < idle.Count; index++)
                {
                    DestroyTexture(idle[index]);
                }

                idle.Clear();
            }

            idleTextureCount = 0;
        }

        public void ReleaseAll()
        {
            EnsureMainThread();
            if (disposed)
            {
                return;
            }

            disposed = true;
            foreach (StageBudget budget in budgets.Values)
            {
                if (budget.pending != null)
                {
                    budget.pending.Clear();
                }
            }

            budgets.Clear();
            idleByTier.Clear();
            idleTextureCount = 0;
            pendingCount = 0;
            activeLeaseCount = 0;
            while (liveTextures.Count > 0)
            {
                int last = liveTextures.Count - 1;
                RenderTexture texture = liveTextures[last];
                liveTextures.RemoveAt(last);
                DestroyTextureObject(texture);
            }
        }

        private void DestroyTexture(RenderTexture texture)
        {
            if (texture == null)
            {
                return;
            }

            liveTextures.Remove(texture);
            DestroyTextureObject(texture);
        }

        private void EnsureMainThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != mainThreadId)
            {
                throw new InvalidOperationException(
                    "UI3DStagePool requires the Unity main thread.");
            }
        }

        private void DestroyTextureObject(RenderTexture texture)
        {
            if (texture == null)
            {
                return;
            }

            texture.Release();
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(texture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }

            destroyedTextureCount++;
        }
    }
}
