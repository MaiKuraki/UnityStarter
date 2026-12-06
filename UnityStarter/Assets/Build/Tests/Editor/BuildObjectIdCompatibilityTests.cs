using System;
using System.Collections.Generic;
using System.IO;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class BuildObjectIdCompatibilityTests
    {
        private const string VersionBoundary = "UNITY_6000_6_OR_NEWER";

        [Test]
        public void Of_ReturnsZeroForNullAndDistinctSessionIdsForObjects()
        {
            Assert.That(UnityObjectId.Of(null), Is.EqualTo(UnityObjectId.None));

            var first = new GameObject(nameof(Of_ReturnsZeroForNullAndDistinctSessionIdsForObjects));
            var second = new GameObject(nameof(Of_ReturnsZeroForNullAndDistinctSessionIdsForObjects));
            try
            {
                Object firstTarget = first.transform;
                Object secondTarget = second.transform;

                ulong firstId = UnityObjectId.Of(firstTarget);
                ulong secondId = UnityObjectId.Of(secondTarget);

                Assert.That(firstId, Is.Not.EqualTo(UnityObjectId.None));
                Assert.That(secondId, Is.Not.EqualTo(UnityObjectId.None));
                Assert.That(firstId, Is.Not.EqualTo(secondId));
                Assert.That(UnityObjectId.Of(firstTarget), Is.EqualTo(firstId));

#if UNITY_6000_6_OR_NEWER
                Assert.That(firstId, Is.EqualTo(EntityId.ToULong(firstTarget.GetEntityId())));
#else
                Assert.That(
                    firstId,
                    Is.EqualTo(unchecked((ulong)(uint)firstTarget.GetInstanceID())));
#endif
            }
            finally
            {
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void Hash_IsStableAndUsesTheWidenedObjectIdentity()
        {
            var probe = new GameObject(nameof(Hash_IsStableAndUsesTheWidenedObjectIdentity));
            try
            {
                Object target = probe.transform;
                ulong id = UnityObjectId.Of(target);
                int expected = unchecked((int)(id ^ (id >> 32)));

                Assert.That(UnityObjectId.Hash(target), Is.EqualTo(expected));
                Assert.That(UnityObjectId.Hash(target), Is.EqualTo(UnityObjectId.Hash(target)));
                Assert.That(UnityObjectId.Hash(null), Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(probe);
            }
        }

        [Test]
        public void Shim_UsesTheSharedUnityVersionBoundaryAndFallbacks()
        {
            string expectedShimPath = GetShimPath();
            string source = File.ReadAllText(expectedShimPath);

            StringAssert.Contains("#if " + VersionBoundary, source);
            StringAssert.Contains("EntityId.ToULong(target.GetEntityId())", source);
            StringAssert.Contains("unchecked((ulong)(uint)target.GetInstanceID())", source);
        }

        [Test]
        public void BuildEditorSources_UseTheAdapterInsteadOfDirectInstanceIdReads()
        {
            string editorRoot = Path.Combine(
                Directory.GetCurrentDirectory(),
                "Assets",
                "Build",
                "Editor");
            string shimPath = Path.GetFullPath(GetShimPath());
            var offenders = new List<string>();
            foreach (string path in Directory.GetFiles(
                editorRoot,
                "*.cs",
                SearchOption.AllDirectories))
            {
                if (string.Equals(
                    Path.GetFullPath(path),
                    shimPath,
                    StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (File.ReadAllText(path).Contains("GetInstanceID()"))
                {
                    offenders.Add(path);
                }
            }

            Assert.That(offenders, Is.Empty);
        }

        private static string GetShimPath()
        {
            string shimPath = Path.Combine(
                Directory.GetCurrentDirectory(),
                "Assets",
                "Build",
                "Editor",
                "BuildPipeline",
                "Core",
                "Compatibility",
                "UnityEngineIdentityShim.cs");
            return shimPath;
        }
    }
}
