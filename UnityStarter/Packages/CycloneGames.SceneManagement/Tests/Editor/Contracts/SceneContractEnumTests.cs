using System;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class SceneContractEnumTests
    {
        [Test]
        public void PersistentSceneMode_KeepsFrozenValues()
        {
            Assert.That((int)PersistentSceneMode.RuntimeEmpty, Is.EqualTo(0));
            Assert.That((int)PersistentSceneMode.ProjectScene, Is.EqualTo(1));
            Assert.That((int)PersistentSceneMode.AdoptActive, Is.EqualTo(2));
            Assert.That(Enum.GetValues(typeof(PersistentSceneMode)).Length, Is.EqualTo(3));
            Assert.That(default(PersistentSceneMode), Is.EqualTo(PersistentSceneMode.RuntimeEmpty));
        }

        [Test]
        public void SceneFlowState_KeepsFrozenValues()
        {
            Assert.That((int)SceneFlowState.Idle, Is.EqualTo(0));
            Assert.That((int)SceneFlowState.PreCommit, Is.EqualTo(1));
            Assert.That((int)SceneFlowState.Commit, Is.EqualTo(2));
            Assert.That((int)SceneFlowState.Recovering, Is.EqualTo(3));
            Assert.That(Enum.GetValues(typeof(SceneFlowState)).Length, Is.EqualTo(4));
            Assert.That(default(SceneFlowState), Is.EqualTo(SceneFlowState.Idle));
        }

        [Test]
        public void SceneTransitionStatus_KeepsFrozenValues()
        {
            Assert.That((int)SceneTransitionStatus.None, Is.EqualTo(0));
            Assert.That((int)SceneTransitionStatus.Succeeded, Is.EqualTo(1));
            Assert.That((int)SceneTransitionStatus.CancelledPreCommit, Is.EqualTo(2));
            Assert.That((int)SceneTransitionStatus.Failed, Is.EqualTo(3));
            Assert.That((int)SceneTransitionStatus.ConcurrentTransition, Is.EqualTo(4));
            Assert.That(Enum.GetValues(typeof(SceneTransitionStatus)).Length, Is.EqualTo(5));
            Assert.That(default(SceneTransitionStatus), Is.EqualTo(SceneTransitionStatus.None));
            Assert.That(
                default(SceneTransitionStatus),
                Is.Not.EqualTo(SceneTransitionStatus.Succeeded),
                "A default result must never read as a finished transition.");
        }

        [Test]
        public void SceneFailureCode_KeepsFrozenValues()
        {
            Assert.That((int)SceneFailureCode.None, Is.EqualTo(0));
            Assert.That((int)SceneFailureCode.StreamingSceneAlreadyActive, Is.EqualTo(1));
            Assert.That((int)SceneFailureCode.LifecycleNotRegistered, Is.EqualTo(2));
            Assert.That((int)SceneFailureCode.PersistentSceneMissing, Is.EqualTo(3));
            Assert.That((int)SceneFailureCode.PersistentSceneEnsureFailed, Is.EqualTo(4));
            Assert.That((int)SceneFailureCode.PresenterShowFailed, Is.EqualTo(5));
            Assert.That((int)SceneFailureCode.PresenterHideFailed, Is.EqualTo(6));
            Assert.That((int)SceneFailureCode.PresenterRecoverFailed, Is.EqualTo(7));
            Assert.That((int)SceneFailureCode.ActiveSceneSwitchFailed, Is.EqualTo(8));
            Assert.That((int)SceneFailureCode.LifecycleExitFailed, Is.EqualTo(9));
            Assert.That((int)SceneFailureCode.LeaseUnloadFailed, Is.EqualTo(10));
            Assert.That((int)SceneFailureCode.LifecycleFinalizeFailed, Is.EqualTo(11));
            Assert.That((int)SceneFailureCode.MemoryReclaimFailed, Is.EqualTo(12));
            Assert.That((int)SceneFailureCode.LeaseLoadFailed, Is.EqualTo(13));
            Assert.That((int)SceneFailureCode.LifecycleInitializeFailed, Is.EqualTo(14));
            Assert.That((int)SceneFailureCode.LifecycleEnterFailed, Is.EqualTo(15));
            Assert.That(Enum.GetValues(typeof(SceneFailureCode)).Length, Is.EqualTo(16));
            Assert.That(default(SceneFailureCode), Is.EqualTo(SceneFailureCode.None));
        }
    }
}
