using System;
using System.Reflection;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class SceneContractDataTests
    {
        private static readonly Type[] ImmutableTypes =
        {
            typeof(SceneFlowOptions),
            typeof(SceneLoadRequest),
            typeof(SceneTransitionProgress),
            typeof(SceneTransitionResult),
        };

        [Test]
        public void ContractData_AreReadOnlyValueTypes()
        {
            for (int i = 0; i < ImmutableTypes.Length; i++)
            {
                Type type = ImmutableTypes[i];
                Assert.That(type.IsValueType, Is.True, type.Name + " must stay a value type.");

                PropertyInfo[] properties = type.GetProperties(
                    BindingFlags.Instance | BindingFlags.Public);
                for (int p = 0; p < properties.Length; p++)
                {
                    Assert.That(
                        properties[p].GetSetMethod(),
                        Is.Null,
                        type.Name + "." + properties[p].Name + " must not expose a setter.");
                }

                FieldInfo[] fields = type.GetFields(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                for (int f = 0; f < fields.Length; f++)
                {
                    Assert.That(
                        fields[f].IsInitOnly,
                        Is.True,
                        type.Name + "." + fields[f].Name + " must stay read only.");
                }
            }
        }

        [Test]
        public void DefaultValues_StayOnTheNeutralSide()
        {
            SceneFlowOptions options = default;
            Assert.That(options.Mode, Is.EqualTo(PersistentSceneMode.RuntimeEmpty));
            Assert.That(options.PersistentSceneID, Is.Null);

            SceneLoadRequest request = default;
            Assert.That(request.SceneID, Is.Null);
            Assert.That(request.Bucket, Is.Null);
            Assert.That(request.Tag, Is.Null);
            Assert.That(request.Owner, Is.Null);

            SceneTransitionProgress progress = default;
            Assert.That(progress.SceneID, Is.Null);
            Assert.That(progress.State, Is.EqualTo(SceneFlowState.Idle));
            Assert.That(progress.NormalizedProgress, Is.EqualTo(0f));

            SceneTransitionResult result = default;
            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.None));
            Assert.That(result.FailureCode, Is.EqualTo(SceneFailureCode.None));
            Assert.That(result.TargetSceneID, Is.Null);
        }

        [Test]
        public void SceneFlowOptions_RejectsModeAndIDMismatch()
        {
            Assert.Throws<ArgumentException>(
                () => new SceneFlowOptions(PersistentSceneMode.ProjectScene, null));
            Assert.Throws<ArgumentException>(
                () => new SceneFlowOptions(PersistentSceneMode.ProjectScene, string.Empty));
            Assert.Throws<ArgumentException>(
                () => new SceneFlowOptions(PersistentSceneMode.ProjectScene, "   "));
            Assert.Throws<ArgumentException>(
                () => new SceneFlowOptions(PersistentSceneMode.RuntimeEmpty, "persistent-scene"));
            Assert.Throws<ArgumentException>(
                () => new SceneFlowOptions(PersistentSceneMode.AdoptActive, "persistent-scene"));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneFlowOptions((PersistentSceneMode)7, null));
        }

        [Test]
        public void SceneFlowOptions_KeepsDocumentedCombinations()
        {
            SceneFlowOptions runtimeEmpty = new SceneFlowOptions(PersistentSceneMode.RuntimeEmpty, null);
            Assert.That(runtimeEmpty.Mode, Is.EqualTo(PersistentSceneMode.RuntimeEmpty));
            Assert.That(runtimeEmpty.PersistentSceneID, Is.Null);

            SceneFlowOptions adopted = new SceneFlowOptions(PersistentSceneMode.AdoptActive, string.Empty);
            Assert.That(adopted.Mode, Is.EqualTo(PersistentSceneMode.AdoptActive));
            Assert.That(adopted.PersistentSceneID, Is.EqualTo(string.Empty));

            SceneFlowOptions project = new SceneFlowOptions(PersistentSceneMode.ProjectScene, "persistent-scene");
            Assert.That(project.Mode, Is.EqualTo(PersistentSceneMode.ProjectScene));
            Assert.That(project.PersistentSceneID, Is.EqualTo("persistent-scene"));
        }

        [Test]
        public void SceneLoadRequest_RequiresSceneIDAndKeepsProviderMetadataOpaque()
        {
            Assert.Throws<ArgumentException>(() => new SceneLoadRequest(null));
            Assert.Throws<ArgumentException>(() => new SceneLoadRequest(string.Empty));
            Assert.Throws<ArgumentException>(() => new SceneLoadRequest("   "));

            SceneLoadRequest minimal = new SceneLoadRequest("streaming-scene");
            Assert.That(minimal.SceneID, Is.EqualTo("streaming-scene"));
            Assert.That(minimal.Bucket, Is.Null);
            Assert.That(minimal.Tag, Is.Null);
            Assert.That(minimal.Owner, Is.Null);

            SceneLoadRequest full = new SceneLoadRequest("streaming-scene", "bucket", "tag", "owner");
            Assert.That(full.Bucket, Is.EqualTo("bucket"));
            Assert.That(full.Tag, Is.EqualTo("tag"));
            Assert.That(full.Owner, Is.EqualTo("owner"));
        }

        [Test]
        public void SceneTransitionProgress_RejectsInvalidValues()
        {
            Assert.Throws<ArgumentException>(
                () => new SceneTransitionProgress(null, SceneFlowState.Commit, 0f));
            Assert.Throws<ArgumentException>(
                () => new SceneTransitionProgress(string.Empty, SceneFlowState.Commit, 0f));
            Assert.Throws<ArgumentException>(
                () => new SceneTransitionProgress("   ", SceneFlowState.Commit, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneTransitionProgress("streaming-scene", (SceneFlowState)9, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, -0.01f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 1.01f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, float.NegativeInfinity));
        }

        [Test]
        public void SceneTransitionProgress_KeepsBoundaryValues()
        {
            SceneTransitionProgress start = new SceneTransitionProgress("streaming-scene", SceneFlowState.PreCommit, 0f);
            Assert.That(start.SceneID, Is.EqualTo("streaming-scene"));
            Assert.That(start.State, Is.EqualTo(SceneFlowState.PreCommit));
            Assert.That(start.NormalizedProgress, Is.EqualTo(0f));

            SceneTransitionProgress end = new SceneTransitionProgress("streaming-scene", SceneFlowState.Commit, 1f);
            Assert.That(end.State, Is.EqualTo(SceneFlowState.Commit));
            Assert.That(end.NormalizedProgress, Is.EqualTo(1f));
        }

        [Test]
        public void SceneTransitionResult_EnforcesFailureCodeInvariant()
        {
            Assert.Throws<ArgumentException>(
                () => new SceneTransitionResult(SceneTransitionStatus.Succeeded, SceneFailureCode.LeaseLoadFailed, "streaming-scene"));
            Assert.Throws<ArgumentException>(
                () => new SceneTransitionResult(SceneTransitionStatus.CancelledPreCommit, SceneFailureCode.PersistentSceneMissing, "streaming-scene"));
            Assert.Throws<ArgumentException>(
                () => new SceneTransitionResult(SceneTransitionStatus.ConcurrentTransition, SceneFailureCode.PersistentSceneMissing, "streaming-scene"));
            Assert.Throws<ArgumentException>(
                () => new SceneTransitionResult(SceneTransitionStatus.None, SceneFailureCode.LeaseLoadFailed, "streaming-scene"));
            Assert.Throws<ArgumentException>(
                () => new SceneTransitionResult(SceneTransitionStatus.Failed, SceneFailureCode.None, null));
            Assert.Throws<ArgumentException>(
                () => new SceneTransitionResult(SceneTransitionStatus.Failed, SceneFailureCode.None, "   "));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneTransitionResult((SceneTransitionStatus)9, SceneFailureCode.None, "streaming-scene"));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneTransitionResult(SceneTransitionStatus.Failed, (SceneFailureCode)99, "streaming-scene"));
        }

        [Test]
        public void SceneTransitionResult_KeepsDocumentedCombinations()
        {
            SceneTransitionResult succeeded = new SceneTransitionResult(
                SceneTransitionStatus.Succeeded,
                SceneFailureCode.None,
                "streaming-scene");
            Assert.That(succeeded.Status, Is.EqualTo(SceneTransitionStatus.Succeeded));
            Assert.That(succeeded.FailureCode, Is.EqualTo(SceneFailureCode.None));
            Assert.That(succeeded.TargetSceneID, Is.EqualTo("streaming-scene"));

            SceneTransitionResult cancelled = new SceneTransitionResult(
                SceneTransitionStatus.CancelledPreCommit,
                SceneFailureCode.None,
                "streaming-scene");
            Assert.That(cancelled.Status, Is.EqualTo(SceneTransitionStatus.CancelledPreCommit));
            Assert.That(cancelled.FailureCode, Is.EqualTo(SceneFailureCode.None));

            SceneTransitionResult failed = new SceneTransitionResult(
                SceneTransitionStatus.Failed,
                SceneFailureCode.LeaseLoadFailed,
                "streaming-scene");
            Assert.That(failed.Status, Is.EqualTo(SceneTransitionStatus.Failed));
            Assert.That(failed.FailureCode, Is.EqualTo(SceneFailureCode.LeaseLoadFailed));

            SceneTransitionResult pending = new SceneTransitionResult(
                SceneTransitionStatus.None,
                SceneFailureCode.None,
                "streaming-scene");
            Assert.That(pending.Status, Is.EqualTo(SceneTransitionStatus.None));
            Assert.That(pending.FailureCode, Is.EqualTo(SceneFailureCode.None));
        }
    }
}
