using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace CycloneGames.BehaviorTree.Tests.Editor.Consistency
{
    public sealed class BehaviorTreeSourceIntegrityTests
    {
        private static readonly string ForbiddenNamespace = "CycloneGames." + "Compat";

        [Test]
        public void PackageSources_UseUnityObjectIdentityNamespace()
        {
            string root = PackageRoot();
            string self = Path.GetFullPath(Path.Combine(
                root,
                "Tests",
                "Editor",
                "Consistency",
                "BehaviorTreeSourceIntegrityTests.cs"));

            int shimCount = 0;
            foreach (string filePath in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetFullPath(filePath), self, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string source = File.ReadAllText(filePath);
                Assert.That(source, Does.Not.Contain("using " + ForbiddenNamespace + ";"), filePath);
                Assert.That(source, Does.Not.Contain("namespace " + ForbiddenNamespace), filePath);

                if (Path.GetFileName(filePath) == "UnityEngineIdentityShim.cs")
                {
                    shimCount++;
                    Assert.That(
                        source,
                        Does.Contain("namespace CycloneGames.UnityObjectIdentity"),
                        filePath);
                }
            }

            Assert.That(shimCount, Is.GreaterThan(0), "Expected package-local Unity identity shims.");
        }

        [Test]
        public void PackageNames_DoNotContainReviewBatchVocabulary()
        {
            string root = PackageRoot();
            string[] forbiddenFragments =
            {
                "H" + "01_",
                "G" + "04_",
                "A" + "-01",
                "AR" + @"\d{2}_",
                "Phase" + @"\s*\d",
                "Fix" + "Verification",
                "Deep" + "Audit",
                "Audit" + "Tests"
            };
            var forbidden = new Regex(string.Join("|", forbiddenFragments), RegexOptions.Compiled);

            foreach (string filePath in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string relative = filePath.Substring(root.Length + 1);
                Assert.That(forbidden.IsMatch(relative), Is.False, filePath);
            }
        }

        private static string PackageRoot()
        {
            return Path.Combine(
                Directory.GetCurrentDirectory(),
                "Assets",
                "ThirdParty",
                "CycloneGames",
                "CycloneGames.BehaviorTree");
        }
    }
}
