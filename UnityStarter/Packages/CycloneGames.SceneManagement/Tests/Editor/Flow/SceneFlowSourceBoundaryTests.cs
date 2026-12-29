using System.IO;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;
using UnityEditor.PackageManager;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class SceneFlowSourceBoundaryTests
    {
        private const string ShimFileName = "UnitySceneApiCompat.cs";

        private static readonly string[] ForbiddenSourceTokens =
        {
            "using System.Linq",
            "System.Linq.",
            "using static",
            "async void",
            "Task.Run",
            "new Thread",
            "ThreadPool",
            "lock (",
            "Resources.Load",
            "Enum.IsDefined",
            "public const",
            "#pragma warning disable",
        };

        [Test]
        public void FlowAndShimSources_AvoidForbiddenSyntax()
        {
            string[] files = GetPackageSources("Runtime/Flow", "Runtime/Internal");
            Assert.That(files.Length, Is.GreaterThan(0), "No flow source found.");

            for (int i = 0; i < files.Length; i++)
            {
                string text = File.ReadAllText(files[i]);
                for (int t = 0; t < ForbiddenSourceTokens.Length; t++)
                {
                    Assert.That(
                        text.Contains(ForbiddenSourceTokens[t]),
                        Is.False,
                        Path.GetFileName(files[i]) + " must not contain '" + ForbiddenSourceTokens[t] + "'.");
                }
            }
        }

        [Test]
        public void FlowSources_ReachTheUnitySceneApiOnlyThroughTheShim()
        {
            string[] files = GetPackageSources("Runtime/Flow");
            Assert.That(files.Length, Is.GreaterThan(0), "No flow source found.");

            for (int i = 0; i < files.Length; i++)
            {
                string text = File.ReadAllText(files[i]);
                string name = Path.GetFileName(files[i]);

                Assert.That(text.Contains("SceneManager."), Is.False, name + " must not call SceneManager directly.");
                Assert.That(text.Contains("#if"), Is.False, name + " must not carry conditional compilation.");
                Assert.That(text.Contains("Awaitable"), Is.False, name + " must not depend on Awaitable.");
                Assert.That(text.Contains(".handle"), Is.False, name + " must not depend on a scene handle type.");
            }
        }

        [Test]
        public void OnlyTheShimTouchesTheUnitySceneApi()
        {
            string[] files = GetPackageSources("Runtime/Internal");
            Assert.That(files.Length, Is.GreaterThan(0), "No internal source found.");

            for (int i = 0; i < files.Length; i++)
            {
                string text = File.ReadAllText(files[i]);
                if (!text.Contains("SceneManager."))
                {
                    continue;
                }

                Assert.That(
                    Path.GetFileName(files[i]),
                    Is.EqualTo(ShimFileName),
                    "Only the scene API shim may call SceneManager.");
            }
        }

        [Test]
        public void FlowSource_ShortCircuitsInsteadOfGuardingEveryCommitStep()
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(ISceneLease).Assembly);
            Assert.That(package, Is.Not.Null, "The scene management package must resolve as a package.");

            string flowPath = Path.Combine(package.resolvedPath, "Runtime", "Flow", "SceneFlow.cs");
            string text = File.ReadAllText(flowPath);

            Assert.That(
                text.Contains("failureCode == SceneFailureCode.None"),
                Is.False,
                "A commit segment must return on its first failure instead of guarding every following step.");
        }

        private static string[] GetPackageSources(params string[] relativeRoots)
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(ISceneLease).Assembly);
            Assert.That(package, Is.Not.Null, "The scene management package must resolve as a package.");

            int total = 0;
            string[][] perRoot = new string[relativeRoots.Length][];
            for (int r = 0; r < relativeRoots.Length; r++)
            {
                string root = Path.Combine(package.resolvedPath, relativeRoots[r].Replace('/', Path.DirectorySeparatorChar));
                Assert.That(Directory.Exists(root), Is.True, "Missing package directory " + relativeRoots[r] + ".");
                perRoot[r] = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories);
                total += perRoot[r].Length;
            }

            string[] files = new string[total];
            int offset = 0;
            for (int r = 0; r < perRoot.Length; r++)
            {
                for (int i = 0; i < perRoot[r].Length; i++)
                {
                    files[offset++] = perRoot[r][i];
                }
            }

            return files;
        }
    }
}
