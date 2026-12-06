using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace CycloneGames.AIPerception.Tests.Editor
{
    public sealed class AIPerceptionQualityContractTests
    {
        private static readonly string ForbiddenNamespace = "CycloneGames." + "Compat";
        private static readonly string[] ReviewArtifactFragments =
        {
            "Fix" + "Verification",
            "Deep" + "Audit"
        };
        private static readonly Regex DeclaredName = new Regex(
            @"\b(?:class|struct|interface|enum)\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)" +
            @"|\bpublic\s+(?:async\s+)?(?:void|Task|IEnumerator|bool|int|float|double|string)\s+(?<method>[A-Za-z_][A-Za-z0-9_]*)\s*\(",
            RegexOptions.Compiled);

        [Test]
        public void IdentityShims_UseUnityObjectIdentityNamespace()
        {
            string root = PackageRoot();
            string[] shimPaths = Directory.GetFiles(root, "UnityEngineIdentityShim.cs", SearchOption.AllDirectories);

            Assert.That(shimPaths, Is.Not.Empty, "Expected package-local Unity identity shims.");
            foreach (string shimPath in shimPaths)
            {
                string source = File.ReadAllText(shimPath);
                Assert.That(source, Does.Contain("namespace CycloneGames.UnityObjectIdentity"), shimPath);
                Assert.That(source, Does.Not.Contain("namespace " + ForbiddenNamespace), shimPath);
                Assert.That(source, Does.Not.Contain("using " + ForbiddenNamespace + ";"), shimPath);
            }
        }

        [Test]
        public void TestDeclarations_DescribeBehaviorWithoutReviewHistory()
        {
            string testsRoot = Path.Combine(PackageRoot(), "Tests", "Editor");
            Assert.That(Directory.Exists(testsRoot), Is.True, testsRoot);

            foreach (string filePath in Directory.GetFiles(testsRoot, "*.cs", SearchOption.AllDirectories))
            {
                string fileName = Path.GetFileNameWithoutExtension(filePath);
                foreach (string fragment in ReviewArtifactFragments)
                {
                    Assert.That(fileName, Does.Not.Contain(fragment), filePath);
                }

                string source = File.ReadAllText(filePath);
                foreach (Match match in DeclaredName.Matches(source))
                {
                    string name = match.Groups["name"].Success
                        ? match.Groups["name"].Value
                        : match.Groups["method"].Value;
                    Assert.That(name, Does.Not.Match(@"^(Fix_|Feature_)"), filePath + ": " + name);
                    foreach (string fragment in ReviewArtifactFragments)
                    {
                        Assert.That(name, Does.Not.Contain(fragment), filePath + ": " + name);
                    }
                }
            }
        }

        private static string PackageRoot()
        {
            return Path.Combine(
                Directory.GetCurrentDirectory(),
                "Assets",
                "ThirdParty",
                "CycloneGames",
                "CycloneGames.AIPerception");
        }
    }
}
