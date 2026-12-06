using CycloneGames.AnimationRuntime.Core;
using CycloneGames.Networking;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CycloneGames.AnimationRuntime.Networking.Tests
{
    public sealed class AnimationRuntimeNetworkPresenterPlayModeTests
    {
        [Test]
        public void RemoteReplicaPresentsAuthoritativeTickLocallyWithoutRootMotionOrEvents()
        {
            var actor = new GameObject("AnimationNetworkRemoteActor");
            AnimationClip clip = null;
            AnimationNetworkContentCatalogAsset asset = null;
            AnimationRuntimeGraph graph = null;
            try
            {
                Animator animator = actor.AddComponent<Animator>();
                clip = CreateClip("AnimationNetworkClip", 2f);
                asset = ScriptableObject.CreateInstance<AnimationNetworkContentCatalogAsset>();
                asset.Configure(new[]
                {
                    new AnimationNetworkClipAuthoringEntry
                    {
                        StableKey = "Character.Attack",
                        Revision = "1",
                        ClipReference = AnimationClipReference.FromClip(clip),
                        Layer = 0,
                        Loop = AnimationLoopMode.Clamp,
                        Speed = 1f,
                        RootMotionPolicy = new AnimationRootMotionPolicy(
                            AnimationRootMotionMode.Provide,
                            RootMotionAxis.All,
                            1f,
                            1f)
                    }
                });
                AnimationNetworkRuntimeContentCatalog content = asset.BuildCatalog();
                AnimationDefinitionId id = AnimationNetworkContentCatalogBuilder.ComputeDefinitionId(
                    AnimationNetworkDefinitionKind.Clip,
                    "Character.Attack");
                graph = new AnimationRuntimeGraph(
                    animator,
                    new[] { AnimationLayerDescriptor.Default },
                    diagnostics: null,
                    timePolicy: AnimationTimePolicy.External,
                    dispatchClipEvents: true);
                var presenter = new AnimationRuntimeNetworkPresenter(
                    graph,
                    content,
                    EmbeddedAnimationClipResolver.Instance,
                    AnimationNetworkRole.RemoteReplica,
                    new NetworkTickRate(60),
                    instanceId: 1);
                var projection = new AnimationNetworkRoleProjection(
                    content.CoreCatalog,
                    AnimationNetworkRole.RemoteReplica);
                AnimationNetworkIntent intent = CreateIntent(
                    id,
                    1u,
                    1u,
                    startTick: 100,
                    flags: AnimationNetworkIntentFlags.None);
                Assert.That(
                    projection.Apply(in intent, out AnimationNetworkProjectedIntent projected),
                    Is.EqualTo(AnimationNetworkProjectionStatus.Accepted));

                AnimationNetworkPresentationStatus status = presenter.Apply(
                    in projected,
                    new AnimationNetworkTimeSnapshot(115, 0),
                    new AnimationTick(0.25d, 1L, AnimationTimeSource.External));
                graph.Commit(new AnimationTick(0.25d, 2L, AnimationTimeSource.External));

                var snapshot = new AnimationPlaybackSnapshot[1];
                Assert.That(status, Is.EqualTo(AnimationNetworkPresentationStatus.Applied));
                Assert.That(graph.DispatchClipEvents, Is.False);
                Assert.That(graph.CopyPlaybackSnapshots(0, snapshot), Is.EqualTo(1));
                Assert.That(snapshot[0].Time, Is.EqualTo(0.25d).Within(1e-6d));
                Assert.That(graph.RootMotionFilter.Axes, Is.EqualTo(RootMotionAxis.None));
                Assert.That(presenter.CurrentEpoch, Is.EqualTo(1u));
            }
            finally
            {
                graph?.Dispose();
                if (asset != null) Object.DestroyImmediate(asset);
                if (clip != null) Object.DestroyImmediate(clip);
                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void EpochReplacementStopsOldPresentationBeforeResyncBegin()
        {
            var actor = new GameObject("AnimationNetworkMigrationActor");
            AnimationClip clip = null;
            AnimationNetworkContentCatalogAsset asset = null;
            AnimationRuntimeGraph graph = null;
            try
            {
                Animator animator = actor.AddComponent<Animator>();
                clip = CreateClip("AnimationNetworkMigrationClip", 4f);
                asset = ScriptableObject.CreateInstance<AnimationNetworkContentCatalogAsset>();
                asset.Configure(new[]
                {
                    new AnimationNetworkClipAuthoringEntry
                    {
                        StableKey = "Character.Special",
                        Revision = "1",
                        ClipReference = AnimationClipReference.FromClip(clip),
                        Layer = 0,
                        Loop = AnimationLoopMode.Loop,
                        Speed = 1f
                    }
                });
                AnimationNetworkRuntimeContentCatalog content = asset.BuildCatalog();
                AnimationDefinitionId id = AnimationNetworkContentCatalogBuilder.ComputeDefinitionId(
                    AnimationNetworkDefinitionKind.Clip,
                    "Character.Special");
                graph = new AnimationRuntimeGraph(
                    animator,
                    new[] { AnimationLayerDescriptor.Default },
                    diagnostics: null,
                    timePolicy: AnimationTimePolicy.External,
                    dispatchClipEvents: false);
                var presenter = new AnimationRuntimeNetworkPresenter(
                    graph,
                    content,
                    EmbeddedAnimationClipResolver.Instance,
                    AnimationNetworkRole.OwnerPredicted,
                    new NetworkTickRate(30),
                    instanceId: 2);
                var projection = new AnimationNetworkRoleProjection(
                    content.CoreCatalog,
                    AnimationNetworkRole.OwnerPredicted);

                AnimationNetworkIntent epochOne = CreateIntent(id, 1u, 1u, startTick: 10);
                projection.Apply(in epochOne, out AnimationNetworkProjectedIntent first);
                presenter.Apply(
                    in first,
                    new AnimationNetworkTimeSnapshot(20, 0),
                    new AnimationTick(0.5d, 1L, AnimationTimeSource.External));
                graph.Commit(new AnimationTick(0.5d, 2L, AnimationTimeSource.External));
                Assert.That(graph.GetStats().ActivePlaybacks, Is.EqualTo(1));

                projection.ResetEpoch(2u);
                Assert.That(presenter.ResetEpoch(2u), Is.True);
                Assert.That(graph.GetStats().ActivePlaybacks, Is.Zero);
                AnimationNetworkIntent epochTwo = CreateIntent(
                    id,
                    newEpoch: 2u,
                    newGeneration: 1u,
                    startTick: 30,
                    operation: AnimationNetworkIntentOperation.Resync,
                    flags: AnimationNetworkIntentFlags.Resynchronization |
                           AnimationNetworkIntentFlags.EventsSuppressed);
                Assert.That(
                    projection.Apply(in epochTwo, out AnimationNetworkProjectedIntent resync),
                    Is.EqualTo(AnimationNetworkProjectionStatus.Accepted));
                AnimationNetworkPresentationStatus status = presenter.Apply(
                    in resync,
                    new AnimationNetworkTimeSnapshot(35, 0),
                    new AnimationTick(0.75d, 3L, AnimationTimeSource.External, suppressEvents: true));
                graph.Commit(new AnimationTick(
                    0.75d,
                    4L,
                    AnimationTimeSource.External,
                    suppressEvents: true));

                var snapshot = new AnimationPlaybackSnapshot[1];
                Assert.That(status, Is.EqualTo(AnimationNetworkPresentationStatus.Applied));
                Assert.That(presenter.CurrentEpoch, Is.EqualTo(2u));
                Assert.That(graph.GetStats().ActivePlaybacks, Is.EqualTo(1));
                Assert.That(graph.CopyPlaybackSnapshots(0, snapshot), Is.EqualTo(1));
                Assert.That(snapshot[0].InstanceId, Is.EqualTo(2));
                Assert.That(snapshot[0].Time, Is.EqualTo(5d / 30d).Within(1e-6d));
            }
            finally
            {
                graph?.Dispose();
                if (asset != null) Object.DestroyImmediate(asset);
                if (clip != null) Object.DestroyImmediate(clip);
                Object.DestroyImmediate(actor);
            }
        }

        private static AnimationClip CreateClip(string name, float length)
        {
            var clip = new AnimationClip { name = name };
            clip.SetCurve(
                string.Empty,
                typeof(Transform),
                "localPosition.x",
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(length, 1f)));
            return clip;
        }

        private static AnimationNetworkIntent CreateIntent(
            AnimationDefinitionId definitionId,
            uint newEpoch,
            uint newGeneration,
            int startTick,
            AnimationNetworkIntentOperation operation = AnimationNetworkIntentOperation.Begin,
            AnimationNetworkIntentFlags flags = AnimationNetworkIntentFlags.Predicted)
        {
            return new AnimationNetworkIntent(
                newEpoch,
                newGeneration,
                55UL,
                definitionId,
                startTick,
                0,
                65536u,
                newGeneration,
                0,
                255,
                operation,
                AnimationLoopMode.Clamp,
                flags);
        }
    }
}
