using System;
using NUnit.Framework;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace CycloneGames.GameplayAbilities.AnimationRuntime.Tests
{
    public sealed class PackageDependencyDirectionTests
    {
        [Test]
        public void CoreAssembliesDoNotReferenceAnimationAdapters()
        {
            AssertNoReferences(
                "Assets/ThirdParty/CycloneGames/CycloneGames.GameplayFramework/Runtime/Scripts/"
                + "CycloneGames.GameplayFramework.Runtime.asmdef",
                "CycloneGames.GameplayFramework.AnimationRuntime");
            AssertNoReferences(
                "Assets/ThirdParty/CycloneGames/CycloneGames.GameplayAbilities/Core/"
                + "CycloneGames.GameplayAbilities.Core.asmdef",
                "CycloneGames.GameplayAbilities.AnimationRuntime",
                "CycloneGames.GameplayAbilities.Choreography");
            AssertNoReferences(
                "Assets/ThirdParty/CycloneGames/CycloneGames.GameplayAbilities/Runtime/"
                + "CycloneGames.GameplayAbilities.Runtime.asmdef",
                "CycloneGames.GameplayAbilities.AnimationRuntime",
                "CycloneGames.GameplayAbilities.Choreography");
            AssertNoReferences(
                "Assets/ThirdParty/CycloneGames/CycloneGames.Choreography/Core/"
                + "CycloneGames.Choreography.Core.asmdef",
                "CycloneGames.GameplayAbilities.Choreography");
        }

        private static void AssertNoReferences(string path, params string[] forbidden)
        {
            AssemblyDefinitionAsset asset =
                AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(path);
            Assert.That(asset, Is.Not.Null, path);
            AssemblyDefinition definition =
                JsonUtility.FromJson<AssemblyDefinition>(asset.text);
            Assert.That(definition, Is.Not.Null, path);

            for (int i = 0; i < forbidden.Length; i++)
            {
                Assert.That(definition.References, Has.No.Member(forbidden[i]), path + " -> " + forbidden[i]);
            }
        }

        [Serializable]
        private sealed class AssemblyDefinition
        {
            [SerializeField] private string[] references;

            public string[] References => references;
        }
    }
}
