using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class SceneLifecycleRegistryTests
    {
        [Test]
        public void Register_ResolvesTheRegisteredLifecycle()
        {
            SceneLifecycleRegistry registry = new SceneLifecycleRegistry();
            ISceneLifecycle lifecycle = new RecordingLifecycle();

            Assert.That(registry.Register("streaming-scene", lifecycle), Is.True);
            Assert.That(registry.TryGet("streaming-scene", out ISceneLifecycle resolved), Is.True);
            Assert.That(resolved, Is.SameAs(lifecycle));
        }

        [Test]
        public void Register_DuplicateSceneIDFailsAndKeepsTheFirstEntry()
        {
            SceneLifecycleRegistry registry = new SceneLifecycleRegistry();
            ISceneLifecycle first = new RecordingLifecycle();
            ISceneLifecycle second = new RecordingLifecycle();

            Assert.That(registry.Register("streaming-scene", first), Is.True);
            Assert.That(registry.Register("streaming-scene", second), Is.False, "A duplicate must fail closed.");
            Assert.That(registry.TryGet("streaming-scene", out ISceneLifecycle resolved), Is.True);
            Assert.That(resolved, Is.SameAs(first));
        }

        [Test]
        public void TryGet_UnregisteredSceneIDStaysQueryable()
        {
            SceneLifecycleRegistry registry = new SceneLifecycleRegistry();

            Assert.That(registry.TryGet("streaming-scene", out ISceneLifecycle resolved), Is.False);
            Assert.That(resolved, Is.Null);
        }

        [Test]
        public void Unregister_ReleasesTheEntryAndReportsUnknownSceneIDs()
        {
            SceneLifecycleRegistry registry = new SceneLifecycleRegistry();
            ISceneLifecycle lifecycle = new RecordingLifecycle();

            Assert.That(registry.Unregister("streaming-scene"), Is.False);
            Assert.That(registry.Register("streaming-scene", lifecycle), Is.True);
            Assert.That(registry.Unregister("streaming-scene"), Is.True);
            Assert.That(registry.Unregister("streaming-scene"), Is.False);
            Assert.That(registry.TryGet("streaming-scene", out ISceneLifecycle resolved), Is.False);
            Assert.That(resolved, Is.Null);
        }

        [Test]
        public void Register_AfterUnregisterSucceeds()
        {
            SceneLifecycleRegistry registry = new SceneLifecycleRegistry();
            ISceneLifecycle first = new RecordingLifecycle();
            ISceneLifecycle second = new RecordingLifecycle();

            Assert.That(registry.Register("streaming-scene", first), Is.True);
            Assert.That(registry.Unregister("streaming-scene"), Is.True);
            Assert.That(registry.Register("streaming-scene", second), Is.True);
            Assert.That(registry.TryGet("streaming-scene", out ISceneLifecycle resolved), Is.True);
            Assert.That(resolved, Is.SameAs(second));
        }

        [Test]
        public void SceneIDs_AreComparedOrdinally()
        {
            SceneLifecycleRegistry registry = new SceneLifecycleRegistry();
            ISceneLifecycle lower = new RecordingLifecycle();
            ISceneLifecycle upper = new RecordingLifecycle();

            Assert.That(registry.Register("scene", lower), Is.True);
            Assert.That(registry.Register("Scene", upper), Is.True);
            Assert.That(registry.TryGet("scene", out ISceneLifecycle resolvedLower), Is.True);
            Assert.That(registry.TryGet("Scene", out ISceneLifecycle resolvedUpper), Is.True);
            Assert.That(resolvedLower, Is.SameAs(lower));
            Assert.That(resolvedUpper, Is.SameAs(upper));
        }

        [Test]
        public void Arguments_RejectBlankSceneIDsAndMissingLifecycles()
        {
            SceneLifecycleRegistry registry = new SceneLifecycleRegistry();
            ISceneLifecycle lifecycle = new RecordingLifecycle();

            Assert.Throws<ArgumentException>(() => registry.Register(null, lifecycle));
            Assert.Throws<ArgumentException>(() => registry.Register(string.Empty, lifecycle));
            Assert.Throws<ArgumentException>(() => registry.Register("   ", lifecycle));
            Assert.Throws<ArgumentNullException>(() => registry.Register("streaming-scene", null));

            Assert.Throws<ArgumentException>(() => registry.Unregister(null));
            Assert.Throws<ArgumentException>(() => registry.Unregister(string.Empty));
            Assert.Throws<ArgumentException>(() => registry.Unregister("   "));

            Assert.Throws<ArgumentException>(() => registry.TryGet(null, out ISceneLifecycle _));
            Assert.Throws<ArgumentException>(() => registry.TryGet(string.Empty, out ISceneLifecycle _));
            Assert.Throws<ArgumentException>(() => registry.TryGet("   ", out ISceneLifecycle _));
        }

        [Test]
        public void Access_FromAnotherThreadIsRejected()
        {
            SceneLifecycleRegistry registry = new SceneLifecycleRegistry();
            Exception captured = null;

            Thread worker = new Thread(() =>
            {
                try
                {
                    registry.Register("streaming-scene", new RecordingLifecycle());
                }
                catch (Exception exception)
                {
                    captured = exception;
                }
            });

            worker.Start();
            worker.Join();

            Assert.That(captured, Is.TypeOf<InvalidOperationException>());
            Assert.That(registry.TryGet("streaming-scene", out ISceneLifecycle resolved), Is.False);
            Assert.That(resolved, Is.Null);
        }

        [Test]
        public void IdleLookups_AllocateNothing()
        {
            SceneLifecycleRegistry registry = new SceneLifecycleRegistry();
            Assert.That(registry.Register("streaming-scene", new RecordingLifecycle()), Is.True);

            ISceneLifecycle resolved = null;
            for (int index = 0; index < 256; index++)
            {
                registry.TryGet("streaming-scene", out resolved);
                registry.TryGet("missing-scene", out resolved);
            }

            long allocations = AllocationProbe.Measure(() =>
            {
                for (int index = 0; index < 1024; index++)
                {
                    registry.TryGet("streaming-scene", out resolved);
                    registry.TryGet("missing-scene", out resolved);
                }
            });

            Assert.That(allocations, Is.Zero, "Idle registry lookups must stay allocation free.");
        }

        private sealed class RecordingLifecycle : ISceneLifecycle
        {
            public UniTask OnInitializeAsync(
                ISceneLease lease,
                ISceneTransitionProgressSink progress,
                CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }

            public UniTask OnEnterAsync(ISceneLease lease, CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }

            public UniTask OnExitAsync(ISceneLease lease, CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }

            public UniTask OnFinalizeAsync(ISceneLease lease, CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }
        }
    }
}
