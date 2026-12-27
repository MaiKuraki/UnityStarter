using Cysharp.Threading.Tasks;
using CycloneGames.Logging;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace CycloneGames.UIFramework.Stage3D
{
    public interface IUI3DStageActivationClient
    {
        bool TryGrantQueuedActivation();
    }

    internal static class StageThread
    {
        internal static void Check()
        {
            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException(PlayerLoopHelper.MainThreadId == 0
                    ? "Initialize UniTask in the host before using Stage3D."
                    : "Stage operations require the Unity main thread.");
            }
        }
    }

    public sealed class UI3DStagePool
    {
        private readonly Dictionary<UI3DStageTextureTier, List<RenderTexture>> idleByTier =
            new Dictionary<UI3DStageTextureTier, List<RenderTexture>>();
        private readonly Dictionary<string, StageBudget> budgets =
            new Dictionary<string, StageBudget>(StringComparer.Ordinal);
        private readonly List<RenderTexture> liveTextures =
            new List<RenderTexture>();
        private readonly Dictionary<RenderTexture, UI3DStageTextureTier> checkedOut =
            new Dictionary<RenderTexture, UI3DStageTextureTier>();
        private readonly Dictionary<IUI3DStageActivationClient, Admission> admissions =
            new Dictionary<IUI3DStageActivationClient, Admission>(new Identity());
        private readonly Stack<int> freeSlots = new Stack<int>();
        private readonly int maxPending;
        private readonly float spacing;
        private int nextSlot;
        private long nextGrant;

        private sealed class Identity : IEqualityComparer<IUI3DStageActivationClient>
        {
            public bool Equals(IUI3DStageActivationClient x, IUI3DStageActivationClient y) => ReferenceEquals(x, y);
            public int GetHashCode(IUI3DStageActivationClient client) =>
                System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(client);
        }

        private readonly struct Admission
        {
            internal readonly StageBudget Budget;
            internal readonly int Slot;
            internal readonly long Grant;

            internal Admission(StageBudget budget, int slot, long grant = 0)
            {
                Budget = budget;
                Slot = slot;
                Grant = grant;
            }
        }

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

        public UI3DStagePool() : this(UI3DStageConfig.MaximumActiveInstanceBudget, 100f) { }

        public UI3DStagePool(int maxPendingRequests, float stageSpacing)
        {
            StageThread.Check();
            if (maxPendingRequests < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxPendingRequests));
            }
            if (!(stageSpacing > 0f) || float.IsInfinity(stageSpacing))
            {
                throw new ArgumentOutOfRangeException(nameof(stageSpacing));
            }
            maxPending = maxPendingRequests;
            spacing = stageSpacing;
        }

        private sealed class StageBudget
        {
            internal int Active;
            internal int Limit;
            internal List<IUI3DStageActivationClient> Pending;
        }

        internal Vector3 GetOffset(IUI3DStageActivationClient client)
        {
            StageThread.Check();
            // Fill successive square edges to keep the occupied area compact.
            int slot = admissions[client].Slot + 1;
            int row = (int)Math.Sqrt(slot);
            int edge = slot - row * row;
            return new Vector3(Math.Min(row, edge) * spacing, Math.Min(row, 2 * row - edge) * spacing, 0f);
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

        public UI3DStageActivationStatus RequestActivation(
            IUI3DStageActivationClient client,
            string stageKey,
            int maxActiveInstances,
            UI3DStageOverflowPolicy overflowPolicy)
        {
            StageThread.Check();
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

            if (maxActiveInstances < 1 || maxActiveInstances > UI3DStageConfig.MaximumActiveInstanceBudget)
            {
                throw new ArgumentOutOfRangeException(nameof(maxActiveInstances));
            }

            budgets.TryGetValue(stageKey, out StageBudget budget);
            if (admissions.TryGetValue(client, out Admission current))
            {
                if (current.Budget != budget)
                {
                    return Reject();
                }
                return current.Slot < 0 ? UI3DStageActivationStatus.Queued : UI3DStageActivationStatus.Active;
            }

            if (budget == null)
            {
                budget = new StageBudget { Limit = maxActiveInstances };
                budgets.Add(stageKey, budget);
            }
            else if (budget.Limit != maxActiveInstances)
            {
                return Reject();
            }

            if (budget.Active < budget.Limit)
            {
                Admit(client, budget);
                return UI3DStageActivationStatus.Active;
            }

            if (overflowPolicy != UI3DStageOverflowPolicy.Queue || pendingCount >= maxPending)
            {
                return Reject();
            }

            budget.Pending ??= new List<IUI3DStageActivationClient>();
            budget.Pending.Add(client);
            admissions.Add(client, new Admission(budget, -1));
            pendingCount++;
            queuedRequestCount++;
            return UI3DStageActivationStatus.Queued;
        }

        private UI3DStageActivationStatus Reject()
        {
            rejectedCount++;
            return UI3DStageActivationStatus.Rejected;
        }

        private void Admit(IUI3DStageActivationClient client, StageBudget budget)
        {
            admissions[client] = new Admission(budget, freeSlots.Count > 0 ? freeSlots.Pop() : nextSlot++, ++nextGrant);
            budget.Active++;
            activeLeaseCount++;
        }

        private void ReturnSlot(IUI3DStageActivationClient client, Admission admission)
        {
            admissions.Remove(client);
            freeSlots.Push(admission.Slot);
            admission.Budget.Active--;
            activeLeaseCount--;
        }

        public void CompleteRelease(IUI3DStageActivationClient client, string stageKey)
        {
            StageThread.Check();
            if (disposed || client == null || string.IsNullOrEmpty(stageKey)
                || !admissions.TryGetValue(client, out Admission owner) || owner.Slot < 0
                || !budgets.TryGetValue(stageKey, out StageBudget budget) || budget != owner.Budget)
            {
                return;
            }

            ReturnSlot(client, owner);
            while (budget.Pending != null && budget.Pending.Count > 0 && budget.Active < budget.Limit)
            {
                IUI3DStageActivationClient next = budget.Pending[0];
                budget.Pending.RemoveAt(0);
                pendingCount--;
                Admit(next, budget);
                long issued = nextGrant;
                bool accepted = false;
                try
                {
                    accepted = next.TryGrantQueuedActivation();
                }
                catch (Exception exception)
                {
                    Stage3DLog.Channel.Error(exception, "Queued stage activation failed.");
                }

                // Callbacks can release a slot or dispose the pool.
                if (disposed || !admissions.TryGetValue(next, out Admission grant)
                    || grant.Grant != issued)
                {
                    return;
                }

                if (accepted)
                {
                    grantedFromQueueCount++;
                    return;
                }
                ReturnSlot(next, grant);
            }

            if (budget.Active == 0)
            {
                budgets.Remove(stageKey);
            }
        }

        public void CancelPending(IUI3DStageActivationClient client)
        {
            StageThread.Check();
            if (disposed || client == null || !admissions.TryGetValue(client, out Admission admission)
                || admission.Slot >= 0)
            {
                return;
            }

            List<IUI3DStageActivationClient> pending = admission.Budget.Pending;
            for (int i = 0; i < pending.Count; i++)
            {
                if (ReferenceEquals(pending[i], client))
                {
                    pending.RemoveAt(i);
                    admissions.Remove(client);
                    pendingCount--;
                    return;
                }
            }
        }

        public RenderTexture AcquireTexture(
            UI3DStageTextureTier tier,
            int ownerInstanceId,
            int antiAliasing = 1,
            bool useHdrFormat = false)
        {
            StageThread.Check();
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(UI3DStagePool));
            }

            if (!UI3DStageConfig.HasValidDimensions(tier) ||
                (tier.depth != 0 && tier.depth != 16 && tier.depth != 24))
            {
                throw new ArgumentOutOfRangeException(nameof(tier));
            }

            int msaa = antiAliasing < 1 ? 1 : antiAliasing;
            if (msaa != 1 && msaa != 2 && msaa != 4 && msaa != 8)
            {
                throw new ArgumentOutOfRangeException(nameof(antiAliasing));
            }

            return AcquireValidatedTexture(tier, ownerInstanceId, msaa, useHdrFormat);
        }

        private RenderTexture AcquireValidatedTexture(
            UI3DStageTextureTier tier, int ownerInstanceId, int msaa, bool useHdrFormat)
        {
            RenderTextureFormat format = useHdrFormat
                ? RenderTextureFormat.DefaultHDR
                : RenderTextureFormat.ARGB32;
            GraphicsFormat targetGraphicsFormat =
                GraphicsFormatUtility.GetGraphicsFormat(format, true);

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
                        // Compare resolved GraphicsFormat rather than RenderTextureFormat because
                        // DefaultHDR resolves to a device-specific format such as ARGBHalf. Format and
                        // MSAA must both match or the idle texture must be destroyed before reallocating.
                        if (candidate.graphicsFormat == targetGraphicsFormat
                            && candidate.antiAliasing == msaa && candidate.IsCreated())
                        {
                            checkedOut.Add(candidate, tier);
                            reusedTextureCount++;
                            return candidate;
                        }

                        DestroyTexture(candidate);
                    }
                    else
                    {
                        liveTextures.Remove(candidate);
                    }
                }
            }

            RenderTexture created = new RenderTexture(
                tier.width,
                tier.height,
                tier.depth,
                format,
                RenderTextureReadWrite.sRGB)
            {
                name = "UIEmbedded3D_" + ownerInstanceId,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = msaa,
            };
            try
            {
                if (!created.Create() || !created.IsCreated())
                {
                    throw new InvalidOperationException("Could not allocate the requested stage render texture.");
                }
            }
            catch
            {
                DestroyTextureObject(created);
                throw;
            }
            checkedOut.Add(created, tier);
            liveTextures.Add(created);
            createdTextureCount++;
            return created;
        }

        public void ReleaseTexture(
            UI3DStageTextureTier tier,
            RenderTexture texture,
            int idleRetentionPerTier)
        {
            StageThread.Check();
            if (disposed || ReferenceEquals(texture, null)
                || !checkedOut.TryGetValue(texture, out UI3DStageTextureTier actual) || !actual.Equals(tier))
            {
                return;
            }

            checkedOut.Remove(texture);
            if (texture == null)
            {
                liveTextures.Remove(texture);
                return;
            }

            idleRetentionPerTier = Math.Min(idleRetentionPerTier, UI3DStageConfig.MaximumIdleRetentionPerTier);
            if (texture.IsCreated() && idleRetentionPerTier > 0)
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
            StageThread.Check();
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

            idleByTier.Clear();
            idleTextureCount = 0;
        }

        public void ReleaseAll()
        {
            StageThread.Check();
            if (disposed)
            {
                return;
            }

            disposed = true;
            admissions.Clear();
            checkedOut.Clear();
            freeSlots.Clear();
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
            liveTextures.Remove(texture);
            DestroyTextureObject(texture);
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
