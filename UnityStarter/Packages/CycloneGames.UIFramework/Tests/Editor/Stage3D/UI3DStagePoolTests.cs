using System;
using System.Collections.Generic;
using CycloneGames.UIFramework.Stage3D;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace CycloneGames.UIFramework.Tests.Editor
{
    public sealed class UI3DStagePoolTests
    {
        private readonly List<UI3DStagePool> cleanupPools = new List<UI3DStagePool>();

        [TearDown]
        public void TearDown()
        {
            for (int index = 0; index < cleanupPools.Count; index++)
            {
                UI3DStagePool pool = cleanupPools[index];
                if (pool != null && !pool.IsDisposed)
                {
                    pool.ReleaseAll();
                }
            }

            cleanupPools.Clear();
        }

        [Test]
        public void SameTierReusesIdleTextureWhileOtherTiersStayIsolated()
        {
            UI3DStagePool pool = CreatePool();
            var tierA = new UI3DStageTextureTier(64, 36, 24);
            var tierSameSizeDifferentDepth = new UI3DStageTextureTier(64, 36, 16);
            var tierB = new UI3DStageTextureTier(128, 72, 24);

            RenderTexture a1 = pool.AcquireTexture(tierA, 101);
            Assert.That(a1, Is.Not.Null);
            Assert.That(a1.IsCreated(), Is.True);
            Assert.That(a1.width, Is.EqualTo(64));
            Assert.That(a1.height, Is.EqualTo(36));
            Assert.That(a1.antiAliasing, Is.EqualTo(1));
            Assert.That(a1.name, Is.EqualTo("UIEmbedded3D_101"));
            Assert.That(a1.filterMode, Is.EqualTo(FilterMode.Bilinear));
            Assert.That(a1.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
            Assert.That(a1.graphicsFormat, Is.EqualTo(
                GraphicsFormatUtility.GetGraphicsFormat(RenderTextureFormat.ARGB32, true)));
            Assert.That(pool.CreatedTextureCount, Is.EqualTo(1));
            Assert.That(pool.ReusedTextureCount, Is.Zero);

            pool.ReleaseTexture(tierA, a1, 2);
            Assert.That(pool.IdleTextureCount, Is.EqualTo(1));

            // Depth participates in tier equality, so 64x36@16 must not pop 64x36@24.
            RenderTexture c1 = pool.AcquireTexture(tierSameSizeDifferentDepth, 102);
            Assert.That(ReferenceEquals(c1, a1), Is.False);
            Assert.That(a1 != null, Is.True);
            Assert.That(pool.IdleTextureCount, Is.EqualTo(1));

            RenderTexture a2 = pool.AcquireTexture(tierA, 103);
            Assert.That(ReferenceEquals(a2, a1), Is.True);
            Assert.That(pool.ReusedTextureCount, Is.EqualTo(1));
            Assert.That(pool.IdleTextureCount, Is.Zero);

            RenderTexture b1 = pool.AcquireTexture(tierB, 104);
            Assert.That(ReferenceEquals(b1, a2), Is.False);
            Assert.That(b1.width, Is.EqualTo(128));
            pool.ReleaseTexture(tierB, b1, 2);
            pool.ReleaseTexture(tierSameSizeDifferentDepth, c1, 2);
            pool.ReleaseTexture(tierA, a2, 2);
            Assert.That(pool.IdleTextureCount, Is.EqualTo(3));

            RenderTexture a3 = pool.AcquireTexture(tierA, 105);
            Assert.That(ReferenceEquals(a3, a1), Is.True);
            Assert.That(pool.IdleTextureCount, Is.EqualTo(2));
            Assert.That(b1 != null, Is.True);
            Assert.That(c1 != null, Is.True);
        }

        [Test]
        public void IdleRetentionEvictsExcessAndZeroRetentionDestroysImmediately()
        {
            UI3DStagePool pool = CreatePool();
            var tier = new UI3DStageTextureTier(64, 36, 24);

            RenderTexture t1 = pool.AcquireTexture(tier, 201);
            RenderTexture t2 = pool.AcquireTexture(tier, 202);
            RenderTexture t3 = pool.AcquireTexture(tier, 203);
            Assert.That(ReferenceEquals(t1, t2), Is.False);
            Assert.That(ReferenceEquals(t2, t3), Is.False);
            Assert.That(pool.CreatedTextureCount, Is.EqualTo(3));

            pool.ReleaseTexture(tier, t1, 2);
            pool.ReleaseTexture(tier, t2, 2);
            Assert.That(pool.IdleTextureCount, Is.EqualTo(2));
            Assert.That(t1 != null, Is.True);
            Assert.That(t2 != null, Is.True);

            pool.ReleaseTexture(tier, t3, 2);
            Assert.That(t3 == null, Is.True, "Over-retention texture must be destroyed immediately.");
            Assert.That(pool.IdleTextureCount, Is.EqualTo(2));
            Assert.That(pool.DestroyedTextureCount, Is.EqualTo(1));
            Assert.That(pool.CreatedTextureCount, Is.EqualTo(pool.DestroyedTextureCount + 2));

            RenderTexture t4 = pool.AcquireTexture(tier, 204);
            Assert.That(pool.IdleTextureCount, Is.EqualTo(1));
            pool.ReleaseTexture(tier, t4, 0);
            Assert.That(t4 == null, Is.True, "Zero retention must never keep an idle texture.");
            Assert.That(pool.IdleTextureCount, Is.EqualTo(1));
        }

        [Test]
        public void TrimIdleDestroysOnlyIdleTexturesAndKeepsLiveLeasesAlive()
        {
            UI3DStagePool pool = CreatePool();
            var tier = new UI3DStageTextureTier(64, 36, 24);

            RenderTexture keep = pool.AcquireTexture(tier, 301);
            RenderTexture idleA = pool.AcquireTexture(tier, 302);
            RenderTexture idleB = pool.AcquireTexture(
                new UI3DStageTextureTier(96, 54, 16),
                303);
            pool.ReleaseTexture(tier, idleA, 4);
            pool.ReleaseTexture(new UI3DStageTextureTier(96, 54, 16), idleB, 4);
            Assert.That(pool.IdleTextureCount, Is.EqualTo(2));

            pool.TrimIdle();
            Assert.That(idleA == null, Is.True);
            Assert.That(idleB == null, Is.True);
            Assert.That(pool.IdleTextureCount, Is.Zero);
            Assert.That(keep != null, Is.True);
            Assert.That(keep.IsCreated(), Is.True);
            Assert.That(pool.DestroyedTextureCount, Is.EqualTo(2));

            pool.TrimIdle();
            Assert.That(keep != null, Is.True);
            pool.ReleaseTexture(tier, keep, 1);
            Assert.That(pool.IdleTextureCount, Is.EqualTo(1));
            pool.TrimIdle();
            Assert.That(keep == null, Is.True);
            Assert.That(pool.IdleTextureCount, Is.Zero);
            Assert.That(pool.DestroyedTextureCount, Is.EqualTo(pool.CreatedTextureCount));
        }

        [Test]
        public void ReleaseAllDestroysLiveAndIdleTexturesAndDisposesPoolIdempotently()
        {
            UI3DStagePool pool = CreatePool();
            var tier = new UI3DStageTextureTier(64, 36, 24);
            var clientA = new FakeActivationClient();
            var clientB = new FakeActivationClient();

            RenderTexture idleTexture = pool.AcquireTexture(tier, 401);
            RenderTexture liveTexture = pool.AcquireTexture(tier, 402);
            pool.ReleaseTexture(tier, idleTexture, 2);

            Assert.That(
                pool.RequestActivation(clientA, "dispose.stage", 1, UI3DStageOverflowPolicy.Queue),
                Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(
                pool.RequestActivation(clientB, "dispose.stage", 1, UI3DStageOverflowPolicy.Queue),
                Is.EqualTo(UI3DStageActivationStatus.Queued));
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));
            Assert.That(pool.PendingCount, Is.EqualTo(1));
            Assert.That(pool.IdleTextureCount, Is.EqualTo(1));

            pool.ReleaseAll();
            Assert.That(pool.IsDisposed, Is.True);
            Assert.That(idleTexture == null, Is.True);
            Assert.That(liveTexture == null, Is.True);
            Assert.That(pool.IdleTextureCount, Is.Zero);
            Assert.That(pool.ActiveLeaseCount, Is.Zero);
            Assert.That(pool.PendingCount, Is.Zero);
            Assert.That(pool.CreatedTextureCount, Is.EqualTo(pool.DestroyedTextureCount));

            pool.ReleaseAll();
            Assert.That(pool.IsDisposed, Is.True);
            Assert.That(pool.ActiveLeaseCount, Is.Zero);

            Assert.Throws<ObjectDisposedException>(() => pool.AcquireTexture(tier, 403));
            Assert.Throws<ObjectDisposedException>(() =>
                pool.RequestActivation(clientA, "dispose.stage", 1, UI3DStageOverflowPolicy.Reject));

            // Post-dispose cleanup entry points must be safe no-ops.
            Assert.DoesNotThrow(() => pool.ReleaseTexture(tier, null, 2));
            Assert.DoesNotThrow(() => pool.TrimIdle());
            Assert.DoesNotThrow(() => pool.CancelPending(clientB));
            Assert.DoesNotThrow(() => pool.CompleteRelease(clientA, "dispose.stage"));
            Assert.That(pool.IdleTextureCount, Is.Zero);
            Assert.That(pool.ActiveLeaseCount, Is.Zero);
        }

        [Test]
        public void AdmissionQueueDeduplicatesCancelsAndGrantsFifoWithFailedGrantFallback()
        {
            UI3DStagePool pool = CreatePool();
            var c1 = new FakeActivationClient();
            var c2 = new FakeActivationClient();
            var c3 = new FakeActivationClient();
            var otherStage = new FakeActivationClient();
            const string stageKey = "admission.stage";

            Assert.That(
                pool.RequestActivation(c1, stageKey, 1, UI3DStageOverflowPolicy.Queue),
                Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(
                pool.RequestActivation(c2, stageKey, 1, UI3DStageOverflowPolicy.Queue),
                Is.EqualTo(UI3DStageActivationStatus.Queued));
            Assert.That(
                pool.RequestActivation(c2, stageKey, 1, UI3DStageOverflowPolicy.Queue),
                Is.EqualTo(UI3DStageActivationStatus.Queued));
            Assert.That(pool.PendingCount, Is.EqualTo(1));
            Assert.That(pool.QueuedRequestCount, Is.EqualTo(1));

            Assert.That(
                pool.RequestActivation(c3, stageKey, 1, UI3DStageOverflowPolicy.Queue),
                Is.EqualTo(UI3DStageActivationStatus.Queued));
            Assert.That(pool.PendingCount, Is.EqualTo(2));

            // Budgets are keyed by stageKey and Reject never enqueues.
            Assert.That(
                pool.RequestActivation(otherStage, "other.stage", 1, UI3DStageOverflowPolicy.Reject),
                Is.EqualTo(UI3DStageActivationStatus.Active));
            Assert.That(
                pool.RequestActivation(new FakeActivationClient(), "other.stage", 1, UI3DStageOverflowPolicy.Reject),
                Is.EqualTo(UI3DStageActivationStatus.Rejected));
            Assert.That(pool.RejectedCount, Is.EqualTo(1));
            Assert.That(pool.PendingCount, Is.EqualTo(2));
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(2));

            pool.CancelPending(c3);
            Assert.That(pool.PendingCount, Is.EqualTo(1));
            pool.CancelPending(c3);
            pool.CancelPending(null);
            Assert.That(pool.PendingCount, Is.EqualTo(1));

            // Re-queue after cancellation; c2 fails materialization so pool must fall through to c3.
            Assert.That(
                pool.RequestActivation(c3, stageKey, 1, UI3DStageOverflowPolicy.Queue),
                Is.EqualTo(UI3DStageActivationStatus.Queued));
            Assert.That(pool.PendingCount, Is.EqualTo(2));
            c2.GrantResult = false;
            c3.GrantResult = true;

            pool.CompleteRelease(c1, stageKey);
            Assert.That(c2.GrantCalls, Is.EqualTo(1));
            Assert.That(c3.GrantCalls, Is.EqualTo(1));
            Assert.That(pool.GrantedFromQueueCount, Is.EqualTo(1));
            Assert.That(pool.PendingCount, Is.Zero);
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(2),
                "Released slot transfers to granted c3 while stageB lease stays intact.");

            pool.CompleteRelease(new FakeActivationClient(), "unknown.stage");
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(2));

            pool.CompleteRelease(otherStage, "other.stage");
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1));
            pool.CompleteRelease(otherStage, "other.stage");
            Assert.That(pool.ActiveLeaseCount, Is.EqualTo(1), "Lease counter must never go negative.");
        }

        [Test]
        public void AcquireTextureRejectsMismatchedIdleMsaaAndHdrBeforeReusing()
        {
            UI3DStagePool pool = CreatePool();
            var tier = new UI3DStageTextureTier(64, 36, 24);

            RenderTexture ldr = pool.AcquireTexture(tier, 501, 1, false);
            pool.ReleaseTexture(tier, ldr, 2);

            RenderTexture msaa2 = pool.AcquireTexture(tier, 502, 2, false);
            Assert.That(ReferenceEquals(msaa2, ldr), Is.False);
            Assert.That(ldr == null, Is.True);
            Assert.That(msaa2.antiAliasing, Is.EqualTo(2));
            Assert.That(pool.IdleTextureCount, Is.Zero);
            Assert.That(pool.ReusedTextureCount, Is.Zero);

            pool.ReleaseTexture(tier, msaa2, 2);
            RenderTexture msaaClamped = pool.AcquireTexture(tier, 503, 0, false);
            Assert.That(msaaClamped.antiAliasing, Is.EqualTo(1), "Pool clamps antiAliasing < 1 to 1.");
            Assert.That(ReferenceEquals(msaaClamped, msaa2), Is.False);
            Assert.That(msaa2 == null, Is.True);

            pool.ReleaseTexture(tier, msaaClamped, 2);
            int reusedBefore = pool.ReusedTextureCount;
            RenderTexture msaaReused = pool.AcquireTexture(tier, 504, 1, false);
            Assert.That(ReferenceEquals(msaaReused, msaaClamped), Is.True);
            Assert.That(pool.ReusedTextureCount, Is.EqualTo(reusedBefore + 1));
            pool.ReleaseTexture(tier, msaaReused, 2);

            if (SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR))
            {
                GraphicsFormat expectedHdr = GraphicsFormatUtility.GetGraphicsFormat(
                    RenderTextureFormat.DefaultHDR,
                    true);
                RenderTexture hdr = pool.AcquireTexture(tier, 505, 1, true);
                Assert.That(hdr.graphicsFormat, Is.EqualTo(expectedHdr));
                Assert.That(ReferenceEquals(hdr, msaaReused), Is.False);
                Assert.That(msaaReused == null, Is.True, "LDR idle must be destroyed for HDR request.");
                pool.ReleaseTexture(tier, hdr, 2);

                int hdrReusedBefore = pool.ReusedTextureCount;
                RenderTexture hdrAgain = pool.AcquireTexture(tier, 506, 1, true);
                Assert.That(ReferenceEquals(hdrAgain, hdr), Is.True);
                Assert.That(pool.ReusedTextureCount, Is.EqualTo(hdrReusedBefore + 1));
            }
        }

        [Test]
        public void WrongOwnerAndRepeatedReleaseCannotConsumeAnotherAdmission()
        {
            var pool = new UI3DStagePool(1, 50f);
            cleanupPools.Add(pool);
            var first = new FakeActivationClient();
            var second = new FakeActivationClient();
            var third = new FakeActivationClient();
            const UI3DStageOverflowPolicy queue = UI3DStageOverflowPolicy.Queue;
            Assert.AreEqual(UI3DStageActivationStatus.Active, pool.RequestActivation(first, "A", 1, queue));
            Assert.AreEqual(UI3DStageActivationStatus.Active, pool.RequestActivation(first, "A", 1, queue));
            Assert.AreEqual(UI3DStageActivationStatus.Queued, pool.RequestActivation(second, "A", 1, queue));
            Assert.AreEqual(UI3DStageActivationStatus.Rejected, pool.RequestActivation(third, "A", 1, queue));
            pool.CompleteRelease(third, "A");
            pool.CompleteRelease(second, "A");
            Assert.AreEqual(0, second.GrantCalls);
            Vector3 offset = pool.GetOffset(first);
            pool.CompleteRelease(first, "A");
            pool.CompleteRelease(first, "A");
            Assert.AreEqual(1, pool.ActiveLeaseCount);
            Assert.AreEqual(offset, pool.GetOffset(second));
            pool.RequestActivation(third, "B", 1, queue);
            Assert.AreNotEqual(pool.GetOffset(second), pool.GetOffset(third));
            pool.CompleteRelease(second, "A");
            pool.CompleteRelease(third, "B");
            Assert.Zero(pool.ActiveLeaseCount);
        }

        [Test]
        public void ThrowingGrantReleasesSlotToNextClient()
        {
            var pool = CreatePool();
            var first = new FakeActivationClient();
            var failing = new FakeActivationClient { ThrowOnGrant = true };
            var last = new FakeActivationClient();
            foreach (var client in new[] { first, failing, last })
            {
                pool.RequestActivation(client, "A", 1, UI3DStageOverflowPolicy.Queue);
            }
            pool.CompleteRelease(first, "A");
            Assert.AreEqual(1, last.GrantCalls);
            Assert.Zero(pool.PendingCount);
            pool.CompleteRelease(last, "A");
            Assert.Zero(pool.ActiveLeaseCount);
        }

        [Test]
        public void AdmissionChurnReclaimsBudgetsAndPreservesQueueOrder()
        {
            var pool = CreatePool();
            var first = new FakeActivationClient();
            var second = new FakeActivationClient();
            var third = new FakeActivationClient();
            const UI3DStageOverflowPolicy queue = UI3DStageOverflowPolicy.Queue;
            for (int i = 0; i < 10000; i++)
            {
                pool.RequestActivation(first, "Shared", 1, queue);
                pool.RequestActivation(second, "Shared", 1, queue);
                pool.RequestActivation(third, "Shared", 1, queue);
                pool.CancelPending(second);
                pool.CompleteRelease(first, "Shared");
                pool.CompleteRelease(third, "Shared");
                // A new owner may choose a different limit after the last release.
                if (pool.RequestActivation(second, "Shared", 2, queue) != UI3DStageActivationStatus.Active)
                {
                    Assert.Fail("The previous admission budget was retained.");
                }
                pool.CompleteRelease(second, "Shared");
            }
            Assert.Zero(second.GrantCalls);
            Assert.AreEqual(10000, third.GrantCalls);
            Assert.Zero(pool.ActiveLeaseCount);
            Assert.Zero(pool.PendingCount);
            Assert.Zero(pool.RejectedCount);
        }

        [Test]
        public void InvalidTextureRequestFailsBeforeAllocation()
        {
            var pool = CreatePool();
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                pool.AcquireTexture(new UI3DStageTextureTier(int.MaxValue, 64, 16), 1));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                pool.AcquireTexture(new UI3DStageTextureTier(64, 64, 16), 1, 3));
            Assert.Zero(pool.CreatedTextureCount);
        }

        [Test]
        public void TextureReturnRejectsForeignDuplicateAndLostTargets()
        {
            var pool = CreatePool();
            var other = CreatePool();
            var tier = new UI3DStageTextureTier(64, 36, 24);
            RenderTexture first = pool.AcquireTexture(tier, 1);
            other.ReleaseTexture(tier, first, 1);
            pool.ReleaseTexture(new UI3DStageTextureTier(64, 36, 16), first, 1);
            Assert.Zero(other.IdleTextureCount);
            Assert.Zero(pool.IdleTextureCount);
            pool.ReleaseTexture(tier, first, 2);
            pool.ReleaseTexture(tier, first, 2);
            Assert.AreEqual(1, pool.IdleTextureCount);
            first.Release();
            RenderTexture restored = pool.AcquireTexture(tier, 2);
            Assert.AreNotSame(first, restored);
            Assert.IsTrue(restored.IsCreated());
        }

        [Test]
        public void OffThreadConstructionCannotClaimStageOwnership()
        {
            Exception failure = null;
            var worker = new System.Threading.Thread(() =>
            {
                System.Threading.SynchronizationContext.SetSynchronizationContext(
                    new System.Threading.SynchronizationContext());
                try { _ = new UI3DStagePool(); }
                catch (Exception exception) { failure = exception; }
            });
            worker.Start();
            Assert.IsTrue(worker.Join(5000));
            Assert.IsInstanceOf<InvalidOperationException>(failure);
            StringAssert.Contains("Unity main thread", failure.Message);
            Assert.IsFalse(CreatePool().IsDisposed);
        }

        [Test]
        public void OffThreadReleaseFailsBeforeChangingBudget()
        {
            var pool = CreatePool();
            var client = new FakeActivationClient();
            pool.RequestActivation(client, "A", 1, UI3DStageOverflowPolicy.Queue);
            Exception failure = null;
            var worker = new System.Threading.Thread(() =>
            {
                try { pool.CompleteRelease(client, "A"); }
                catch (Exception exception) { failure = exception; }
            });
            worker.Start();
            Assert.IsTrue(worker.Join(5000));
            Assert.IsInstanceOf<InvalidOperationException>(failure);
            Assert.AreEqual(1, pool.ActiveLeaseCount);
        }

        private UI3DStagePool CreatePool()
        {
            var pool = new UI3DStagePool();
            cleanupPools.Add(pool);
            return pool;
        }

        private sealed class FakeActivationClient : IUI3DStageActivationClient
        {
            public bool ThrowOnGrant;
            public bool GrantResult = true;
            public int GrantCalls;

            public bool TryGrantQueuedActivation()
            {
                GrantCalls++;
                if (ThrowOnGrant)
                {
                    throw new InvalidOperationException("Activation failed.");
                }
                return GrantResult;
            }
        }
    }
}
