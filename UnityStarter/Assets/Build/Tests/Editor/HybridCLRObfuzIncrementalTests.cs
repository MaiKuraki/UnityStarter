using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.TestTools;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class HybridCLRObfuzIncrementalTests
    {
        private readonly List<string> fixtureRoots = new List<string>();

        [TearDown]
        public void TearDown()
        {
            for (int index = fixtureRoots.Count - 1; index >= 0; index--)
            {
                string root = fixtureRoots[index];
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
                {
                    continue;
                }

                try
                {
                    Directory.Delete(root, recursive: true);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            fixtureRoots.Clear();
        }

        [Test]
        public void VendorLayoutChange_DisablesIncrementalAndSelectsCleanFallback()
        {
            HybridCLRObfuzIncrementalCapability capability =
                HybridCLRObfuzIncrementalSupport.EvaluateShape(
                    new HybridCLRObfuzVendorAotApiShape(
                        hasBaseObfuz: true,
                        hasHybridCLRObfuzMethods: true,
                        hasCompileDll: true,
                        hasImplicitAotDirectoryResolver: false,
                        hasGeneratedCppDirectory: true,
                        hasAotGenericReferenceOutput: true));

            Assert.That(capability.IsSupported, Is.False);
            StringAssert.Contains(
                "GetAssembliesPostIl2CppStripDir",
                capability.Reason);
            Assert.That(
                HybridCLRObfuzHotUpdateStrategyFactory.SelectKind(
                    BuildIncrementality.Incremental,
                    capability),
                Is.EqualTo(HybridCLRObfuzHotUpdateStrategyKind.Clean));
            Assert.That(
                HybridCLRObfuzHotUpdateStrategyFactory.SelectKind(
                    BuildIncrementality.Incremental,
                    HybridCLRObfuzIncrementalCapability.Supported()),
                Is.EqualTo(HybridCLRObfuzHotUpdateStrategyKind.Baseline));
        }

        [Test]
        public void MissingBaseline_FailsBeforeIncrementalBuild()
        {
            string projectRoot = CreateProjectRoot();
            string buildRoot = Path.Combine(projectRoot, "Build");
            Directory.CreateDirectory(buildRoot);
            string finalDirectory = Path.Combine(
                buildRoot,
                "missing-baseline");
            string hash = new string('a', 64);
            var expectation = new HybridCLRReleaseBaselineExpectation(
                projectRoot,
                buildRoot,
                finalDirectory,
                "release",
                "com.example.tests",
                "1.0.0",
                "hot-update",
                BuildTarget.StandaloneWindows64.ToString(),
                NamedBuildTarget.Standalone.ToString(),
                ScriptingImplementation.IL2CPP.ToString(),
                Application.unityVersion,
                "hybridclr-package",
                "hybridclr-obfuz",
                Array.Empty<HybridCLRReleaseBaselineProviderEvidence>(),
                hash,
                hash,
                hash,
                hash,
                new[] { "HotUpdate.Main" });

            DirectoryNotFoundException exception = Assert.Throws<
                DirectoryNotFoundException>(() =>
                HybridCLRReleaseBaselineStore.ValidateAndResolve(
                    expectation,
                    requireProviderEvidenceMatch: false));

            StringAssert.Contains("release baseline is missing", exception.Message);
        }

        [Test]
        public void ReleaseBaselineAotScope_CopiesValidatedBaselineAndRestoresOriginal()
        {
            string projectRoot = CreateProjectRoot();
            string implicitDirectory = Path.Combine(
                projectRoot,
                "Library",
                "HybridCLR",
                "AssembliesPostIl2CppStrip",
                "StandaloneWindows64");
            Directory.CreateDirectory(implicitDirectory);
            File.WriteAllBytes(
                Path.Combine(implicitDirectory, "workspace.dll"),
                new byte[] { 1, 2, 3, 4 });
            string nestedDirectory =
                Path.Combine(implicitDirectory, "nested");
            Directory.CreateDirectory(nestedDirectory);
            File.WriteAllText(
                Path.Combine(nestedDirectory, "state.txt"),
                "nested-state");
            HybridCLRReleaseBaseline baseline =
                CreateBaselineFixture(projectRoot);
            var plan = new HybridCLRGenerationPlan(projectRoot);
            plan.AddMirrorDirectory(implicitDirectory);

            using (HybridCLRGenerationTransaction transaction =
                   HybridCLRGenerationTransaction.Begin(plan))
            {
                using (HybridCLRReleaseBaselineAotScope.Bind(
                           transaction,
                           implicitDirectory,
                           baseline))
                {
                    Assert.That(
                        File.Exists(Path.Combine(
                            implicitDirectory,
                            "workspace.dll")),
                        Is.False);
                    CollectionAssert.AreEqual(
                        new byte[] { 9, 8, 7 },
                        File.ReadAllBytes(Path.Combine(
                            implicitDirectory,
                            "mscorlib.dll")));
                }

                CollectionAssert.AreEqual(
                    new byte[] { 1, 2, 3, 4 },
                    File.ReadAllBytes(Path.Combine(
                        implicitDirectory,
                        "workspace.dll")));
                Assert.That(
                    File.Exists(Path.Combine(
                        implicitDirectory,
                        "mscorlib.dll")),
                    Is.False);
                Assert.That(
                    File.ReadAllText(Path.Combine(
                        nestedDirectory,
                        "state.txt")),
                    Is.EqualTo("nested-state"));

                string journalPath =
                    HybridCLRGenerationTransaction
                        .GetActiveJournalPathForTesting(projectRoot);
                string stateRoot = Path.GetDirectoryName(journalPath);
                string[] scratchDirectories = Directory.GetDirectories(stateRoot);
                Assert.That(scratchDirectories, Has.Length.EqualTo(1));
                Assert.That(
                    Directory.GetFileSystemEntries(
                        scratchDirectories[0],
                        "discard-*",
                        SearchOption.TopDirectoryOnly),
                    Is.Empty);
            }
        }

        [Test]
        public void ReleaseBaselineAotScope_RestoresOriginalAfterVendorException()
        {
            string projectRoot = CreateProjectRoot();
            string implicitDirectory = Path.Combine(
                projectRoot,
                "Library",
                "HybridCLR",
                "AssembliesPostIl2CppStrip",
                "StandaloneWindows64");
            Directory.CreateDirectory(implicitDirectory);
            string originalPath =
                Path.Combine(implicitDirectory, "workspace.dll");
            File.WriteAllText(originalPath, "workspace-original");
            HybridCLRReleaseBaseline baseline =
                CreateBaselineFixture(projectRoot);
            var plan = new HybridCLRGenerationPlan(projectRoot);
            plan.AddMirrorDirectory(implicitDirectory);

            using (HybridCLRGenerationTransaction transaction =
                   HybridCLRGenerationTransaction.Begin(plan))
            {
                try
                {
                    using (HybridCLRReleaseBaselineAotScope.Bind(
                               transaction,
                               implicitDirectory,
                               baseline))
                    {
                        throw new InvalidOperationException(
                            "simulated vendor failure");
                    }
                }
                catch (InvalidOperationException exception)
                {
                    StringAssert.Contains(
                        "simulated vendor failure",
                        exception.Message);
                }

                Assert.That(
                    File.ReadAllText(originalPath),
                    Is.EqualTo("workspace-original"));
                Assert.That(
                    File.Exists(Path.Combine(
                        implicitDirectory,
                        "mscorlib.dll")),
                    Is.False);
            }

            Assert.That(
                File.Exists(
                    HybridCLRGenerationTransaction
                        .GetActiveJournalPathForTesting(projectRoot)),
                Is.False);
        }

        [Test]
        public void ConcurrentWorkspaceAndGenerationLease_IsRejectedBeforeBinding()
        {
            string projectRoot = CreateProjectRoot();
            string implicitDirectory = Path.Combine(
                projectRoot,
                "Library",
                "HybridCLR",
                "AssembliesPostIl2CppStrip",
                "StandaloneWindows64");
            Directory.CreateDirectory(implicitDirectory);
            HybridCLRReleaseBaseline baseline =
                CreateBaselineFixture(projectRoot);
            var plan = new HybridCLRGenerationPlan(projectRoot);
            plan.AddMirrorDirectory(implicitDirectory);

            using (BuildWorkspaceLease.Acquire(
                       projectRoot,
                       "obfuz-incremental-test",
                       BuildWorkspaceOperation.Build))
            using (HybridCLRGenerationTransaction transaction =
                   HybridCLRGenerationTransaction.Begin(plan))
            using (HybridCLRReleaseBaselineAotScope.Bind(
                       transaction,
                       implicitDirectory,
                       baseline))
            {
                Assert.Throws<BuildWorkspaceBusyException>(() =>
                    BuildWorkspaceLease.Acquire(
                        projectRoot,
                        "obfuz-incremental-second",
                        BuildWorkspaceOperation.Build));
                Assert.Throws<InvalidOperationException>(() =>
                    HybridCLRGenerationTransaction.Begin(plan));
            }
        }

        [TestCase(
            "method-bridge",
            "Library/Generated/MethodBridge.inc")]
        [TestCase(
            "aot-generic-references",
            "Assets/HybridCLR/Generate/AOTGenericReferences.cs")]
        public void CompatibilityFingerprintChange_RequiresFullPlayer(
            string changedKind,
            string changedRelativePath)
        {
            string projectRoot = CreateProjectRoot();
            const string methodBridgeRelativePath =
                "Library/Generated/MethodBridge.inc";
            const string aotReferencesRelativePath =
                "Assets/HybridCLR/Generate/AOTGenericReferences.cs";
            string methodBridgePath = Path.Combine(
                projectRoot,
                methodBridgeRelativePath.Replace(
                    '/',
                    Path.DirectorySeparatorChar));
            string aotReferencesPath = Path.Combine(
                projectRoot,
                aotReferencesRelativePath.Replace(
                    '/',
                    Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(methodBridgePath));
            Directory.CreateDirectory(Path.GetDirectoryName(aotReferencesPath));
            File.WriteAllText(methodBridgePath, "method-bridge-v1");
            File.WriteAllText(aotReferencesPath, "aot-references-v1");
            HybridCLRReleaseBaselineProviderEvidence evidence =
                CreateFingerprintEvidence(
                    methodBridgePath,
                    methodBridgeRelativePath,
                    aotReferencesPath,
                    aotReferencesRelativePath);
            string changedPath = changedKind == "method-bridge"
                ? methodBridgePath
                : aotReferencesPath;
            File.WriteAllText(changedPath, "changed");

            InvalidDataException exception = Assert.Throws<
                InvalidDataException>(() =>
                ObfuzReleaseBaselineEvidence
                    .ValidateIncrementalCompatibilityFingerprints(
                        new[] { evidence },
                        projectRoot,
                        methodBridgePath,
                        aotReferencesPath));

            StringAssert.Contains(
                "Full Player rebuild required",
                exception.Message);
            StringAssert.Contains(
                changedRelativePath,
                exception.Message);
        }

        [Test]
        public void CompatibilityFingerprint_WhenMatching_IsAccepted()
        {
            string projectRoot = CreateProjectRoot();
            const string methodBridgeRelativePath =
                "Library/Generated/MethodBridge.inc";
            const string aotReferencesRelativePath =
                "Assets/HybridCLR/Generate/AOTGenericReferences.cs";
            string methodBridgePath = Path.Combine(
                projectRoot,
                methodBridgeRelativePath.Replace(
                    '/',
                    Path.DirectorySeparatorChar));
            string aotReferencesPath = Path.Combine(
                projectRoot,
                aotReferencesRelativePath.Replace(
                    '/',
                    Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(methodBridgePath));
            Directory.CreateDirectory(Path.GetDirectoryName(aotReferencesPath));
            File.WriteAllText(methodBridgePath, "method-bridge-v1");
            File.WriteAllText(aotReferencesPath, "aot-references-v1");
            HybridCLRReleaseBaselineProviderEvidence evidence =
                CreateFingerprintEvidence(
                    methodBridgePath,
                    methodBridgeRelativePath,
                    aotReferencesPath,
                    aotReferencesRelativePath);

            Assert.DoesNotThrow(() =>
                ObfuzReleaseBaselineEvidence
                    .ValidateIncrementalCompatibilityFingerprints(
                        new[] { evidence },
                        projectRoot,
                        methodBridgePath,
                        aotReferencesPath));
        }

        [Test]
        public void IncrementalExecutionTrace_ReportsNoPlayerBuildCalls()
        {
            var trace = new HybridCLRIncrementalExecutionTrace();
            trace.Add("BindAotBaseline");
            trace.Add("CompileDll");
            trace.Add("ObfuscateHotUpdateAssemblies");
            trace.Add("GenerateMethodBridge");
            trace.Add("GenerateAOTGenericReferences");
            trace.Add("CompileDllForAotReferenceClosure");
            trace.Add("ObfuscateForAotReferenceClosure");
            trace.Add("GenerateMethodBridgeForAotReferenceClosure");
            trace.Add("GenerateAOTGenericReferencesClosure");
            trace.Add("VerifyBaselineFingerprints");
            trace.Add("RestoreImplicitAotDirectory");
            trace.Add("StageHotUpdateOutputs");
            LogAssert.Expect(
                LogType.Log,
                new Regex(
                    "Incremental execution completed without " +
                    "BuildPipeline\\.BuildPlayer calls=0 " +
                    "operations=\\[BindAotBaseline,CompileDll," +
                    "ObfuscateHotUpdateAssemblies,GenerateMethodBridge," +
                    "GenerateAOTGenericReferences," +
                    "CompileDllForAotReferenceClosure," +
                    "ObfuscateForAotReferenceClosure," +
                    "GenerateMethodBridgeForAotReferenceClosure," +
                    "GenerateAOTGenericReferencesClosure," +
                    "VerifyBaselineFingerprints," +
                    "RestoreImplicitAotDirectory,StageHotUpdateOutputs\\]"));
            trace.LogCompleted();
        }

        private string CreateProjectRoot()
        {
            string repositoryRoot = Directory.GetParent(
                Application.dataPath).FullName;
            string root = Path.Combine(
                repositoryRoot,
                "Temp",
                "ObfuzIncrementalTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "Assets"));
            Directory.CreateDirectory(Path.Combine(root, "ProjectSettings"));
            fixtureRoots.Add(root);
            return root;
        }

        private static HybridCLRReleaseBaseline CreateBaselineFixture(
            string projectRoot)
        {
            string baselineDirectory = Path.Combine(
                projectRoot,
                "Build",
                "Baseline");
            string aotDirectory = Path.Combine(
                baselineDirectory,
                HybridCLRReleaseBaselineStore.AOTDirectoryName);
            Directory.CreateDirectory(aotDirectory);
            File.WriteAllBytes(
                Path.Combine(aotDirectory, "mscorlib.dll"),
                new byte[] { 9, 8, 7 });
            return new HybridCLRReleaseBaseline(
                baselineDirectory,
                aotDirectory,
                "manifest-hash",
                Array.Empty<HybridCLRReleaseBaselineProviderEvidence>());
        }

        private static HybridCLRReleaseBaselineProviderEvidence
            CreateFingerprintEvidence(
                string methodBridgePath,
                string methodBridgeRelativePath,
                string aotReferencesPath,
                string aotReferencesRelativePath)
        {
            return HybridCLRReleaseBaselineStore.CreateProviderEvidence(
                ObfuzReleaseBaselineEvidence.ProviderId,
                new[]
                {
                    ObfuzReleaseBaselineEvidence.MethodBridgeKind,
                    ObfuzReleaseBaselineEvidence.AOTGenericReferencesKind
                },
                new[]
                {
                    new HybridCLRReleaseBaselineEvidenceEntry
                    {
                        kind = ObfuzReleaseBaselineEvidence.MethodBridgeKind,
                        identity = methodBridgeRelativePath,
                        byteLength =
                            new FileInfo(methodBridgePath).Length,
                        sha256 =
                            HybridCLRReleaseBaselineStore.ComputeFileSha256(
                                methodBridgePath)
                    },
                    new HybridCLRReleaseBaselineEvidenceEntry
                    {
                        kind =
                            ObfuzReleaseBaselineEvidence
                                .AOTGenericReferencesKind,
                        identity = aotReferencesRelativePath,
                        byteLength =
                            new FileInfo(aotReferencesPath).Length,
                        sha256 =
                            HybridCLRReleaseBaselineStore.ComputeFileSha256(
                                aotReferencesPath)
                    }
                });
        }

    }
}
