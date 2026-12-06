using CycloneGames.GameplayTags.Core;
using CycloneGames.GameplayTags.Unity.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.GameplayTags.Tests.Editor
{
    public sealed class GameplayTagPersistenceContractTests : GameplayTagContractTestFixture
    {
        [Test]
        public void SerializableBridge_NonPreservingReload_ReresolvesDurableNames()
        {
            var bridge = new SerializableGameplayTagContainer();
            bridge.LoadPersisted(new[] { SerializableTagName });
            Assert.That(bridge.ExplicitTagCount, Is.EqualTo(1));

            GameplayTagManager.Reload(false);
            GameplayTag current = GameplayTagManager.Request(SerializableTagName);

            Multiple(() =>
            {
                Assert.That(bridge.ExplicitTagCount, Is.EqualTo(1));
                Assert.That(bridge.GetExplicitTag(0).RuntimeIndex, Is.EqualTo(current.RuntimeIndex));
                Assert.That(bridge.Container.HasTagExact(current), Is.True);
                Assert.That(bridge.ExplicitTagNames, Is.EqualTo(new[] { SerializableTagName }));
            });
        }

        [Test]
        public void GameObjectContainer_PersistentTagsField_IsUnitySerialized()
        {
            var gameObject = new GameObject("GameplayTagPersistence");
            try
            {
                var component = gameObject.AddComponent<GameObjectGameplayTagContainer>();
                using var serialized = new SerializedObject(component);
                SerializedProperty persistent = serialized.FindProperty("m_PersistentTags");
                Assert.That(persistent, Is.Not.Null,
                    "Unity persistence must expose the configured persistent tags.");
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void Redirect_LoadPersisted_ResolvesAlias_AndEmptyRedirectHashPreservesRegistryHash()
        {
            ulong registryHash = GameplayTagManager.Current.ManifestHash;
            Assert.That(GameplayTagManager.ManifestHash, Is.EqualTo(registryHash));

            GameplayTagRedirector.AddRedirect("GameplayTags.Contract.A", "GameplayTags.Contract.B");
            ulong redirectedHash = GameplayTagManager.ManifestHash;
            var container = new GameplayTagContainer();
            container.LoadPersisted(new[] { "GameplayTags.Contract.A" });

            Multiple(() =>
            {
                Assert.That(container.ExplicitTagCount, Is.EqualTo(1));
                Assert.That(container.GetExplicitTag(0), Is.EqualTo(B));
                Assert.That(redirectedHash, Is.Not.EqualTo(registryHash));
                Assert.That(GameplayTagManager.ManifestHash, Is.EqualTo(redirectedHash));
            });
        }
    }
}
