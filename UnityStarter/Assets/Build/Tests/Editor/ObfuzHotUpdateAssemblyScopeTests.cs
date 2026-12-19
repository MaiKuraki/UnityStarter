using System;
using System.Collections.Generic;
using Build.Pipeline.Editor;
using NUnit.Framework;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class ObfuzHotUpdateAssemblyScopeTests
    {
        [Test]
        public void Resolve_SeparatesExplicitObfuscationSetFromMembers()
        {
            ObfuzHotUpdateAssemblyScope scope =
                ObfuzHotUpdateAssemblyScopeResolver.Resolve(
                    new[]
                    {
                        Member("HotUpdate.Core"),
                        Member("HotUpdate.Entry", "HotUpdate.Core"),
                        Member(
                            "External.Package",
                            "HotUpdate.Core",
                            "HotUpdate.Entry"),
                        Member("HotUpdate.Standalone")
                    },
                    new[] { "HotUpdate.Core", "Obfuz.Runtime" },
                    new[]
                    {
                        "HotUpdate.Core",
                        "Obfuz.Runtime",
                        "External.Package",
                        "HotUpdate.Entry"
                    });

            CollectionAssert.AreEqual(
                new[]
                {
                    "External.Package",
                    "HotUpdate.Core",
                    "HotUpdate.Entry",
                    "HotUpdate.Standalone"
                },
                scope.HotUpdateAssemblyNames);
            CollectionAssert.AreEqual(
                new[] { "HotUpdate.Core" },
                scope.ObfuscatedAssemblyNames);
            CollectionAssert.AreEqual(
                new[] { "External.Package", "HotUpdate.Entry" },
                scope.NonObfuscatedButReferencingObfuscatedAssemblyNames);
        }

        [Test]
        public void Resolve_ObfuzRuntimeReference_MarksUnobfuscatedMemberPassthrough()
        {
            ObfuzHotUpdateAssemblyScope scope =
                ObfuzHotUpdateAssemblyScopeResolver.Resolve(
                    new[] { Member("External.ObfuzUser", "Obfuz.Runtime") },
                    new[] { "Gameplay.HotUpdate", "Obfuz.Runtime" },
                    new[]
                    {
                        "Gameplay.HotUpdate",
                        "Obfuz.Runtime",
                        "External.ObfuzUser"
                    });

            CollectionAssert.AreEqual(
                new[] { "External.ObfuzUser" },
                scope.HotUpdateAssemblyNames);
            CollectionAssert.IsEmpty(scope.ObfuscatedAssemblyNames);
            CollectionAssert.AreEqual(
                new[] { "External.ObfuzUser" },
                scope.NonObfuscatedButReferencingObfuscatedAssemblyNames);
        }

        [Test]
        public void Resolve_NoExplicitObfuscationSet_LeavesMembersUnobfuscated()
        {
            ObfuzHotUpdateAssemblyScope scope =
                ObfuzHotUpdateAssemblyScopeResolver.Resolve(
                    new[]
                    {
                        Member("HotUpdate.Core"),
                        Member("HotUpdate.Entry", "HotUpdate.Core")
                    },
                    Array.Empty<string>(),
                    Array.Empty<string>());

            CollectionAssert.AreEqual(
                new[] { "HotUpdate.Core", "HotUpdate.Entry" },
                scope.HotUpdateAssemblyNames);
            CollectionAssert.IsEmpty(scope.ObfuscatedAssemblyNames);
            CollectionAssert.IsEmpty(
                scope.NonObfuscatedButReferencingObfuscatedAssemblyNames);
        }

        [Test]
        public void Resolve_ExtraObfuscatedAssembly_IsNotAddedToHotUpdateMembers()
        {
            ObfuzHotUpdateAssemblyScope scope =
                ObfuzHotUpdateAssemblyScopeResolver.Resolve(
                    new[] { Member("HotUpdate.Core") },
                    new[] { "HotUpdate.Core", "Gameplay.AOT" },
                    new[] { "HotUpdate.Core", "Gameplay.AOT" });

            CollectionAssert.AreEqual(
                new[] { "HotUpdate.Core" },
                scope.HotUpdateAssemblyNames);
            CollectionAssert.AreEqual(
                new[] { "HotUpdate.Core" },
                scope.ObfuscatedAssemblyNames);
            CollectionAssert.IsEmpty(
                scope.NonObfuscatedButReferencingObfuscatedAssemblyNames);
        }

        [Test]
        public void Resolve_DuplicateMember_FailsClosed()
        {
            Assert.Throws<InvalidOperationException>(() =>
                ObfuzHotUpdateAssemblyScopeResolver.Resolve(
                    new[]
                    {
                        Member("HotUpdate.Core"),
                        Member("HotUpdate.Core")
                    },
                    new[] { "HotUpdate.Core" },
                    new[] { "HotUpdate.Core" }));
        }

        [Test]
        public void Resolve_NullMember_FailsClosed()
        {
            Assert.Throws<ArgumentException>(() =>
                ObfuzHotUpdateAssemblyScopeResolver.Resolve(
                    new ResolvedHotUpdateAssembly[] { null },
                    Array.Empty<string>(),
                    Array.Empty<string>()));
        }

        [Test]
        public void Resolve_InvalidExplicitObfuscationName_FailsClosed()
        {
            Assert.Throws<ArgumentException>(() =>
                ObfuzHotUpdateAssemblyScopeResolver.Resolve(
                    new[] { Member("HotUpdate.Core") },
                    new[] { " HotUpdate.Core" },
                    new[] { "HotUpdate.Core" }));
        }

        [Test]
        public void Resolve_UnconfiguredPassthroughReference_FailsClosed()
        {
            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(() =>
                    ObfuzHotUpdateAssemblyScopeResolver.Resolve(
                        new[]
                        {
                            Member("External.Package", "HotUpdate.Core")
                        },
                        new[] { "HotUpdate.Core" },
                        new[] { "HotUpdate.Core" }));

            StringAssert.Contains("External.Package", exception.Message);
            StringAssert.Contains("HotUpdate.Core", exception.Message);
        }

        private static ResolvedHotUpdateAssembly Member(
            string name,
            params string[] references)
        {
            return new ResolvedHotUpdateAssembly(
                name,
                "Assets/Tests/" + name + ".asmdef",
                null,
                references,
                isEditorOnly: false,
                isTestAssembly: false);
        }
    }
}
