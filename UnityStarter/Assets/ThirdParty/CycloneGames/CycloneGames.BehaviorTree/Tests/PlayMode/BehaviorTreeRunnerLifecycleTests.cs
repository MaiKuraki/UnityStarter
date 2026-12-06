using System;
using System.Collections;
using System.Reflection;
using CycloneGames.BehaviorTree.Runtime;
using CycloneGames.BehaviorTree.Runtime.Components;
using CycloneGames.BehaviorTree.Core;
using CycloneGames.BehaviorTree.Runtime.Nodes;
using CycloneGames.BehaviorTree.Runtime.Nodes.Actions;
using CycloneGames.BehaviorTree.Runtime.Nodes.Compositors;
using CycloneGames.BehaviorTree.Tests.Support;
using CycloneGames.Logging;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using CycloneGames.UnityObjectIdentity;

namespace CycloneGames.BehaviorTree.Tests.PlayMode
{
    public sealed class BehaviorTreeRunnerLifecycleTests
    {
        [UnitySetUp]
        public IEnumerator EnsureExplicitManagers()
        {
            BTTickManagerComponent.CreateInstance();
            BTPriorityTickManagerComponent.CreateInstance();
            yield return null;
        }

        [UnityTest]
        public IEnumerator ManagedRunner_PauseDisableStopAndPlayOwnManagerRegistration()
        {
            yield return VerifyManagedLifecycle(TickMode.Managed);
        }

        [UnityTest]
        public IEnumerator PriorityRunner_PauseDisableStopAndPlayOwnManagerRegistration()
        {
            yield return VerifyManagedLifecycle(TickMode.PriorityManaged);
        }

        [UnityTest]
        public IEnumerator ManagedRunner_ReRegistersAfterManagerRecreation()
        {
            yield return VerifyManagerRecreation(TickMode.Managed);
        }

        [UnityTest]
        public IEnumerator PriorityRunner_ReRegistersAfterManagerRecreation()
        {
            yield return VerifyManagerRecreation(TickMode.PriorityManaged);
        }

        [UnityTest]
        public IEnumerator DuplicateTickManagerDestroysOnlyDuplicateComponent()
        {
            BTTickManagerComponent primary = BTTickManagerComponent.Instance;
            var duplicateObject = new GameObject("Duplicate-BTTickManager");
            duplicateObject.AddComponent<BTTickManagerComponent>();

            yield return null;

            Assert.That(duplicateObject != null, Is.True);
            Assert.That(duplicateObject.GetComponent<BTTickManagerComponent>(), Is.Null);
            Assert.That(BTTickManagerComponent.Instance, Is.SameAs(primary));
            Object.Destroy(duplicateObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DuplicatePriorityTickManagerDestroysOnlyDuplicateComponent()
        {
            BTPriorityTickManagerComponent primary = BTPriorityTickManagerComponent.Instance;
            var duplicateObject = new GameObject("Duplicate-BTPriorityTickManager");
            duplicateObject.AddComponent<BTPriorityTickManagerComponent>();

            yield return null;

            Assert.That(duplicateObject != null, Is.True);
            Assert.That(duplicateObject.GetComponent<BTPriorityTickManagerComponent>(), Is.Null);
            Assert.That(BTPriorityTickManagerComponent.Instance, Is.SameAs(primary));
            Object.Destroy(duplicateObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ManagedRunner_UsesDeterministicSceneManager()
        {
            yield return VerifyPreAwakeManagerSelection(TickMode.Managed);
        }

        [UnityTest]
        public IEnumerator PriorityRunner_UsesDeterministicSceneManager()
        {
            yield return VerifyPreAwakeManagerSelection(TickMode.PriorityManaged);
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator AuthoringAssetMutators_RejectDuringPlayMode()
        {
            var tree = ScriptableObject.CreateInstance<Runtime.BehaviorTree>();
            var root = ScriptableObject.CreateInstance<BTRootNode>();
            var child = ScriptableObject.CreateInstance<WaitNode>();
            var composite = ScriptableObject.CreateInstance<SequencerNode>();
            var validationNode = ScriptableObject.CreateInstance<PlayModeValidationCountingNode>();
            try
            {
                tree.Root = root;
                tree.Nodes.Add(root);
                root.Tree = tree;
                child.Tree = tree;

                Assert.Throws<InvalidOperationException>(() => tree.CreateNode(typeof(WaitNode)));
                Assert.Throws<InvalidOperationException>(() => tree.AddNode(child));
                Assert.Throws<InvalidOperationException>(() => tree.DeleteNode(root));
                Assert.Throws<InvalidOperationException>(() => tree.AddChild(root, child));
                Assert.Throws<InvalidOperationException>(() => tree.RemoveChild(root, child));
                Assert.Throws<InvalidOperationException>(() => tree.NormalizeCompositeChildren(composite));
                Assert.Throws<InvalidOperationException>(tree.NotifyTreeChanged);

                tree.Nodes.Add(null);
                tree.OnValidate();
                validationNode.OnValidate();
                Assert.That(tree.Nodes, Has.Count.EqualTo(2));
                Assert.That(tree.Nodes[1], Is.Null);
                Assert.That(root.Child, Is.Null);
                Assert.That(validationNode.ValidationCount, Is.Zero);
            }
            finally
            {
                Object.Destroy(validationNode);
                Object.Destroy(composite);
                Object.Destroy(child);
                Object.Destroy(root);
                Object.Destroy(tree);
            }

            yield return null;
        }
#endif

        [UnityTest]
        public IEnumerator Runner_PlayBlackboardObserverFailureLeavesStoppedAndUnregistered()
        {
            const int observedKey = 8123;
            Runtime.BehaviorTree asset = CreateLongRunningTree();
            var gameObject = new GameObject("BehaviorTreeRunner-PlayFailure");
            gameObject.SetActive(false);
            BTRunnerComponent runner = gameObject.AddComponent<BTRunnerComponent>();
            SetField(runner, "behaviorTree", asset);
            SetField(runner, "_tickMode", TickMode.Managed);
            SetField(runner, "_startOnAwake", false);
            gameObject.SetActive(true);
            yield return null;

            runner.Play();
            RuntimeBehaviorTree runtimeTree = runner.RuntimeTree;
            runtimeTree.Blackboard.SetInt(observedKey, 1);
            BlackboardObserverCallback throwingObserver = (_, _) =>
                throw new InvalidOperationException("Expected observer failure.");
            runtimeTree.Blackboard.AddObserver(observedKey, throwingObserver);
            runner.Stop();

            Assert.Throws<AggregateException>(() => runner.Play());
            Assert.That(runner.RuntimeTree, Is.SameAs(runtimeTree));
            Assert.That(runtimeTree.IsStopped, Is.True);
            Assert.That(runner.IsStopped, Is.True);
            Assert.That(runner.IsPaused, Is.True);
            Assert.That(BTTickManagerComponent.Instance.TreeCount, Is.Zero);

            runtimeTree.Blackboard.RemoveObserver(observedKey, throwingObserver);
            Object.Destroy(gameObject);
            yield return null;
            DestroyTree(asset);
        }

        [UnityTest]
        public IEnumerator Runner_CompileFailureKeepsRuntimeNullAndStopped()
        {
            Runtime.BehaviorTree invalidAsset = ScriptableObject.CreateInstance<Runtime.BehaviorTree>();
            var gameObject = new GameObject("BehaviorTreeRunner-CompileFailure");
            gameObject.SetActive(false);
            BTRunnerComponent runner = gameObject.AddComponent<BTRunnerComponent>();
            SetField(runner, "behaviorTree", invalidAsset);
            SetField(runner, "_startOnAwake", false);
            gameObject.SetActive(true);
            yield return null;

            RecordedLogEntry[] entries;
            using (var logs = new RecordingLogWriterScope("CycloneGames.BehaviorTree"))
            {
                Assert.DoesNotThrow(runner.Play);
                entries = logs.Snapshot();
            }

            Assert.That(entries, Has.Length.EqualTo(2));
            Assert.That(entries[0].Severity, Is.EqualTo(LogSeverity.Error));
            Assert.That(entries[0].Category, Is.EqualTo("CycloneGames.BehaviorTree"));
            Assert.That(entries[0].Message, Is.EqualTo("Behavior tree compilation failed."));
            Assert.That(entries[0].Exception, Is.Not.Null);
            Assert.That(entries[1].Severity, Is.EqualTo(LogSeverity.Error));
            Assert.That(entries[1].Category, Is.EqualTo("CycloneGames.BehaviorTree"));
            Assert.That(
                entries[1].Message,
                Is.EqualTo("Behavior tree compilation returned null on BehaviorTreeRunner-CompileFailure."));
            Assert.That(entries[1].Exception, Is.Null);

            Assert.That(runner.RuntimeTree, Is.Null);
            Assert.That(runner.IsStopped, Is.True);
            Assert.That(runner.IsPaused, Is.True);

            Object.Destroy(gameObject);
            Object.Destroy(invalidAsset);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Runner_ManualPlayRestoresStrictSchemaDefaultsAndInitialObjects()
        {
            const string RetryKey = "RetryCount";
            const string TargetKey = "Target";
            const int DefaultRetryCount = 3;
            Runtime.BehaviorTree asset = CreateLongRunningTree();
            ConfigureStrictSchema(asset, RetryKey, DefaultRetryCount, TargetKey);

            var initialTarget = new GameObject("BehaviorTreeRunner-InitialTarget");
            var replacementTarget = new GameObject("BehaviorTreeRunner-ReplacementTarget");
            var runnerObject = new GameObject("BehaviorTreeRunner-StrictSchema");
            runnerObject.SetActive(false);
            BTRunnerComponent runner = runnerObject.AddComponent<BTRunnerComponent>();
            SetField(runner, "behaviorTree", asset);
            SetField(runner, "_tickMode", TickMode.Manual);
            SetField(runner, "_startOnAwake", false);
            SetInitialObject(runner, TargetKey, initialTarget);
            runnerObject.SetActive(true);
            yield return null;

            Assert.That(asset.TryGetRuntimeBlackboardSchema(
                out RuntimeBlackboardSchema schema,
                out string schemaError), Is.True, schemaError);
            Assert.That(schema, Is.Not.Null);
            Assert.That(schema.Count, Is.EqualTo(2));

            runner.Play();

            RuntimeBlackboard blackboard = runner.RuntimeTree.Blackboard;
            Assert.That(blackboard.Schema, Is.SameAs(schema));
            Assert.That(blackboard.GetInt(RetryKey), Is.EqualTo(DefaultRetryCount));
            Assert.That(blackboard.GetObject<GameObject>(TargetKey), Is.SameAs(initialTarget));

            blackboard.SetInt(RetryKey, 99);
            blackboard.SetObject(TargetKey, replacementTarget);
            runner.Stop();
            runner.Play();

            Assert.That(runner.RuntimeTree, Is.Not.Null);
            Assert.That(runner.RuntimeTree.Blackboard, Is.SameAs(blackboard));
            Assert.That(blackboard.GetInt(RetryKey), Is.EqualTo(DefaultRetryCount));
            Assert.That(blackboard.GetObject<GameObject>(TargetKey), Is.SameAs(initialTarget));

            Object.Destroy(runnerObject);
            Object.Destroy(initialTarget);
            Object.Destroy(replacementTarget);
            yield return null;
            DestroyTree(asset);
        }

        private static IEnumerator VerifyManagedLifecycle(TickMode tickMode)
        {
            Runtime.BehaviorTree asset = CreateLongRunningTree();
            var gameObject = new GameObject($"BehaviorTreeRunnerLifecycle-{tickMode}");
            gameObject.SetActive(false);
            BTRunnerComponent runner = gameObject.AddComponent<BTRunnerComponent>();
            SetField(runner, "behaviorTree", asset);
            SetField(runner, "_tickMode", tickMode);
            SetField(runner, "_startOnAwake", false);

            int stoppedEvents = 0;
            runner.OnTreeStopped += () => stoppedEvents++;
            gameObject.SetActive(true);
            yield return null;

            Assert.That(runner.RuntimeTree, Is.Null);
            Assert.That(GetManagerCount(tickMode), Is.Zero);

            var context = new RuntimeBTContext();
            runner.SetContext(context);
            runner.Play();
            Assert.That(runner.RuntimeTree.Context, Is.SameAs(context));
            Assert.That(runner.RuntimeTree.Blackboard.Context, Is.SameAs(context));
            Assert.That(GetManagerCount(tickMode), Is.EqualTo(1));

            yield return null;
            var rejectedContext = new RuntimeBTContext();
            Assert.Throws<InvalidOperationException>(() => runner.SetContext(rejectedContext));
            Assert.That(runner.RuntimeTree.Context, Is.SameAs(context));

            runner.Pause();
            Assert.That(GetManagerCount(tickMode), Is.Zero);

            runner.Resume();
            Assert.That(GetManagerCount(tickMode), Is.EqualTo(1));

            runner.enabled = false;
            Assert.That(GetManagerCount(tickMode), Is.Zero);

            runner.enabled = true;
            Assert.That(GetManagerCount(tickMode), Is.EqualTo(1));

            runner.Stop();
            Assert.That(GetManagerCount(tickMode), Is.Zero);
            Assert.That(stoppedEvents, Is.EqualTo(1));

            runner.Stop();
            Assert.That(stoppedEvents, Is.EqualTo(1));

            runner.Play();
            Assert.That(runner.IsStopped, Is.False);
            Assert.That(GetManagerCount(tickMode), Is.EqualTo(1));

            Object.Destroy(gameObject);
            yield return null;
            Assert.That(GetManagerCount(tickMode), Is.Zero);

            DestroyTree(asset);
        }

        private static IEnumerator VerifyManagerRecreation(TickMode tickMode)
        {
            Runtime.BehaviorTree asset = CreateLongRunningTree();
            var gameObject = new GameObject($"BehaviorTreeRunnerManagerRecreation-{tickMode}");
            gameObject.SetActive(false);
            BTRunnerComponent runner = gameObject.AddComponent<BTRunnerComponent>();
            SetField(runner, "behaviorTree", asset);
            SetField(runner, "_tickMode", tickMode);
            SetField(runner, "_startOnAwake", false);
            gameObject.SetActive(true);
            yield return null;

            runner.Play();
            Component originalManager = tickMode == TickMode.Managed
                ? (Component)BTTickManagerComponent.Instance
                : BTPriorityTickManagerComponent.Instance;
            GameObject originalManagerObject = originalManager.gameObject;
            Assert.That(GetManagerCount(tickMode), Is.EqualTo(1));

            Object.Destroy(originalManager);
            yield return null;
            yield return null;

            if (tickMode == TickMode.Managed)
            {
                BTTickManagerComponent.CreateInstance();
            }
            else
            {
                BTPriorityTickManagerComponent.CreateInstance();
            }
            yield return null;

            if (tickMode == TickMode.PriorityManaged)
            {
                BTDistanceLODProvider retainedProvider = originalManagerObject.GetComponent<BTDistanceLODProvider>();
                if (retainedProvider != null)
                {
                    Assert.That(retainedProvider.Count, Is.Zero);
                }
            }

            Component replacementManager = tickMode == TickMode.Managed
                ? (Component)BTTickManagerComponent.Instance
                : BTPriorityTickManagerComponent.Instance;
            Assert.That(ReferenceEquals(originalManager, replacementManager), Is.False);
            Assert.That(GetManagerCount(tickMode), Is.EqualTo(1));

            Object.Destroy(gameObject);
            yield return null;
            Assert.That(GetManagerCount(tickMode), Is.Zero);
            Object.Destroy(originalManagerObject);
            Object.Destroy(replacementManager.gameObject);
            yield return null;
            DestroyTree(asset);
        }

        private static IEnumerator VerifyPreAwakeManagerSelection(TickMode tickMode)
        {
            DestroyManagerObjects(tickMode);
            yield return null;

            var firstManagerObject = new GameObject($"ConfiguredManager-A-{tickMode}");
            firstManagerObject.SetActive(false);
            Component firstManager = tickMode == TickMode.Managed
                ? (Component)firstManagerObject.AddComponent<BTTickManagerComponent>()
                : firstManagerObject.AddComponent<BTPriorityTickManagerComponent>();

            var secondManagerObject = new GameObject($"ConfiguredManager-B-{tickMode}");
            secondManagerObject.SetActive(false);
            Component secondManager = tickMode == TickMode.Managed
                ? (Component)secondManagerObject.AddComponent<BTTickManagerComponent>()
                : secondManagerObject.AddComponent<BTPriorityTickManagerComponent>();

            Component expectedManager = UnityObjectId.Of(firstManager) < UnityObjectId.Of(secondManager)
                ? firstManager
                : secondManager;
            Component duplicateManager = ReferenceEquals(expectedManager, firstManager)
                ? secondManager
                : firstManager;
            GameObject duplicateManagerObject = ReferenceEquals(expectedManager, firstManager)
                ? secondManagerObject
                : firstManagerObject;

            Runtime.BehaviorTree asset = CreateLongRunningTree();
            var runnerObject = new GameObject($"BehaviorTreeRunner-PreAwakeManager-{tickMode}");
            runnerObject.SetActive(false);
            BTRunnerComponent runner = runnerObject.AddComponent<BTRunnerComponent>();
            SetField(runner, "behaviorTree", asset);
            SetField(runner, "_tickMode", tickMode);
            SetField(runner, "_startOnAwake", true);

            expectedManager.gameObject.SetActive(true);
            yield return null;

            runnerObject.SetActive(true);
            Component resolvedManager = tickMode == TickMode.Managed
                ? (Component)BTTickManagerComponent.Instance
                : BTPriorityTickManagerComponent.Instance;

            Assert.That(resolvedManager, Is.SameAs(expectedManager));
            Assert.That(resolvedManager.gameObject.name, Does.StartWith("ConfiguredManager-"));
            Assert.That(GetManagerCount(tickMode), Is.EqualTo(1));

            duplicateManager.gameObject.SetActive(true);
            yield return null;

            Component remainingDuplicate = tickMode == TickMode.Managed
                ? (Component)duplicateManagerObject.GetComponent<BTTickManagerComponent>()
                : duplicateManagerObject.GetComponent<BTPriorityTickManagerComponent>();
            Assert.That(remainingDuplicate, Is.Null);
            Assert.That(GetManagerCount(tickMode), Is.EqualTo(1));

            Object.Destroy(runnerObject);
            Object.Destroy(firstManagerObject);
            Object.Destroy(secondManagerObject);
            yield return null;
            DestroyTree(asset);
        }

        private static void DestroyManagerObjects(TickMode tickMode)
        {
            if (tickMode == TickMode.Managed)
            {
                BTTickManagerComponent[] managers = UnityObjectQuery.FindAll<BTTickManagerComponent>(true);
                for (int i = 0; i < managers.Length; i++)
                {
                    if (managers[i] != null)
                    {
                        Object.Destroy(managers[i].gameObject);
                    }
                }

                return;
            }

            BTPriorityTickManagerComponent[] priorityManagers =
                UnityObjectQuery.FindAll<BTPriorityTickManagerComponent>(true);
            for (int i = 0; i < priorityManagers.Length; i++)
            {
                if (priorityManagers[i] != null)
                {
                    Object.Destroy(priorityManagers[i].gameObject);
                }
            }
        }

        private static int GetManagerCount(TickMode tickMode)
        {
            return tickMode == TickMode.Managed
                ? BTTickManagerComponent.Instance.TreeCount
                : BTPriorityTickManagerComponent.Instance.TotalTreeCount;
        }

        private static Runtime.BehaviorTree CreateLongRunningTree()
        {
            var tree = ScriptableObject.CreateInstance<Runtime.BehaviorTree>();
            var root = ScriptableObject.CreateInstance<BTRootNode>();
            var wait = ScriptableObject.CreateInstance<WaitNode>();
            wait.Duration = 1000f;
            root.Child = wait;
            tree.Root = root;
            return tree;
        }

        private static void ConfigureStrictSchema(
            Runtime.BehaviorTree tree,
            string intKey,
            int intDefaultValue,
            string objectKey)
        {
            FieldInfo keysField = FindField(tree.GetType(), "_blackboardKeys");
            var keys = (IList)Activator.CreateInstance(keysField.FieldType);
            Type keyType = keysField.FieldType.GetGenericArguments()[0];

            object intDefinition = Activator.CreateInstance(keyType, true);
            SetField(intDefinition, "_name", intKey);
            SetField(intDefinition, "_valueType", RuntimeBlackboardValueType.Int);
            SetField(intDefinition, "_syncFlags", RuntimeBlackboardSyncFlags.LocalOnly);
            SetField(intDefinition, "_hasDefaultValue", true);
            SetField(intDefinition, "_intDefaultValue", intDefaultValue);
            keys.Add(intDefinition);

            object objectDefinition = Activator.CreateInstance(keyType, true);
            SetField(objectDefinition, "_name", objectKey);
            SetField(objectDefinition, "_valueType", RuntimeBlackboardValueType.Object);
            SetField(objectDefinition, "_syncFlags", RuntimeBlackboardSyncFlags.LocalOnly);
            keys.Add(objectDefinition);

            SetField(tree, "_blackboardSchemaEnabled", true);
            SetField(tree, "_blackboardSchemaFormatVersion", Runtime.BehaviorTree.CurrentBlackboardSchemaFormatVersion);
            SetField(tree, "_blackboardContractVersion", RuntimeBlackboardSchema.DefaultContractVersion);
            keysField.SetValue(tree, keys);
            tree.OnValidate();
        }

        private static void SetInitialObject(BTRunnerComponent runner, string key, Object value)
        {
            FieldInfo initialObjectsField = FindField(typeof(BTRunnerComponent), "_initialObjects");
            Type entryType = initialObjectsField.FieldType.GetElementType();
            Array entries = Array.CreateInstance(entryType, 1);
            object entry = Activator.CreateInstance(entryType, true);
            SetField(entry, "KeyField", key);
            SetField(entry, "ValueField", value);
            entries.SetValue(entry, 0);
            initialObjectsField.SetValue(runner, entries);
        }

        private static void DestroyTree(Runtime.BehaviorTree tree)
        {
            if (tree == null) return;
            BTRootNode root = tree.Root as BTRootNode;
            if (root != null && root.Child != null) Object.Destroy(root.Child);
            if (root != null) Object.Destroy(root);
            Object.Destroy(tree);
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = FindField(target.GetType(), fieldName);
            Assert.That(field, Is.Not.Null, $"Missing field {fieldName}.");
            field.SetValue(target, value);
        }

        private static FieldInfo FindField(Type type, string fieldName)
        {
            while (type != null)
            {
                FieldInfo field = type.GetField(
                    fieldName,
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic |
                    BindingFlags.DeclaredOnly);
                if (field != null)
                {
                    return field;
                }

                type = type.BaseType;
            }

            Assert.Fail($"Missing field {fieldName}.");
            return null;
        }

#if UNITY_EDITOR
        private sealed class PlayModeValidationCountingNode : BTNode
        {
            public int ValidationCount { get; private set; }

            protected override void CheckIntegrity()
            {
                ValidationCount++;
            }
        }
#endif
    }
}
