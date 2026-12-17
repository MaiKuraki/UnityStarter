using System.IO;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    /// <summary>
    /// Evidence leaves the build host, so no serialized value may carry that
    /// host's absolute directory layout.
    /// </summary>
    public sealed class BuildEvidenceRedactionTests
    {
        private string projectRoot;

        [SetUp]
        public void SetUp()
        {
            projectRoot = Path.Combine(
                Path.GetTempPath(),
                "evidence-redaction-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(projectRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (projectRoot != null && Directory.Exists(projectRoot))
            {
                Directory.Delete(projectRoot, true);
            }

            projectRoot = null;
        }

        [Test]
        public void ToEvidencePath_PathInsideProject_BecomesProjectRelative()
        {
            string absolute = Path.Combine(projectRoot, "Build", "Win64", "Game.exe");

            Assert.That(
                BuildEvidenceRedactionPolicy.ToEvidencePath(projectRoot, absolute),
                Is.EqualTo("Build/Win64/Game.exe"));
        }

        [Test]
        public void ToEvidencePath_PathOutsideProject_CarriesNoHostLayout()
        {
            string absolute = Path.Combine(
                Path.GetTempPath(),
                "external-" + System.Guid.NewGuid().ToString("N"),
                "Game.exe");

            string evidencePath =
                BuildEvidenceRedactionPolicy.ToEvidencePath(projectRoot, absolute);

            StringAssert.StartsWith(
                BuildEvidenceRedactionPolicy.ExternalPrefix,
                evidencePath);
            Assert.That(evidencePath, Does.Not.Contain(":"));
            Assert.That(evidencePath, Does.Not.Contain("Game.exe"));
        }

        [Test]
        public void ToEvidencePath_AlreadyRelative_IsOnlyNormalized()
        {
            Assert.That(
                BuildEvidenceRedactionPolicy.ToEvidencePath(
                    projectRoot,
                    "Assets\\Settings\\Player.asset"),
                Is.EqualTo("Assets/Settings/Player.asset"));
        }

        [Test]
        public void RedactText_ReplacesProjectRootAndEveryAbsolutePath()
        {
            string text =
                $"Failed inside {Path.Combine(projectRoot, "Build", "Win64")} " +
                "after C:\\build-host\\evidence-sample\\Build\\Win64\\Game.exe vanished.";

            string redacted =
                BuildEvidenceRedactionPolicy.RedactText(projectRoot, text);

            StringAssert.Contains(
                BuildEvidenceRedactionPolicy.ProjectPlaceholder + "\\Build\\Win64",
                redacted.Replace('/', '\\'));
            Assert.That(redacted, Does.Not.Contain("build-host"));
            StringAssert.Contains(
                BuildEvidenceRedactionPolicy.AbsolutePlaceholder,
                redacted);
        }

        [Test]
        public void RedactManifest_LeavesNoAbsolutePathInSerializedEvidence()
        {
            var document = new BuildResultManifestFormat.Document
            {
                documentType = BuildResultManifestFormat.DocumentType,
                buildRoot = Path.Combine(projectRoot, "Build"),
                outputPath = Path.Combine(projectRoot, "Build", "Win64", "Game.exe"),
                outputDirectory = Path.Combine(projectRoot, "Build", "Win64"),
                versionInfoAssetPath = "Assets/Resources/VersionInfo.asset",
                failure = "IOException: " +
                          Path.Combine(projectRoot, "Build", "Win64", "Game.exe"),
                nonFatalFailures = new[]
                {
                    Path.Combine(projectRoot, "Build", "content.log")
                },
                steps = new[]
                {
                    new BuildResultManifestFormat.StepEntry
                    {
                        invocationId = "player",
                        message = Path.Combine(projectRoot, "Build", "step.log")
                    }
                },
                content = new[]
                {
                    new BuildResultManifestFormat.ContentEntry
                    {
                        invocationId = "asset-content",
                        outputPackageDirectory = Path.Combine(
                            projectRoot,
                            "Build",
                            "Bundles"),
                        artifacts = new[]
                        {
                            Path.Combine(projectRoot, "Build", "Bundles", "a.bundle")
                        }
                    }
                }
            };

            BuildEvidenceRedactionPolicy.RedactManifest(document, projectRoot);

            Assert.That(document.buildRoot, Is.EqualTo("Build"));
            Assert.That(
                document.outputPath,
                Is.EqualTo("Build/Win64/Game.exe"));
            Assert.That(
                document.content[0].outputPackageDirectory,
                Is.EqualTo("Build/Bundles"));

            string json = JsonUtility.ToJson(document, true);
            Assert.That(json, Does.Not.Contain(projectRoot));
            Assert.That(json, Does.Not.Contain(Path.GetPathRoot(projectRoot)));
        }
    }
}
