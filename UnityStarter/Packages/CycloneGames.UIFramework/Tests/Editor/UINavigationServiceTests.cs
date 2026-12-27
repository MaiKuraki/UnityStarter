using System;
using System.Collections.Generic;
using CycloneGames.UIFramework.Runtime;
using NUnit.Framework;

namespace CycloneGames.UIFramework.Tests.Editor
{
    public sealed class UINavigationServiceTests
    {
        private UINavigationService _navigation;
        private List<string> _ids;
        private List<UINavigationEntry> _history;

        [SetUp]
        public void SetUp()
        {
            _navigation = new UINavigationService(8);
            _ids = new List<string>(16);
            _history = new List<UINavigationEntry>(16);
        }

        [Test]
        public void Register_RejectsInvalidEdgesWithoutMutatingGraph()
        {
            Assert.IsFalse(_navigation.Register(null));
            Assert.IsFalse(_navigation.Register(string.Empty));
            Assert.IsFalse(_navigation.Register("Self", "Self"));
            Assert.IsFalse(_navigation.Register("Child", "Missing"));

            Assert.IsTrue(_navigation.Register("Root"));
            object originalContext = new object();
            Assert.IsTrue(_navigation.Register("Child", "Root", originalContext));
            Assert.IsFalse(_navigation.Register("Child", null, new object()));

            Assert.AreEqual(2, _navigation.CopyHistory(_history));
            Assert.AreEqual("Child", _navigation.CurrentWindow);
            Assert.AreEqual("Root", _navigation.GetOpener("Child"));
            Assert.AreSame(originalContext, _navigation.GetContext("Child"));
        }

        [Test]
        public void CopyQueries_ClearAndReuseCallerBuffersInStableOrder()
        {
            _navigation.Register("Root");
            _navigation.Register("Inventory", "Root");
            _navigation.Register("Settings", "Root");
            _navigation.Register("Details", "Inventory");

            _ids.Add("stale");
            Assert.AreEqual(2, _navigation.CopyAncestors("Details", _ids));
            CollectionAssert.AreEqual(new[] { "Root", "Inventory" }, _ids);

            _ids.Add("stale");
            Assert.AreEqual(2, _navigation.CopyChildren("Root", _ids));
            CollectionAssert.AreEqual(new[] { "Inventory", "Settings" }, _ids);

            _history.Add(default);
            Assert.AreEqual(4, _navigation.CopyHistory(_history));
            CollectionAssert.AreEqual(
                new[] { "Root", "Inventory", "Settings", "Details" },
                new[]
                {
                    _history[0].WindowId,
                    _history[1].WindowId,
                    _history[2].WindowId,
                    _history[3].WindowId,
                });
            Assert.Less(_history[0].Sequence, _history[1].Sequence);
            Assert.Less(_history[1].Sequence, _history[2].Sequence);
            Assert.Less(_history[2].Sequence, _history[3].Sequence);
        }

        [Test]
        public void Unregister_Reparent_ReconnectsChildrenAndReportsOnlyRemovedRoot()
        {
            RegisterHierarchy();

            Assert.IsTrue(_navigation.Unregister("Inventory", ChildClosePolicy.Reparent, _ids));

            CollectionAssert.AreEqual(new[] { "Inventory" }, _ids);
            Assert.AreEqual("Root", _navigation.GetOpener("Sword"));
            Assert.AreEqual("Root", _navigation.GetOpener("Shield"));
            _navigation.CopyChildren("Root", _ids);
            CollectionAssert.AreEqual(new[] { "Sword", "Shield" }, _ids);
            Assert.AreEqual("Shield", _navigation.CurrentWindow);
        }

        [Test]
        public void Unregister_Detach_PreservesChildrenAsRoots()
        {
            RegisterHierarchy();

            Assert.IsTrue(_navigation.Unregister("Inventory", ChildClosePolicy.Detach, _ids));

            CollectionAssert.AreEqual(new[] { "Inventory" }, _ids);
            Assert.IsNull(_navigation.GetOpener("Sword"));
            Assert.IsNull(_navigation.GetOpener("Shield"));
            Assert.IsNull(_navigation.ResolveBackTarget("Sword"));
            Assert.AreEqual("Shield", _navigation.CurrentWindow);
        }

        [Test]
        public void Unregister_Cascade_UsesStableParentBeforeChildDepthFirstOrder()
        {
            _navigation.Register("Root");
            _navigation.Register("Inventory", "Root");
            _navigation.Register("Sword", "Inventory");
            _navigation.Register("SwordDetails", "Sword");
            _navigation.Register("Shield", "Inventory");

            Assert.IsTrue(_navigation.Unregister("Inventory", ChildClosePolicy.Cascade, _ids));

            CollectionAssert.AreEqual(
                new[] { "Inventory", "Sword", "SwordDetails", "Shield" },
                _ids);
            Assert.AreEqual(1, _navigation.CopyHistory(_history));
            Assert.AreEqual("Root", _history[0].WindowId);
            Assert.AreEqual("Root", _navigation.CurrentWindow);
            Assert.IsFalse(_navigation.CanNavigateBack);
        }

        [Test]
        public void Unregister_InvalidRequest_ClearsCallerBufferAndPreservesGraph()
        {
            _navigation.Register("Root");
            _ids.Add("stale");

            Assert.IsFalse(_navigation.Unregister("Missing", ChildClosePolicy.Cascade, _ids));

            Assert.IsEmpty(_ids);
            Assert.AreEqual("Root", _navigation.CurrentWindow);
            Assert.AreEqual(1, _navigation.CopyHistory(_history));
        }

        [Test]
        public void Unregister_UndefinedPolicy_PreservesCallerBufferAndGraph()
        {
            RegisterHierarchy();
            _ids.Add("stale");

            Assert.IsFalse(_navigation.Unregister("Inventory", (ChildClosePolicy)999, _ids));

            CollectionAssert.AreEqual(new[] { "stale" }, _ids);
            Assert.AreEqual("Shield", _navigation.CurrentWindow);
            Assert.AreEqual(4, _navigation.CopyHistory(_history));
        }

        [Test]
        public void Clear_ReleasesEntriesAndResetsSequence()
        {
            _navigation.Register("Root", context: new object());
            _navigation.Register("Child", "Root", new object());

            _navigation.Clear();

            Assert.IsNull(_navigation.CurrentWindow);
            Assert.IsFalse(_navigation.CanNavigateBack);
            Assert.AreEqual(0, _navigation.CopyHistory(_history));
            Assert.IsNull(_navigation.GetContext("Root"));

            Assert.IsTrue(_navigation.Register("AfterClear"));
            _navigation.CopyHistory(_history);
            Assert.AreEqual(1L, _history[0].Sequence);
        }

        [Test]
        public void CallerBufferedQueries_AfterWarmup_DoNotAllocate()
        {
            _navigation.Register("Root");
            _navigation.Register("Inventory", "Root");
            _navigation.Register("Details", "Inventory");

            for (int i = 0; i < 32; i++)
            {
                _navigation.CopyAncestors("Details", _ids);
                _navigation.CopyChildren("Root", _ids);
                _navigation.CopyHistory(_history);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 256; i++)
            {
                _navigation.CopyAncestors("Details", _ids);
                _navigation.CopyChildren("Root", _ids);
                _navigation.CopyHistory(_history);
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, allocated);
        }

        [Test]
        public void NullCallerBuffers_AreRejected()
        {
            Assert.Throws<ArgumentNullException>(() => _navigation.CopyAncestors("Any", null));
            Assert.Throws<ArgumentNullException>(() => _navigation.CopyChildren("Any", null));
            Assert.Throws<ArgumentNullException>(() => _navigation.CopyHistory(null));
            Assert.Throws<ArgumentNullException>(
                () => _navigation.Unregister("Any", ChildClosePolicy.Reparent, null));
        }

        [Test]
        public void CurrentWindow_ConsecutiveRegisterAndSequentialUnregister_ExposesRegistrationTail()
        {
            IUINavigationService view = _navigation;
            Assert.IsNull(view.CurrentWindow);

            Assert.IsTrue(_navigation.Register("Root"));
            Assert.AreEqual("Root", view.CurrentWindow);
            Assert.IsFalse(_navigation.CanNavigateBack);

            Assert.IsTrue(_navigation.Register("A", "Root"));
            Assert.AreEqual("A", view.CurrentWindow);
            Assert.IsTrue(_navigation.CanNavigateBack);

            Assert.IsTrue(_navigation.Register("B", "Root"));
            Assert.AreEqual("B", view.CurrentWindow);

            Assert.IsTrue(_navigation.Register("C"));
            Assert.AreEqual("C", view.CurrentWindow);
            Assert.IsFalse(_navigation.CanNavigateBack,
                "CurrentWindow follows registration tail even when that node is a root without opener.");

            Assert.IsTrue(_navigation.Unregister("C", ChildClosePolicy.Reparent, _ids));
            Assert.AreEqual("B", view.CurrentWindow);
            Assert.IsTrue(_navigation.CanNavigateBack);

            Assert.IsTrue(_navigation.Unregister("B", ChildClosePolicy.Detach, _ids));
            Assert.AreEqual("A", view.CurrentWindow);

            Assert.IsTrue(_navigation.Unregister("A", ChildClosePolicy.Cascade, _ids));
            Assert.AreEqual("Root", view.CurrentWindow);

            Assert.IsTrue(_navigation.Unregister("Root", ChildClosePolicy.Reparent, _ids));
            Assert.IsNull(view.CurrentWindow);
            Assert.IsFalse(_navigation.CanNavigateBack);
        }

        [TestCase("FlatChain", "N4", ChildClosePolicy.Reparent, "N3", "N4", 1, "N3", "N2")]
        [TestCase("FlatChain", "N4", ChildClosePolicy.Detach, "N3", "N4", 1, "N3", "N2")]
        [TestCase("FlatChain", "N4", ChildClosePolicy.Cascade, "N3", "N4", 1, "N3", "N2")]
        [TestCase("FlatChain", "N2", ChildClosePolicy.Reparent, "N4", "N2", 1, "N3", "N1")]
        [TestCase("FlatChain", "N2", ChildClosePolicy.Detach, "N4", "N2", 1, "N3", null)]
        [TestCase("FlatChain", "N2", ChildClosePolicy.Cascade, "N1", "N2", 3, null, null)]
        [TestCase("InterleavedBranch", "Inventory", ChildClosePolicy.Reparent, "Sub", "Inventory", 1, "Sub", "Root")]
        [TestCase("InterleavedBranch", "Inventory", ChildClosePolicy.Detach, "Sub", "Inventory", 1, "Sub", null)]
        [TestCase("InterleavedBranch", "Inventory", ChildClosePolicy.Cascade, "Other", "Inventory", 2, null, null)]
        [TestCase("InterleavedBranch", "Other", ChildClosePolicy.Reparent, "Sub", "Other", 1, "Sub", "Inventory")]
        public void CurrentWindow_TailAndNonTailRemovalByPolicy_ReturnsExactRegistrationTail(
            string scenario,
            string removeId,
            ChildClosePolicy policy,
            string expectedCurrent,
            string expectedFirstAffected,
            int expectedAffectedCount,
            string probedChildId,
            string expectedProbedOpener)
        {
            if (scenario == "FlatChain")
            {
                _navigation.Register("N1");
                _navigation.Register("N2", "N1");
                _navigation.Register("N3", "N2");
                _navigation.Register("N4", "N3");
            }
            else
            {
                _navigation.Register("Root");
                _navigation.Register("Inventory", "Root");
                _navigation.Register("Other");
                _navigation.Register("Sub", "Inventory");
            }

            Assert.IsTrue(_navigation.Unregister(removeId, policy, _ids));

            Assert.AreEqual(expectedAffectedCount, _ids.Count);
            Assert.AreEqual(expectedFirstAffected, _ids[0]);
            Assert.AreEqual(expectedCurrent, _navigation.CurrentWindow);
            if (probedChildId != null)
            {
                Assert.AreEqual(expectedProbedOpener, _navigation.GetOpener(probedChildId));
            }

            _navigation.Clear();
            Assert.IsNull(_navigation.CurrentWindow);
            Assert.IsFalse(_navigation.CanNavigateBack);
        }

        [Test]
        public void CurrentWindow_RejectedUnregisterAndClear_PreserveOrResetExactValue()
        {
            _navigation.Register("Root");
            _navigation.Register("Child", "Root");
            Assert.AreEqual("Child", _navigation.CurrentWindow);

            Assert.IsFalse(_navigation.Unregister("Missing", ChildClosePolicy.Cascade, _ids));
            Assert.AreEqual("Child", _navigation.CurrentWindow);

            Assert.IsFalse(_navigation.Unregister("Child", (ChildClosePolicy)999, _ids));
            Assert.AreEqual("Child", _navigation.CurrentWindow);
            Assert.AreEqual("Root", _navigation.GetOpener("Child"));

            Assert.IsFalse(_navigation.Unregister(null, ChildClosePolicy.Reparent, _ids));
            Assert.AreEqual("Child", _navigation.CurrentWindow);

            _navigation.Clear();
            Assert.IsNull(_navigation.CurrentWindow);
            Assert.IsTrue(_navigation.Register("AfterClear"));
            Assert.AreEqual("AfterClear", _navigation.CurrentWindow);
        }

        private void RegisterHierarchy()
        {
            _navigation.Register("Root");
            _navigation.Register("Inventory", "Root");
            _navigation.Register("Sword", "Inventory");
            _navigation.Register("Shield", "Inventory");
        }
    }
}
