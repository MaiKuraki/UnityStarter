using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace CycloneGames.GameplayAbilities.Tests.Editor
{
    /// <summary>
    /// Guard test for the package-local Unity object identity adapters.
    /// </summary>
    /// <remarks>
    /// Each CycloneGames package ships its own <c>UnityEngineIdentityShim.cs</c> so that no package has to
    /// reference another package's assembly. Copies agree on the Unity version boundaries and fallback
    /// APIs. Runtime packages omit scene-wide queries, so this test compares the version-sensitive
    /// fragments rather than whole files.
    /// It lives next to <see cref="GASEngineSeamGuardTests"/> because the repository has no project-level
    /// editor test assembly and that test already guards repository-wide invariants.
    /// </remarks>
    public sealed class UnityObjectIdentityShimConsistencyTests
    {
        private const string ContentRoot = "Assets/ThirdParty/CycloneGames";
        private const string ShimFileName = "UnityEngineIdentityShim.cs";
        private const string VersionBoundary = "UNITY_6000_6_OR_NEWER";

        private static readonly Regex VersionSymbol =
            new Regex(@"UNITY_\d+_\d+(_\d+)?_OR_NEWER", RegexOptions.Compiled);

        [Test]
        public void EveryPackageShim_UsesTheSameUnityVersionBoundary()
        {
            string[] shimPaths = FindShims();
            Assert.That(shimPaths.Length, Is.GreaterThan(0), "At least one package must carry the shim.");

            var offenders = new List<string>();
            for (int i = 0; i < shimPaths.Length; i++)
            {
                var symbols = new HashSet<string>();
                Match match = VersionSymbol.Match(StripLineComments(File.ReadAllText(shimPaths[i])));
                while (match.Success)
                {
                    symbols.Add(match.Value);
                    match = match.NextMatch();
                }

                if (symbols.Count != 1 || !symbols.Contains(VersionBoundary))
                {
                    offenders.Add($"{Normalize(shimPaths[i])} -> [{string.Join(", ", symbols)}]");
                }
            }

            Assert.That(offenders, Is.Empty,
                $"Every shim must branch only on {VersionBoundary}. Offenders:\n  " + string.Join("\n  ", offenders));
        }

        [Test]
        public void EveryPackageShim_DeclaresTheSharedFallbackApis()
        {
            string[] shimPaths = FindShims();
            Assert.That(shimPaths.Length, Is.GreaterThan(0), "At least one package must carry the shim.");

            var message = new StringBuilder();
            for (int i = 0; i < shimPaths.Length; i++)
            {
                string text = File.ReadAllText(shimPaths[i]);
                string path = Normalize(shimPaths[i]);

                if (text.Contains("class UnityObjectId") &&
                    (!text.Contains("EntityId.ToULong(target.GetEntityId())") ||
                     !text.Contains("unchecked((ulong)(uint)target.GetInstanceID())")))
                {
                    message.Append("UnityObjectId must read EntityId on new editors and widen the 2022 instance id: ")
                        .AppendLine(path);
                }

                if (text.Contains("class UnityObjectQuery") &&
                    (!text.Contains("Object.FindObjectsByType<T>(inactive)") ||
                     !text.Contains("Object.FindObjectsByType<T>(inactive, FindObjectsSortMode.None)")))
                {
                    message.Append("UnityObjectQuery must use the sort-free overload only on new editors: ")
                        .AppendLine(path);
                }
            }

            Assert.That(message.Length, Is.Zero, message.ToString());
        }

        [Test]
        public void GameplayCoreShims_UseIdentityNamespace()
        {
            string[] shimPaths = FindShims();
            Assert.That(shimPaths.Length, Is.GreaterThan(0), "At least one package must carry the shim.");

            int checkedCount = 0;
            foreach (string shimPath in shimPaths)
            {
                string relativePath = Normalize(shimPath);
                bool belongsToGameplayCore =
                    relativePath.Contains(
                        "/Assets/ThirdParty/CycloneGames/CycloneGames.GameplayAbilities/") ||
                    relativePath.Contains(
                        "/Assets/ThirdParty/CycloneGames/CycloneGames.GameplayFramework/",
                        StringComparison.Ordinal);
                if (!belongsToGameplayCore)
                {
                    continue;
                }

                checkedCount++;
                string source = StripLineComments(File.ReadAllText(shimPath));
                Assert.That(source, Does.Contain("namespace CycloneGames.UnityObjectIdentity"), shimPath);
                Assert.That(source, Does.Not.Contain("namespace CycloneGames." + "Compat"), shimPath);
            }

            Assert.That(checkedCount, Is.GreaterThan(0));
        }

        /// <summary>
        /// Drops <c>//</c> comments before scanning so a Unity version symbol in prose is not treated
        /// as a preprocessor branch.
        /// </summary>
        private static string StripLineComments(string text)
        {
            var builder = new StringBuilder(text.Length);
            int start = 0;
            while (start < text.Length)
            {
                int end = text.IndexOf('\n', start);
                if (end < 0)
                    end = text.Length;

                int comment = text.IndexOf("//", start, end - start, StringComparison.Ordinal);
                int lineEnd = comment >= 0 ? comment : end;
                builder.Append(text, start, lineEnd - start).Append('\n');

                start = end + 1;
            }

            return builder.ToString();
        }

        private static string[] FindShims()
        {
            string root = Path.Combine(Directory.GetCurrentDirectory(), ContentRoot);
            Assert.That(Directory.Exists(root), Is.True, $"Expected shim root missing: {root}");
            return Directory.GetFiles(root, ShimFileName, SearchOption.AllDirectories);
        }

        private static string Normalize(string path)
        {
            return path.Replace('\\', '/');
        }
    }
}
