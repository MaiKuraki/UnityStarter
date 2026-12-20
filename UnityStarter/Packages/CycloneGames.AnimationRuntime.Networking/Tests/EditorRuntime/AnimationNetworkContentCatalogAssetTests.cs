using System;
using System.Reflection;
using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CycloneGames.AnimationRuntime.Networking.Tests
{
    public sealed class AnimationNetworkContentCatalogAssetTests
    {
        [Test]
        public void UnitySerializationIsLimitedToTheAuthoringWrapper()
        {
            Assert.That(
                typeof(AnimationNetworkClipAuthoringEntry).GetCustomAttribute<SerializableAttribute>(),
                Is.Not.Null);

            Assert.That(
                typeof(AnimationNetworkContentDefinition).GetCustomAttribute<SerializableAttribute>(),
                Is.Null);
            Assert.That(
                typeof(AnimationNetworkContentEntry).GetCustomAttribute<SerializableAttribute>(),
                Is.Null);
            Assert.That(
                typeof(AnimationNetworkIntent).GetCustomAttribute<SerializableAttribute>(),
                Is.Null);
            Assert.That(
                typeof(AnimationNetworkIntentAcknowledgement).GetCustomAttribute<SerializableAttribute>(),
                Is.Null);
            Assert.That(
                typeof(AnimationNetworkResyncRequest).GetCustomAttribute<SerializableAttribute>(),
                Is.Null);
            Assert.That(
                typeof(AnimationNetworkProjectedIntent).GetCustomAttribute<SerializableAttribute>(),
                Is.Null);
            Assert.That(
                typeof(AnimationNetworkTimeSnapshot).GetCustomAttribute<SerializableAttribute>(),
                Is.Null);
        }

        [Test]
        public void AuthoringAssetBuildsCoreCatalogAndLocalReferenceMap()
        {
            var clip = new AnimationClip { name = "NetworkAttack" };
            AnimationNetworkContentCatalogAsset asset = null;
            try
            {
                asset = ScriptableObject.CreateInstance<AnimationNetworkContentCatalogAsset>();
                asset.Configure(new[]
                {
                    new AnimationNetworkClipAuthoringEntry
                    {
                        StableKey = "Character.Attack",
                        Revision = "4",
                        ClipReference = AnimationClipReference.FromClip(clip),
                        Layer = 2,
                        SectionId = 7,
                        Loop = AnimationLoopMode.Clamp,
                        Speed = 1.25f,
                        RootMotionPolicy = new AnimationRootMotionPolicy(
                            AnimationRootMotionMode.Provide,
                            RootMotionAxis.Horizontal | RootMotionAxis.Rotation,
                            0.5f,
                            0.75f,
                            0.2f,
                            0.8f)
                    }
                });

                AnimationNetworkRuntimeContentCatalog catalog = asset.BuildCatalog();
                AnimationDefinitionId id = AnimationNetworkContentCatalogBuilder.ComputeDefinitionId(
                    AnimationNetworkDefinitionKind.Clip,
                    "Character.Attack");

                Assert.That(catalog.CoreCatalog.Count, Is.EqualTo(1));
                Assert.That(catalog.TryGetEntry(id, out AnimationNetworkContentEntry entry), Is.True);
                Assert.That(entry.Layer, Is.EqualTo(2));
                Assert.That(entry.SectionId, Is.EqualTo(7));
                Assert.That(entry.SpeedQ16, Is.EqualTo(81920u));
                Assert.That(entry.RootMotionMode, Is.EqualTo((byte)AnimationRootMotionMode.Provide));
                Assert.That(catalog.TryGetReference(id, out AnimationClipReference reference), Is.True);
                Assert.That(reference.TryGetEmbeddedClip(out AnimationClip resolved), Is.True);
                Assert.That(resolved, Is.SameAs(clip));
            }
            finally
            {
                if (asset != null) Object.DestroyImmediate(asset);
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void InvalidAuthoringEntriesFailBeforeAStudioHandshakeIsBuilt()
        {
            AnimationNetworkContentCatalogAsset asset = null;
            try
            {
                asset = ScriptableObject.CreateInstance<AnimationNetworkContentCatalogAsset>();
                asset.Configure(new[]
                {
                    new AnimationNetworkClipAuthoringEntry
                    {
                        StableKey = " ",
                        Revision = "1",
                        ClipReference = default,
                        Layer = 0,
                        Loop = AnimationLoopMode.Clamp,
                        Speed = 1f
                    }
                });

                Assert.Throws<System.InvalidOperationException>(() => asset.BuildCatalog());
            }
            finally
            {
                if (asset != null) Object.DestroyImmediate(asset);
            }
        }
    }
}
