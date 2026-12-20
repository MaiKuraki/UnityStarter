using System.Collections.Generic;
using CycloneGames.Choreography.Core;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CycloneGames.Choreography.AnimationRuntime.Tests
{
    public sealed class ChoreographyAnimationClipResolverTests
    {
        private sealed class Resolver : IUnityChoreographyResourceResolver
        {
            public readonly Dictionary<ChoreographyResourceReference, AnimationClip> Clips =
                new Dictionary<ChoreographyResourceReference, AnimationClip>();
            public int CallCount;

            public bool TryGetAsset<TAsset>(
                in ChoreographyResourceReference reference,
                out TAsset asset)
                where TAsset : Object
            {
                CallCount++;
                if (Clips.TryGetValue(reference, out AnimationClip clip))
                {
                    asset = clip as TAsset;
                    return asset != null;
                }

                asset = null;
                return false;
            }
        }

        [Test]
        public void ResolvesOnlyAnimationAndGenericResources()
        {
            var clip = new AnimationClip { name = "Resolved" };
            var reference = new ChoreographyResourceReference(
                "Assets/Animation.anim",
                ChoreographyResourceKind.Animation,
                tag: "Animation.Actor");
            var unsupported = new ChoreographyResourceReference(
                "Assets/Audio.ogg",
                ChoreographyResourceKind.AudioClip);
            var resolver = new Resolver();
            resolver.Clips.Add(reference, clip);
            var clipResolver = new ChoreographyAnimationClipResolver(resolver);

            try
            {
                Assert.IsTrue(clipResolver.TryResolve(in reference, out AnimationClip resolved));
                Assert.AreSame(clip, resolved);
                Assert.AreEqual(1, resolver.CallCount);

                Assert.IsFalse(clipResolver.TryResolve(in unsupported, out _));
                Assert.AreEqual(1, resolver.CallCount, "unsupported resource kinds should not query the resource owner");
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void MissingClipFailsClosed()
        {
            var reference = new ChoreographyResourceReference(
                "missing",
                ChoreographyResourceKind.Generic);
            var clipResolver = new ChoreographyAnimationClipResolver(new Resolver());

            Assert.IsFalse(clipResolver.TryResolve(in reference, out AnimationClip clip));
            Assert.IsNull(clip);
        }
    }
}
