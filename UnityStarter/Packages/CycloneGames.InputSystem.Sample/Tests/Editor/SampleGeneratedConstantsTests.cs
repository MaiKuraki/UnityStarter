using System;
using System.IO;
using System.Text;
using CycloneGames.InputSystem.Editor;
using CycloneGames.InputSystem.Runtime;
using NUnit.Framework;
using UnityEngine;
using VYaml.Serialization;

namespace CycloneGames.InputSystem.Sample.Tests.Editor
{
    public sealed class SampleGeneratedConstantsTests
    {
        private static string SamplePackageRoot => Path.Combine(
            Application.dataPath,
            "..",
            "Packages",
            "CycloneGames.InputSystem.Sample");

        [Test]
        public void Generate_SampleFixtureMatchesCheckedInConstants()
        {
            string fixturePath = Path.Combine(SamplePackageRoot, "Samples", "Fixtures", "input_config.txt");
            string generatedPath = Path.Combine(SamplePackageRoot, "Samples", "Generated", "InputActions.cs");
            InputConfiguration configuration =
                YamlSerializer.Deserialize<InputConfiguration>(File.ReadAllBytes(fixturePath));

            bool generated = InputConstantsCodeGenerator.TryGenerate(
                configuration,
                "CycloneGames.InputSystem.Runtime.Generated",
                out string source,
                out string error);

            Assert.That(generated, Is.True, error);
            Assert.That(
                NormalizeLineEndings(File.ReadAllText(generatedPath, Encoding.UTF8)),
                Is.EqualTo(NormalizeLineEndings(source)));
        }

        /// <summary>
        /// Recomputes every constant baked into the sample generated file and compares it with the current
        /// implementation. Generated IDs are committed to source, so a hash change that is not bit-identical shows up
        /// as a mismatch here instead of as a silent runtime lookup failure in a consuming project.
        /// </summary>
        [Test]
        public void GeneratedConstantsFile_MatchesCurrentHashImplementation()
        {
            string path = Path.Combine(SamplePackageRoot, "Samples", "Generated", "InputActions.cs");
            Assert.That(File.Exists(path), Is.True, "The sample generated constants file must exist in this package.");

            const string IntPrefix = "public const int ";
            const string CommentMarker = "FNV-1a32: ";
            int checkedCount = 0;

            foreach (string rawLine in File.ReadAllLines(path))
            {
                string line = rawLine.Trim();
                if (!line.StartsWith(IntPrefix, StringComparison.Ordinal)) continue;

                int equalsIndex = line.IndexOf(" = ", StringComparison.Ordinal);
                int semicolonIndex = line.IndexOf(';', equalsIndex + 3);
                int commentIndex = line.IndexOf(CommentMarker, StringComparison.Ordinal);
                Assert.IsTrue(semicolonIndex > equalsIndex && commentIndex > semicolonIndex, "Unparsable constant: " + line);

                string identifier = line.Substring(IntPrefix.Length, equalsIndex - IntPrefix.Length);
                string valueText = line.Substring(equalsIndex + 3, semicolonIndex - equalsIndex - 3);
                string identity = line.Substring(commentIndex + CommentMarker.Length).Trim();

                string[] parts = identity.Split('/');
                Assert.AreEqual(3, parts.Length, "Expected a context/map/action identity in: " + line);

                int baked = int.Parse(valueText, System.Globalization.CultureInfo.InvariantCulture);
                int recomputed = InputHashUtility.GetActionId(parts[0], parts[1], parts[2]);

                Assert.AreEqual(
                    baked,
                    recomputed,
                    "Constant " + identifier + " is " + baked + " but the current implementation produces " + recomputed + ".");
                checkedCount++;
            }

            Assert.IsTrue(checkedCount > 0, "No integer constants were found in the generated file.");
        }

        private static string NormalizeLineEndings(string value)
        {
            return value.Replace("\r\n", "\n").Replace('\r', '\n');
        }
    }
}
