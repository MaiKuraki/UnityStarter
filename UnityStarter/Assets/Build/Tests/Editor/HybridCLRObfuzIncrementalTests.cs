using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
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
        public void ObfuzGenerationPlan_AddsAotBindingOnlyForIncrementalGeneration()
        {
            if (HybridCLRPackageApi.SettingsUtil == null)
            {
                Assert.Ignore("HybridCLR is not installed in this project.");
            }

            string projectRoot = Directory.GetParent(
                Application.dataPath).FullName;
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            var processor = new HybridCLRObfuzHotUpdateProcessor(
                ObfuzPassPreset.VendorSettings,
                ObfuzHotUpdateAssemblyScope.Empty);
            HybridCLRGenerationPlan fullPlan =
                HybridCLRGenerationPlanFactory.Create(
                    target,
                    fullGeneration: true,
                    processor);
            HybridCLRGenerationPlan incrementalPlan =
                HybridCLRGenerationPlanFactory.Create(
                    target,
                    fullGeneration: false,
                    processor);
            string generatedCppDirectory =
                HybridCLRGenerationPlanFactory.ResolveProjectPath(
                    projectRoot,
                    HybridCLRGenerationPlanFactory
                        .GetSettingsUtilStringProperty("GeneratedCppDir"));
            string methodBridgePath = Path.GetFullPath(Path.Combine(
                generatedCppDirectory,
                "MethodBridge.inc"));

            Assert.That(
                ContainsPlanPath(fullPlan, methodBridgePath),
                Is.False);
            Assert.That(
                ContainsPlanPath(incrementalPlan, methodBridgePath),
                Is.True);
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
        public void ReleaseBaselineAotScope_WhenImplicitDirectoryWasAbsent_AllowsSuspension()
        {
            string projectRoot = CreateProjectRoot();
            string implicitDirectory = Path.Combine(
                projectRoot,
                "Library",
                "HybridCLR",
                "AssembliesPostIl2CppStrip",
                "StandaloneWindows64");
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
                            "mscorlib.dll")),
                        Is.True);
                }

                Assert.That(Directory.Exists(implicitDirectory), Is.False);
                string stateRoot = Path.GetDirectoryName(
                    HybridCLRGenerationTransaction
                        .GetActiveJournalPathForTesting(projectRoot));
                string[] scratchDirectories =
                    Directory.GetDirectories(stateRoot);
                Assert.That(scratchDirectories, Has.Length.EqualTo(1));
                Assert.That(
                    Directory.GetFileSystemEntries(
                        scratchDirectories[0],
                        "discard-*",
                        SearchOption.TopDirectoryOnly),
                    Is.Empty);

                using (transaction.SuspendForSourceQualification())
                {
                    Assert.That(
                        Directory.Exists(implicitDirectory),
                        Is.False);
                }
            }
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

        [Test]
        public void MethodBridgeChange_RequiresFullPlayer()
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
            File.WriteAllText(
                aotReferencesPath,
                CreateAOTReferenceSource(
                    new[] { "mscorlib.dll" },
                    new[] { "System.Collections.Generic.List<int>" },
                    new[] { "System.Collections.Generic.List<int>.Add(int)" }));
            HybridCLRReleaseBaselineProviderEvidence evidence =
                CreateCompatibilityEvidence(
                    projectRoot,
                    methodBridgePath,
                    methodBridgeRelativePath,
                    aotReferencesPath,
                    aotReferencesRelativePath);
            File.WriteAllText(methodBridgePath, "changed");

            InvalidDataException exception = Assert.Throws<
                InvalidDataException>(() =>
                ObfuzReleaseBaselineEvidence
                    .ValidateIncrementalCompatibility(
                        new[] { evidence },
                        projectRoot,
                        methodBridgePath,
                        aotReferencesPath));

            StringAssert.Contains(
                "Full Player rebuild required",
                exception.Message);
            StringAssert.Contains(
                methodBridgeRelativePath,
                exception.Message);
        }

        [Test]
        public void AOTReferenceSubset_WithDifferentFileHash_IsAccepted()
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
            string baselineSource = CreateAOTReferenceSource(
                new[] { "mscorlib.dll", "System.Core.dll" },
                new[]
                {
                    "System.Collections.Generic.List<int>",
                    "System.Collections.Generic.Dictionary<string, int>"
                },
                new[]
                {
                    "System.Collections.Generic.List<int>.Add(int)",
                    "System.Collections.Generic.Dictionary<string, int>.TryGetValue(string, out int)"
                });
            File.WriteAllText(aotReferencesPath, baselineSource);
            HybridCLRReleaseBaselineProviderEvidence evidence =
                CreateCompatibilityEvidence(
                    projectRoot,
                    methodBridgePath,
                    methodBridgeRelativePath,
                    aotReferencesPath,
                    aotReferencesRelativePath);
            File.WriteAllText(
                aotReferencesPath,
                CreateAOTReferenceSource(
                    new[] { "mscorlib.dll" },
                    new[] { "System.Collections.Generic.List<int>" },
                    new[] { "System.Collections.Generic.List<int>.Add(int)" }));
            Assert.That(
                new FileInfo(aotReferencesPath).Length,
                Is.Not.EqualTo(Encoding.UTF8.GetByteCount(baselineSource)));

            Assert.DoesNotThrow(() =>
                ObfuzReleaseBaselineEvidence
                    .ValidateIncrementalCompatibility(
                        new[] { evidence },
                        projectRoot,
                        methodBridgePath,
                        aotReferencesPath));
        }

        [Test]
        public void AOTReferenceAdditionalRequirement_RequiresFullPlayer()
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
            File.WriteAllText(
                aotReferencesPath,
                CreateAOTReferenceSource(
                    new[] { "mscorlib.dll" },
                    new[] { "System.Collections.Generic.List<int>" },
                    new[] { "System.Collections.Generic.List<int>.Add(int)" }));
            HybridCLRReleaseBaselineProviderEvidence evidence =
                CreateCompatibilityEvidence(
                    projectRoot,
                    methodBridgePath,
                    methodBridgeRelativePath,
                    aotReferencesPath,
                    aotReferencesRelativePath);
            File.WriteAllText(
                aotReferencesPath,
                CreateAOTReferenceSource(
                    new[] { "mscorlib.dll" },
                    new[]
                    {
                        "System.Collections.Generic.List<int>",
                        "System.Collections.Generic.Dictionary<string, int>"
                    },
                    new[]
                    {
                        "System.Collections.Generic.List<int>.Add(int)",
                        "System.Collections.Generic.Dictionary<string, int>.TryGetValue(string, out int)"
                    }));

            LogAssert.Expect(
                LogType.Error,
                new Regex(
                    "\\[Obfuz\\]\\[Compatibility\\] AOTReference subset=false\\..*" +
                    "Full Player rebuild required\\.?"));
            InvalidDataException exception = Assert.Throws<
                InvalidDataException>(() =>
                ObfuzReleaseBaselineEvidence
                    .ValidateIncrementalCompatibility(
                        new[] { evidence },
                        projectRoot,
                        methodBridgePath,
                        aotReferencesPath));

            StringAssert.Contains(
                "Full Player rebuild required",
                exception.Message);
            StringAssert.Contains(
                "generic type",
                exception.Message);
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
            trace.Add("VerifyBaselineCompatibility");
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
                    "VerifyBaselineCompatibility," +
                    "RestoreImplicitAotDirectory,StageHotUpdateOutputs\\]"));
            trace.LogCompleted();
        }

        [Test]
        public void IncrementalExecutionTrace_OnFailure_ReportsCompletedOperations()
        {
            var trace = new HybridCLRIncrementalExecutionTrace();
            trace.Add("BindAotBaseline");
            trace.Add("CompileDll");
            trace.Add("ObfuscateHotUpdateAssemblies");
            LogAssert.Expect(
                LogType.Error,
                new Regex(
                    "Incremental execution failed without " +
                    "BuildPipeline\\.BuildPlayer calls=0 " +
                    "operations=\\[BindAotBaseline,CompileDll," +
                    "ObfuscateHotUpdateAssemblies\\] error=simulated"));
            trace.LogFailed(
                new InvalidOperationException("simulated"));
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

        private static bool ContainsPlanPath(
            HybridCLRGenerationPlan plan,
            string path)
        {
            for (int index = 0; index < plan.Entries.Count; index++)
            {
                if (string.Equals(
                        plan.Entries[index].Path,
                        path,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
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
            string symbolMappingPath = Path.Combine(
                baselineDirectory,
                HybridCLRReleaseBaselineStore.SymbolMappingFileName);
            File.WriteAllText(symbolMappingPath, "<mapping />");
            return new HybridCLRReleaseBaseline(
                baselineDirectory,
                aotDirectory,
                symbolMappingPath,
                new FileInfo(symbolMappingPath).Length,
                HybridCLRReleaseBaselineStore.ComputeFileSha256(
                    symbolMappingPath),
                "manifest-hash",
                Array.Empty<HybridCLRReleaseBaselineProviderEvidence>());
        }

        private static HybridCLRReleaseBaselineProviderEvidence
            CreateCompatibilityEvidence(
                string projectRoot,
                string methodBridgePath,
                string methodBridgeRelativePath,
                string aotReferencesPath,
                string aotReferencesRelativePath)
        {
            var entries = new List<HybridCLRReleaseBaselineEvidenceEntry>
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
            };
            var requiredKinds = new List<string>
            {
                ObfuzReleaseBaselineEvidence.MethodBridgeKind,
                ObfuzReleaseBaselineEvidence.AOTGenericReferencesKind
            };
            HybridCLRObfuzAOTReferenceInventory.CaptureEntries(
                entries,
                requiredKinds,
                projectRoot,
                aotReferencesPath);
            return HybridCLRReleaseBaselineStore.CreateProviderEvidence(
                ObfuzReleaseBaselineEvidence.ProviderId,
                requiredKinds,
                entries);
        }

        private static string CreateAOTReferenceSource(
            IReadOnlyList<string> assemblies,
            IReadOnlyList<string> types,
            IReadOnlyList<string> methods)
        {
            var builder = new StringBuilder(1024);
            builder.AppendLine("using System.Collections.Generic;");
            builder.AppendLine("public class AOTGenericReferences : UnityEngine.MonoBehaviour");
            builder.AppendLine("{");
            builder.AppendLine("    // {{ AOT assemblies");
            builder.AppendLine("    public static readonly IReadOnlyList<string> PatchedAOTAssemblyList = new List<string>");
            builder.AppendLine("    {");
            for (int index = 0; index < assemblies.Count; index++)
            {
                builder.Append("        \"");
                builder.Append(assemblies[index]);
                builder.AppendLine("\",");
            }

            builder.AppendLine("    };");
            builder.AppendLine("    // }}");
            builder.AppendLine("    // {{ AOT generic types");
            for (int index = 0; index < types.Count; index++)
            {
                builder.Append("    // ");
                builder.AppendLine(types[index]);
            }

            builder.AppendLine("    // }}");
            builder.AppendLine("    public void RefMethods()");
            builder.AppendLine("    {");
            for (int index = 0; index < methods.Count; index++)
            {
                builder.Append("        // ");
                builder.AppendLine(methods[index]);
            }

            builder.AppendLine("    }");
            builder.AppendLine("}");
            return builder.ToString();
        }

    }
}
