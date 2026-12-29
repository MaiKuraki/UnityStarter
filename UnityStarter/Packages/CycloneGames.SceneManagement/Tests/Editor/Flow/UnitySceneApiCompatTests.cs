using System;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class UnitySceneApiCompatTests
    {
        [Test]
        public void SceneAccessors_MatchTheSceneManager()
        {
            int expectedCount = SceneManager.sceneCount;
            Assert.That(expectedCount, Is.GreaterThan(0), "The editor must have at least one open scene.");
            Assert.That(UnitySceneApiCompat.SceneCount, Is.EqualTo(expectedCount));

            for (int index = 0; index < expectedCount; index++)
            {
                Scene expected = SceneManager.GetSceneAt(index);
                Scene actual = UnitySceneApiCompat.GetSceneAt(index);
                Assert.That(UnitySceneApiCompat.IsSameScene(actual, expected), Is.True);
                Assert.That(UnitySceneApiCompat.IsValid(actual), Is.True);
            }

            Assert.That(
                UnitySceneApiCompat.IsSameScene(
                    UnitySceneApiCompat.GetActiveScene(),
                    SceneManager.GetActiveScene()),
                Is.True);
        }

        [Test]
        public void InvalidScene_IsNeitherValidNorLoaded()
        {
            Scene invalid = default(Scene);

            Assert.That(UnitySceneApiCompat.IsValid(invalid), Is.False);
            Assert.That(UnitySceneApiCompat.IsLoaded(invalid), Is.False);
            Assert.That(UnitySceneApiCompat.TrySetActiveScene(invalid), Is.False);
        }

        [Test]
        public void ActiveScenePolicy_RejectsInvalidScenesWithoutTouchingTheActiveScene()
        {
            Scene active = SceneManager.GetActiveScene();

            Assert.That(SceneActiveScenePolicy.IsActive(active), Is.True);
            Assert.Throws<InvalidOperationException>(() => SceneActiveScenePolicy.Activate(default(Scene)));
            Assert.That(SceneActiveScenePolicy.IsActive(active), Is.True);
        }
    }
}
