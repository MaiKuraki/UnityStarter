using System;
using CycloneGames.GameplayTags.Core;
using NUnit.Framework;

namespace CycloneGames.GameplayTags.Tests.Editor
{
    public abstract class GameplayTagContractTestFixture
    {
        protected const string HierarchyRootName = "GameplayTags.Contract.Hierarchy.Root";
        protected const string SerializableTagName = "GameplayTags.Contract.Serializable.Root.Child";

        protected GameplayTag A { get; private set; }
        protected GameplayTag B { get; private set; }
        protected GameplayTag C { get; private set; }

        [SetUp]
        public void SetUpTags()
        {
            GameplayTagManager.ResetForTests();
            GameplayTagRedirector.ClearAll();
            GameplayTagHost.ClearRegisteredProjectTagSources();
            GameplayTagManager.RegisterDynamicTags(new[]
            {
                "GameplayTags.Contract.A",
                "GameplayTags.Contract.B",
                "GameplayTags.Contract.C",
                "GameplayTags.Contract.Hierarchy.Root.Child",
                "GameplayTags.Contract.Hierarchy.Root.Child.Grand",
                SerializableTagName
            });
            A = GameplayTagManager.Request("GameplayTags.Contract.A");
            B = GameplayTagManager.Request("GameplayTags.Contract.B");
            C = GameplayTagManager.Request("GameplayTags.Contract.C");
        }

        [TearDown]
        public void TearDownTags()
        {
            GameplayTagManager.ResetForTests();
            GameplayTagRedirector.ClearAll();
            GameplayTagHost.ClearRegisteredProjectTagSources();
        }

        protected static void Multiple(Action assertions) => assertions();

        protected static GameplayTagContainer Tags(params GameplayTag[] tags)
        {
            var container = new GameplayTagContainer();
            for (int i = 0; i < tags.Length; i++)
            {
                container.AddTag(tags[i]);
            }

            return container;
        }
    }
}
