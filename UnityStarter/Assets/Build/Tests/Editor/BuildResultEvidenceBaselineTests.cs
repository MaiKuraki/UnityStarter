using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    /// <summary>
    /// Locks the two evidence sections that answer why a build refused: the
    /// release-baseline decision and the run-scoped define summary.
    /// </summary>
    public sealed class BuildResultEvidenceBaselineTests
    {
        private const string BaselineKey =
            "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        private const string BaselineCompatibilityHash =
            "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

        private string projectRoot;

        [SetUp]
        public void SetUp()
        {
            projectRoot = Path.Combine(
                Path.GetTempPath(),
                "BuildResultEvidenceBaselineTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(projectRoot, "Assets", "Resources"));
            Directory.CreateDirectory(Path.Combine(projectRoot, "ProjectSettings"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(projectRoot))
            {
                Directory.Delete(projectRoot, recursive: true);
            }
        }

        [Test]
        public void Manifest_RecordsRejectedBaselineAndDefinesSummary()
        {
            BuildExecutionContext context = CreateContext(CheatBuildMode.Enabled);
            context.RecordReleaseBaselineEvidence(
                new ReleaseBaselineEvidence(
                    BaselineKey,
                    BaselineCompatibilityHash,
                    ReleaseBaselineDecision.Rejected,
                    "compatibility hash does not match the current build."));
            BuildRunResult result = CreateResult(context);
            context.SealForPublication();
            BuildResultManifestSnapshot snapshot =
                BuildResultManifestWriter.FreezeForPublication(context, result);
            BuildResultManifestWriter.ValidatePublicationCapacity(snapshot);
            BuildResultManifestWriter.Write(snapshot, result);

            string manifest = File.ReadAllText(result.ResultManifestPath, Encoding.UTF8);
            StringAssert.Contains("\"key\": \"" + BaselineKey + "\"", manifest);
            StringAssert.Contains(
                "\"compatibilityHash\": \"" + BaselineCompatibilityHash + "\"",
                manifest);
            StringAssert.Contains("\"decision\": \"rejected\"", manifest);
            StringAssert.Contains("compatibility hash does not match", manifest);

            string normalized = CheatBuildDefineUtility.Normalize(
                PlayerSettings.GetScriptingDefineSymbols(context.Request.NamedTarget),
                cheatEnabled: true);
            StringAssert.Contains(
                "\"orderedSha256\": \"" + ComputeSha256(normalized) + "\"",
                manifest);
            StringAssert.Contains("\"count\": " + CountSymbols(normalized), manifest);
            StringAssert.Contains("\"cheatSymbolPresent\": true", manifest);
        }

        [Test]
        public void Manifest_OmitsBaselineSectionWhenNoBaselineWasEvaluated()
        {
            BuildExecutionContext context = CreateContext(CheatBuildMode.Disabled);
            BuildRunResult result = CreateResult(context);
            context.SealForPublication();
            BuildResultManifestSnapshot snapshot =
                BuildResultManifestWriter.FreezeForPublication(context, result);
            BuildResultManifestWriter.ValidatePublicationCapacity(snapshot);
            BuildResultManifestWriter.Write(snapshot, result);

            string manifest = File.ReadAllText(result.ResultManifestPath, Encoding.UTF8);
            StringAssert.Contains("\"baseline\": []", manifest);
            StringAssert.Contains("\"cheatSymbolPresent\": false", manifest);
        }

        [Test]
        public void RecordReleaseBaselineEvidence_ReplacesDecisionForSameKey()
        {
            BuildExecutionContext context = CreateContext(CheatBuildMode.Disabled);
            context.RecordReleaseBaselineEvidence(
                new ReleaseBaselineEvidence(
                    BaselineKey,
                    BaselineCompatibilityHash,
                    ReleaseBaselineDecision.Rejected,
                    "preflight rejected the baseline."));
            context.RecordReleaseBaselineEvidence(
                new ReleaseBaselineEvidence(
                    BaselineKey,
                    BaselineCompatibilityHash,
                    ReleaseBaselineDecision.Reused,
                    "execution resolved the baseline."));

            IReadOnlyList<ReleaseBaselineEvidence> decisions =
                context.ReleaseBaselineDecisions;
            Assert.That(decisions.Count, Is.EqualTo(1));
            Assert.That(decisions[0].Decision, Is.EqualTo(ReleaseBaselineDecision.Reused));
            Assert.That(decisions[0].Reason, Is.EqualTo("execution resolved the baseline."));
        }

        [Test]
        public void RecordReleaseBaselineEvidence_AfterSeal_FailsClosed()
        {
            BuildExecutionContext context = CreateContext(CheatBuildMode.Disabled);
            context.SealForPublication();

            Assert.Throws<InvalidOperationException>(() =>
                context.RecordReleaseBaselineEvidence(
                    new ReleaseBaselineEvidence(
                        BaselineKey,
                        BaselineCompatibilityHash,
                        ReleaseBaselineDecision.Reused,
                        "late decision.")));
        }

        private BuildExecutionContext CreateContext(CheatBuildMode cheatMode)
        {
            string buildRoot = Path.Combine(projectRoot, "Build");
            string outputDirectory = Path.Combine(buildRoot, "Windows", "Release");
            var request = new BuildRequest(
                "TestCompany",
                "TestProduct",
                "com.example.test",
                "Assets/Resources/VersionInfoData.asset",
                Array.Empty<string>(),
                cheatMode,
                BuildTarget.StandaloneWindows64,
                NamedBuildTarget.Standalone,
                ScriptingImplementation.Mono2x,
                projectRoot,
                buildRoot,
                Path.Combine(outputDirectory, "TestProduct.exe"),
                outputDirectory,
                outputIsFolder: false,
                deleteDebugFiles: true,
                debugBuild: true,
                exportAndroidProject: false,
                allowExternalOutput: false,
                cheatOverride: null,
                batchMode: false,
                applicationVersion: "0.1.0",
                identityOverride: BuildIdentityOverride.Empty,
                steps: Array.Empty<BuildStepInvocation>(),
                sourceCleanlinessPolicy: BuildSourceCleanlinessPolicy.RequireClean,
                purpose: BuildPurpose.Development);
            return new BuildExecutionContext(
                request,
                "evidence-baseline-test-run",
                new NoOpEventSink());
        }

        private static BuildRunResult CreateResult(BuildExecutionContext context)
        {
            return new BuildRunResult(
                context.RunId,
                succeeded: false,
                context.Request.OutputPath,
                BuildResultManifestWriter.GetManifestPath(
                    context.Request,
                    context.RunId),
                Array.Empty<BuildStepResult>(),
                new InvalidOperationException("simulated baseline rejection"));
        }

        private static int CountSymbols(string normalized)
        {
            return normalized.Length == 0 ? 0 : normalized.Split(';').Length;
        }

        private static string ComputeSha256(string value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(new UTF8Encoding(false).GetBytes(value));
                var builder = new StringBuilder(hash.Length * 2);
                for (int index = 0; index < hash.Length; index++)
                {
                    builder.Append(
                        hash[index].ToString("x2", CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }

        private sealed class NoOpEventSink : IBuildEventSink
        {
            public void RunStarted(
                BuildExecutionContext context,
                IReadOnlyList<CompiledBuildStep> plan)
            {
            }

            public void StepStarted(
                BuildExecutionContext context,
                CompiledBuildStep step)
            {
            }

            public void StepFinished(
                BuildExecutionContext context,
                BuildStepResult result)
            {
            }

            public void RunFinished(
                BuildExecutionContext context,
                BuildRunResult result)
            {
            }
        }
    }
}
