using System;
using System.Reflection;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class NullSceneFlowDiagnosticsTests
    {
        [Test]
        public void NullDiagnostics_IsStatelessAndSealed()
        {
            Type type = typeof(NullSceneFlowDiagnostics);
            Assert.That(type.IsSealed, Is.True);
            Assert.That(typeof(ISceneFlowDiagnostics).IsAssignableFrom(type), Is.True);
            Assert.That(
                type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Length,
                Is.EqualTo(0));
            Assert.That(
                type.GetProperties(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Length,
                Is.EqualTo(0),
                "The null diagnostics must not expose a static locator.");
        }

        [Test]
        public void NullDiagnostics_AcceptsEveryCall()
        {
            ISceneFlowDiagnostics diagnostics = new NullSceneFlowDiagnostics();
            SceneTransitionResult result = new SceneTransitionResult(
                SceneTransitionStatus.Succeeded,
                SceneFailureCode.None,
                "streaming-scene");

            Assert.DoesNotThrow(() => diagnostics.OnTransitionStarted("streaming-scene"));
            Assert.DoesNotThrow(() => diagnostics.OnCommitPointReached("streaming-scene"));
            Assert.DoesNotThrow(() => diagnostics.OnTransitionFinished(in result));
            Assert.DoesNotThrow(() => diagnostics.OnPortException(
                "streaming-scene",
                SceneFailureCode.LeaseLoadFailed,
                new InvalidOperationException("port failure")));
            Assert.DoesNotThrow(() => diagnostics.OnTransitionStarted(null));
            Assert.DoesNotThrow(() => diagnostics.OnPortException(null, SceneFailureCode.None, null));
        }
    }
}
