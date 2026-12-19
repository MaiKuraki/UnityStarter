using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Build.Pipeline.Editor;
using Build.Pipeline.Integrations.Obfuz.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class HybridCLRReleaseBaselineTests
    {
        private string sandboxRoot;
        private string projectRoot;
        private string buildRoot;
        private string aotSource;
        private string symbolMappingSource;

        [SetUp]
        public void SetUp()
        {
            sandboxRoot = Path.Combine(
                Path.GetTempPath(),
                "h" + Guid.NewGuid().ToString("N").Substring(0, 8));
            projectRoot = sandboxRoot;
            buildRoot = Path.Combine(projectRoot, "Build");
            aotSource = Path.Combine(projectRoot, "HybridCLRData", "AOT", "Windows");
            Directory.CreateDirectory(Path.Combine(projectRoot, "Assets"));
            Directory.CreateDirectory(Path.Combine(projectRoot, "ProjectSettings"));
            Directory.CreateDirectory(buildRoot);
            Directory.CreateDirectory(aotSource);
            WriteAOT("mscorlib.dll", "aot-original");
            WriteAOT("System.dll", "system-original");
            symbolMappingSource = Path.Combine(
                projectRoot,
                "Library",
                "Obfuz",
                "SymbolObfus",
                "symbol-mapping.xml");
            Directory.CreateDirectory(Path.GetDirectoryName(symbolMappingSource));
            File.WriteAllText(symbolMappingSource, "<mapping />");
        }

        [TearDown]
        public void TearDown()
        {
            if (string.IsNullOrWhiteSpace(sandboxRoot) || !Directory.Exists(sandboxRoot))
            {
                return;
            }

            string expectedParent = Path.GetFullPath(Path.GetTempPath())
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string candidate = Path.GetFullPath(sandboxRoot);
            Assert.That(Path.GetDirectoryName(candidate), Is.EqualTo(expectedParent));
            string directoryName = Path.GetFileName(candidate);
            Assert.That(directoryName, Does.StartWith("h"));
            Assert.That(directoryName.Length, Is.EqualTo(9));
            Assert.That(
                long.TryParse(
                    directoryName.Substring(1),
                    System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out _),
                Is.True);
            Directory.Delete(candidate, recursive: true);
        }

        [Test]
        public void Commit_PublishesHashedTargetIsolatedBaseline()
        {
            HybridCLRReleaseBaselineExpectation expectation = CreateExpectation();
            using (HybridCLRReleaseBaselineTransaction transaction =
                   HybridCLRReleaseBaselineTransaction.Stage(
                       expectation,
                       "player",
                       aotSource,
                       CreateVersion(),
                       symbolMappingSource))
            {
                transaction.CommitForTesting();
            }

            HybridCLRReleaseBaseline baseline =
                HybridCLRReleaseBaselineStore.ValidateAndResolve(expectation);
            Assert.That(Directory.Exists(baseline.AOTDirectory), Is.True);
            Assert.That(
                File.ReadAllText(Path.Combine(baseline.AOTDirectory, "mscorlib.dll")),
                Is.EqualTo("aot-original"));
            string manifest = File.ReadAllText(Path.Combine(
                baseline.Directory,
                HybridCLRReleaseBaselineStore.ManifestFileName));
            StringAssert.Contains("\"documentType\": \"hybridclr-release-baseline\"", manifest);
            StringAssert.Contains("\"buildConfiguration\": \"Release\"", manifest);
            StringAssert.Contains("\"playerInvocationId\": \"player\"", manifest);
            StringAssert.Contains("\"sha256\"", manifest);
            Assert.That(
                File.Exists(
                    HybridCLRReleaseBaselineTransaction.GetActiveJournalPathForTesting(
                        projectRoot)),
                Is.False);
        }

        [Test]
        public void Commit_WithoutSymbolMapping_PublishesTwoEntryBaseline()
        {
            HybridCLRReleaseBaselineExpectation expectation = CreateExpectation();
            using (HybridCLRReleaseBaselineTransaction transaction =
                   HybridCLRReleaseBaselineTransaction.Stage(
                       expectation,
                       "player",
                       aotSource,
                       CreateVersion(),
                       symbolMappingSourcePath: null))
            {
                transaction.CommitForTesting();
            }

            string finalDirectory = expectation.FinalDirectory;
            string[] topLevelEntries = Directory.GetFileSystemEntries(
                finalDirectory,
                "*",
                SearchOption.TopDirectoryOnly);
            Assert.That(topLevelEntries.Length, Is.EqualTo(2));
            string manifest = File.ReadAllText(Path.Combine(
                finalDirectory,
                HybridCLRReleaseBaselineStore.ManifestFileName));
            StringAssert.Contains("\"symbolMappingByteLength\": 0", manifest);

            HybridCLRReleaseBaseline baseline =
                HybridCLRReleaseBaselineStore.ValidateAndResolve(expectation);
            Assert.That(baseline.SymbolMappingPath, Is.Null);
            Assert.That(baseline.SymbolMappingByteLength, Is.EqualTo(0));
            InvalidDataException restoreException = Assert.Throws<InvalidDataException>(
                () => HybridCLRReleaseBaselineStore.RestoreSymbolMapping(
                    baseline,
                    Path.Combine(sandboxRoot, "restored", "symbol-mapping.xml")));
            StringAssert.Contains(
                "carries no Obfuz symbol mapping",
                restoreException.Message);
        }

        [Test]
        public void ValidateAndResolve_WhenExtraEntryWithoutMapping_FailsClosed()
        {
            HybridCLRReleaseBaselineExpectation expectation =
                PublishBaselineWithoutSymbolMapping();
            File.WriteAllText(
                Path.Combine(expectation.FinalDirectory, "stray.txt"),
                "stray");

            InvalidDataException exception = Assert.Throws<InvalidDataException>(() =>
                HybridCLRReleaseBaselineStore.ValidateAndResolve(expectation));
            StringAssert.Contains(
                "must contain exactly baseline.json and the AOT directory",
                exception.Message);
        }

        [Test]
        public void ValidateAndResolve_WhenDeclaredMappingIsMissing_FailsClosed()
        {
            HybridCLRReleaseBaselineExpectation expectation = PublishBaseline();
            File.Delete(Path.Combine(
                expectation.FinalDirectory,
                HybridCLRReleaseBaselineStore.SymbolMappingFileName));

            InvalidDataException exception = Assert.Throws<InvalidDataException>(() =>
                HybridCLRReleaseBaselineStore.ValidateAndResolve(expectation));
            StringAssert.Contains(
                "declares an Obfuz symbol mapping that is missing",
                exception.Message);
        }

        [Test]
        public void ValidateAndResolve_WhenAotFileIsTampered_FailsClosed()
        {
            HybridCLRReleaseBaselineExpectation expectation = PublishBaseline();
            File.WriteAllText(
                Path.Combine(expectation.FinalDirectory, "AOT", "mscorlib.dll"),
                "aot-tampered");

            InvalidDataException exception = Assert.Throws<InvalidDataException>(() =>
                HybridCLRReleaseBaselineStore.ValidateAndResolve(expectation));
            StringAssert.Contains("hash does not match", exception.Message);
        }

        [Test]
        public void ValidateAndResolve_WhenManifestIsCorrupt_FailsClosed()
        {
            HybridCLRReleaseBaselineExpectation expectation = PublishBaseline();
            File.WriteAllText(
                Path.Combine(
                    expectation.FinalDirectory,
                    HybridCLRReleaseBaselineStore.ManifestFileName),
                "{not-json");

            InvalidDataException exception = Assert.Throws<InvalidDataException>(() =>
                HybridCLRReleaseBaselineStore.ValidateAndResolve(expectation));
            StringAssert.Contains("not valid JSON", exception.Message);
        }

        [Test]
        public void ValidateAndResolve_WhenManifestExceedsSizeBudget_FailsClosed()
        {
            HybridCLRReleaseBaselineExpectation expectation = PublishBaseline();
            File.WriteAllBytes(
                Path.Combine(
                    expectation.FinalDirectory,
                    HybridCLRReleaseBaselineStore.ManifestFileName),
                new byte[
                    (int)HybridCLRReleaseBaselineStore.MaximumManifestBytes + 1]);

            InvalidDataException exception =
                Assert.Throws<InvalidDataException>(() =>
                    HybridCLRReleaseBaselineStore.ValidateAndResolve(
                        expectation));
            StringAssert.Contains("exceeds", exception.Message);
        }

        [Test]
        public void ProviderEvidence_ManifestRoundTrip_ExcludesSecretPlaintext()
        {
            const string secretMarker = "DYNAMIC_SECRET_SENTINEL_7D9B";
            HybridCLRReleaseBaselineProviderEvidence evidence =
                CaptureObfuzEvidence(secretMarker);
            HybridCLRReleaseBaselineExpectation expectation = CreateExpectation(
                providerId: ObfuzReleaseBaselineEvidence.ProviderId,
                providerEvidence: new[] { evidence });
            PublishBaseline(expectation);

            HybridCLRReleaseBaseline baseline =
                HybridCLRReleaseBaselineStore.ValidateAndResolve(expectation);
            Assert.That(baseline.ProviderEvidence.Count, Is.EqualTo(1));
            Assert.That(
                baseline.ProviderEvidence[0].providerId,
                Is.EqualTo(ObfuzReleaseBaselineEvidence.ProviderId));
            ObfuzReleaseBaselineEvidence.Validate(
                baseline.ProviderEvidence[0],
                new[] { "Game.HotUpdate" });
            string dynamicKeyPath = Path.Combine(
                projectRoot,
                "Assets",
                "Obfuz",
                "DynamicKey.bytes");
            string expectedDynamicKeyId =
                ObfuzDynamicSecretKeyPackage.ComputeKeyId(
                    File.ReadAllBytes(dynamicKeyPath));
            HybridCLRReleaseBaselineEvidenceEntry dynamicKeyEntry = null;
            for (int index = 0;
                 index < baseline.ProviderEvidence[0].entries.Length;
                 index++)
            {
                HybridCLRReleaseBaselineEvidenceEntry entry =
                    baseline.ProviderEvidence[0].entries[index];
                if (string.Equals(
                        entry.kind,
                        ObfuzReleaseBaselineEvidence.DynamicKeyIdKind,
                        StringComparison.Ordinal))
                {
                    dynamicKeyEntry = entry;
                    break;
                }
            }

            Assert.That(dynamicKeyEntry, Is.Not.Null);
            Assert.That(
                dynamicKeyEntry.identity,
                Is.EqualTo(expectedDynamicKeyId));

            string manifest = File.ReadAllText(Path.Combine(
                expectation.FinalDirectory,
                HybridCLRReleaseBaselineStore.ManifestFileName));
            StringAssert.Contains("\"providerEvidence\"", manifest);
            StringAssert.Contains("\"dynamic-key-id\"", manifest);
            StringAssert.Contains("\"dynamic-key-compatibility\"", manifest);
            StringAssert.Contains("\"method-bridge\"", manifest);
            StringAssert.Contains("\"aot-generic-references\"", manifest);
            StringAssert.DoesNotContain(secretMarker, manifest);
        }

        [Test]
        public void ProviderEvidence_WhenTampered_FailsClosed()
        {
            HybridCLRReleaseBaselineProviderEvidence evidence =
                CaptureObfuzEvidence("tapersecret");
            HybridCLRReleaseBaselineExpectation expectation = CreateExpectation(
                providerId: ObfuzReleaseBaselineEvidence.ProviderId,
                providerEvidence: new[] { evidence });
            PublishBaseline(expectation);

            HybridCLRReleaseBaselineStore.Manifest manifest = ReadManifest(expectation);
            manifest.providerEvidence[0].entries[0].sha256 =
                new string('0', 64);
            manifest.providerEvidence[0].checksum =
                HybridCLRReleaseBaselineStore.ComputeProviderEvidenceChecksum(
                    manifest.providerEvidence[0]);
            manifest.manifestChecksum =
                HybridCLRReleaseBaselineStore.ComputeManifestChecksum(manifest);
            WriteManifest(expectation, manifest);

            InvalidDataException exception =
                Assert.Throws<InvalidDataException>(() =>
                    HybridCLRReleaseBaselineStore.ValidateAndResolve(
                        expectation));
            StringAssert.Contains("evidence does not match", exception.Message);
        }

        [Test]
        public void ProviderEvidence_WhenMissing_FailsClosed()
        {
            HybridCLRReleaseBaselineProviderEvidence evidence =
                CaptureObfuzEvidence("missingsecret");
            HybridCLRReleaseBaselineExpectation expectation = CreateExpectation(
                providerId: ObfuzReleaseBaselineEvidence.ProviderId,
                providerEvidence: new[] { evidence });
            PublishBaseline(expectation);

            HybridCLRReleaseBaselineStore.Manifest manifest = ReadManifest(expectation);
            manifest.providerEvidence = null;
            manifest.manifestChecksum =
                HybridCLRReleaseBaselineStore.ComputeManifestChecksum(manifest);
            WriteManifest(expectation, manifest);

            Assert.Throws<InvalidDataException>(() =>
                HybridCLRReleaseBaselineStore.ValidateAndResolve(expectation));
        }

        [Test]
        public void ProviderEvidence_WhenEntryCountExceedsBudget_FailsClosed()
        {
            HybridCLRReleaseBaselineProviderEvidence evidence =
                CaptureObfuzEvidence("oversizedsecret");
            HybridCLRReleaseBaselineExpectation expectation = CreateExpectation(
                providerId: ObfuzReleaseBaselineEvidence.ProviderId,
                providerEvidence: new[] { evidence });
            PublishBaseline(expectation);

            HybridCLRReleaseBaselineStore.Manifest manifest = ReadManifest(expectation);
            int count =
                HybridCLRReleaseBaselineStore.MaximumProviderEvidenceEntryCount + 1;
            var entries =
                new HybridCLRReleaseBaselineEvidenceEntry[count];
            for (int index = 0; index < count; index++)
            {
                string identity = "assembly-" + index.ToString("D5");
                entries[index] = new HybridCLRReleaseBaselineEvidenceEntry
                {
                    kind = ObfuzReleaseBaselineEvidence.ActiveAssemblyKind,
                    identity = identity,
                    byteLength = 0,
                    sha256 = HybridCLRReleaseBaselineStore.ComputeTextSha256(
                        identity)
                };
            }

            manifest.providerEvidence[0].requiredKinds = new[]
            {
                ObfuzReleaseBaselineEvidence.ActiveAssemblyKind
            };
            manifest.providerEvidence[0].entries = entries;
            manifest.manifestChecksum =
                HybridCLRReleaseBaselineStore.ComputeManifestChecksum(manifest);
            WriteManifest(expectation, manifest);

            InvalidDataException exception =
                Assert.Throws<InvalidDataException>(() =>
                    HybridCLRReleaseBaselineStore.ValidateAndResolve(
                        expectation));
            StringAssert.Contains("must contain between", exception.Message);
        }

        [Test]
        public void ProviderEvidence_WhenCompatibilityIdentityChanges_FailsClosed()
        {
            HybridCLRReleaseBaselineProviderEvidence original =
                CaptureObfuzEvidence(
                    "identity-same",
                    policyIdentity: "Assets/Build/Policies/Release-A.asset|" +
                                    new string('a', 32));
            HybridCLRReleaseBaselineExpectation published = CreateExpectation(
                providerId: ObfuzReleaseBaselineEvidence.ProviderId,
                providerEvidence: new[] { original });
            PublishBaseline(published);

            HybridCLRReleaseBaselineProviderEvidence changed =
                CaptureObfuzEvidence(
                    "identity-same",
                    policyIdentity: "Assets/Build/Policies/Release-B.asset|" +
                                    new string('b', 32));
            Assert.That(
                changed.checksum,
                Is.Not.EqualTo(original.checksum));
            HybridCLRReleaseBaselineExpectation current = CreateExpectation(
                finalDirectory: published.FinalDirectory,
                providerId: ObfuzReleaseBaselineEvidence.ProviderId,
                providerEvidence: new[] { changed });

            Assert.Throws<InvalidDataException>(() =>
                HybridCLRReleaseBaselineStore.ValidateAndResolve(current));
        }

        [TestCase("UnityVersion")]
        [TestCase("Backend")]
        [TestCase("Configuration")]
        public void ValidateAndResolve_WhenCompatibilityIdentityChanges_FailsClosed(
            string changedField)
        {
            HybridCLRReleaseBaselineExpectation original = PublishBaseline();
            HybridCLRReleaseBaselineExpectation changed = CreateExpectation(
                finalDirectory: original.FinalDirectory,
                unityVersion: changedField == "UnityVersion" ? "different-unity" : "test-editor-version",
                scriptingBackend: changedField == "Backend" ? "Mono2x" : "IL2CPP",
                compatibilityHash: changedField == "Configuration"
                    ? new string('f', 64)
                    : new string('e', 64));

            Assert.Throws<InvalidDataException>(() =>
                HybridCLRReleaseBaselineStore.ValidateAndResolve(changed));
        }

        [Test]
        public void Dispose_AfterPublish_RestoresExactPreviousBaseline()
        {
            HybridCLRReleaseBaselineExpectation expectation = PublishBaseline();
            WriteAOT("mscorlib.dll", "aot-replacement");
            WriteAOT("System.dll", "system-replacement");

            using (HybridCLRReleaseBaselineTransaction transaction =
                   HybridCLRReleaseBaselineTransaction.Stage(
                       expectation,
                       "player",
                       aotSource,
                       CreateVersion(),
                       symbolMappingSource))
            {
                transaction.Publish();
                Assert.That(
                    File.ReadAllText(Path.Combine(
                        expectation.FinalDirectory,
                        "AOT",
                        "mscorlib.dll")),
                    Is.EqualTo("aot-replacement"));
            }

            Assert.That(
                File.ReadAllText(Path.Combine(
                    expectation.FinalDirectory,
                    "AOT",
                    "mscorlib.dll")),
                Is.EqualTo("aot-original"));
            Assert.DoesNotThrow(() =>
                HybridCLRReleaseBaselineStore.ValidateAndResolve(expectation));
        }

        [Test]
        public void Eligibility_RequiresReleasePlayerWithDirectDependency()
        {
            var hot = new BuildStepInvocation(
                "hot",
                BuildStepTypeIds.HotUpdate);
            var directPlayer = new BuildStepInvocation(
                "player",
                BuildStepTypeIds.Player,
                dependencies: new[]
                {
                    new BuildInvocationDependency("hot")
                });
            BuildExecutionContext direct = CreateContext(
                debugBuild: false,
                hot,
                directPlayer);
            Assert.That(
                HybridCLRReleaseBaselineEligibility
                    .TryGetExplicitReleasePlayerConsumer(
                        direct,
                        hot,
                        out string playerId,
                        out _),
                Is.True);
            Assert.That(playerId, Is.EqualTo("player"));

            var content = new BuildStepInvocation(
                "content",
                BuildStepTypeIds.AssetContent,
                dependencies: new[]
                {
                    new BuildInvocationDependency("hot")
                });
            var transitivePlayer = new BuildStepInvocation(
                "player",
                BuildStepTypeIds.Player,
                dependencies: new[]
                {
                    new BuildInvocationDependency("content")
                });
            BuildExecutionContext transitive = CreateContext(
                debugBuild: false,
                hot,
                content,
                transitivePlayer);
            Assert.That(
                HybridCLRReleaseBaselineEligibility
                    .TryGetExplicitReleasePlayerConsumer(
                        transitive,
                        hot,
                        out _,
                        out _),
                Is.False);

            BuildExecutionContext development = CreateContext(
                debugBuild: true,
                hot,
                directPlayer);
            Assert.That(
                HybridCLRReleaseBaselineEligibility
                    .TryGetExplicitReleasePlayerConsumer(
                        development,
                        hot,
                        out _,
                        out _),
                Is.False);

            BuildExecutionContext localPreview = CreateContext(
                BuildPurpose.LocalReleasePreview,
                hot,
                directPlayer);
            Assert.That(localPreview.Request.CanPublishReleaseBaseline, Is.False);
            Assert.That(
                HybridCLRReleaseBaselineEligibility
                    .TryGetExplicitReleasePlayerConsumer(
                        localPreview,
                        hot,
                        out _,
                        out _),
                Is.False);

            BuildExecutionContext localUpdate = CreateContext(
                BuildPurpose.LocalUpdatePreview,
                hot);
            Assert.That(localUpdate.Request.CanPublishReleaseBaseline, Is.False);
            Assert.That(localUpdate.Request.CanConsumeReleaseBaseline, Is.True);
            Assert.That(
                HybridCLRReleaseBaselineEligibility
                    .TryGetExplicitReleasePlayerConsumer(
                        localUpdate,
                        hot,
                        out _,
                        out _),
                Is.False);
        }

        [Test]
        public void BaselinePaths_AreIsolatedByTargetAndBackend()
        {
            HybridCLRReleaseBaselineExpectation windows = CreateExpectation();
            HybridCLRReleaseBaselineExpectation android = CreateExpectation(
                finalDirectory: Path.Combine(
                    buildRoot,
                    ".buildpipeline",
                    "baselines",
                    "hybridclr",
                    "Android",
                    "IL2CPP",
                    windows.ReleaseKey),
                buildTarget: "Android");
            HybridCLRReleaseBaselineExpectation mono = CreateExpectation(
                finalDirectory: Path.Combine(
                    buildRoot,
                    ".buildpipeline",
                    "baselines",
                    "hybridclr",
                    "StandaloneWindows64",
                    "Mono2x",
                    windows.ReleaseKey),
                scriptingBackend: "Mono2x");

            Assert.That(android.FinalDirectory, Is.Not.EqualTo(windows.FinalDirectory));
            Assert.That(mono.FinalDirectory, Is.Not.EqualTo(windows.FinalDirectory));
        }

        [Test]
        public void CreateExpectation_PackageAssembly_ResolvesAuthoringIdentity()
        {
            if (!HybridCLRPackageApi.TryGetSettingsInstance(out _))
            {
                Assert.Ignore("HybridCLR is not installed in this project.");
            }

            string packageAssemblyPath =
                FindRuntimePackageAssemblyDefinitionPath();
            if (packageAssemblyPath == null)
            {
                Assert.Ignore(
                    "No runtime package assembly definition is installed.");
            }

            ResolvedHotUpdateAssembly resolved =
                HotUpdateAssemblyResolver.ResolveAssetPath(packageAssemblyPath);
            HotUpdateAssemblyDefinitionSource source = null;
            HybridCLRBuildConfiguration configuration = null;
            try
            {
                source = ScriptableObject.CreateInstance<
                    HotUpdateAssemblyDefinitionSource>();
                var sourceSerialized = new SerializedObject(source);
                SerializedProperty definitions = sourceSerialized.FindProperty(
                    HotUpdateAssemblyDefinitionSource
                        .AssemblyDefinitionsPropertyName);
                definitions.arraySize = 1;
                definitions.GetArrayElementAtIndex(0).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(
                        packageAssemblyPath);
                sourceSerialized.ApplyModifiedPropertiesWithoutUndo();

                configuration = ScriptableObject.CreateInstance<
                    HybridCLRBuildConfiguration>();
                var configurationSerialized =
                    new SerializedObject(configuration);
                SerializedProperty groups = configurationSerialized.FindProperty(
                    "assemblyOutputGroups");
                groups.arraySize = 1;
                SerializedProperty group = groups.GetArrayElementAtIndex(0);
                group.FindPropertyRelative("enabled").boolValue = true;
                group.FindPropertyRelative("deploymentGroupId").stringValue =
                    "live-content";
                group.FindPropertyRelative(
                        HybridCLRAssemblyOutputGroup
                            .AssemblySourcePropertyName)
                    .objectReferenceValue = source;
                configurationSerialized.ApplyModifiedPropertiesWithoutUndo();

                var invocation = new BuildStepInvocation(
                    "hot-update",
                    BuildStepTypeIds.HotUpdate,
                    configuration,
                    BuildIncrementality.Clean);
                BuildExecutionContext context = CreateContext(
                    debugBuild: false,
                    invocation);
                context.Version = CreateVersion();

                HybridCLRReleaseBaselineExpectation expectation =
                    HybridCLRReleaseBaselineStore.CreateExpectation(
                        context,
                        invocation,
                        configuration);

                Assert.That(
                    expectation.HotUpdateAssemblies,
                    Is.EqualTo(new[] { resolved.Name }));
                Assert.That(
                    expectation.AuthoringConfigurationHash,
                    Has.Length.EqualTo(64));

                HybridCLRReleaseBaselineExpectation repeated =
                    HybridCLRReleaseBaselineStore.CreateExpectation(
                        context,
                        invocation,
                        configuration);
                Assert.That(
                    repeated.AuthoringConfigurationHash,
                    Is.EqualTo(expectation.AuthoringConfigurationHash));
                Assert.That(
                    repeated.ReleaseKey,
                    Is.EqualTo(expectation.ReleaseKey));
            }
            finally
            {
                if (configuration != null)
                {
                    UnityEngine.Object.DestroyImmediate(configuration);
                }

                if (source != null)
                {
                    UnityEngine.Object.DestroyImmediate(source);
                }
            }
        }

        [Test]
        public void PlayerConfigurationHash_MatchesAcrossPreflightAndBuildTimeSymbolSets()
        {
            const string authoredSymbols = "PROJECT_AUTHORED;ENABLE_CHEAT";
            const string runScopedSymbols = "PROJECT_AUTHORED";
            BuildRequest releaseWithoutCheat = CreatePlayerHashRequest(
                cheatEnabled: false);
            BuildRequest releaseWithCheat = CreatePlayerHashRequest(
                cheatEnabled: true);

            string preflightHash =
                HybridCLRReleaseBaselineStore.ComputePlayerConfigurationHash(
                    releaseWithoutCheat,
                    authoredSymbols);
            string buildTimeHash =
                HybridCLRReleaseBaselineStore.ComputePlayerConfigurationHash(
                    releaseWithoutCheat,
                    runScopedSymbols);

            Assert.That(
                preflightHash,
                Is.EqualTo(buildTimeHash),
                "A release build must hash the same player configuration before and " +
                "after the global-state scope removes the leftover cheat symbol.");
            Assert.That(
                preflightHash,
                Is.EqualTo(
                    HybridCLRReleaseBaselineStore.ComputePlayerConfigurationHash(
                        releaseWithoutCheat,
                        " ENABLE_CHEAT ;PROJECT_AUTHORED;PROJECT_AUTHORED; ")),
                "Authored symbol order, spacing and duplicates must not reach the hash.");

            string cheatRequestedHash =
                HybridCLRReleaseBaselineStore.ComputePlayerConfigurationHash(
                    releaseWithCheat,
                    runScopedSymbols);
            Assert.That(
                cheatRequestedHash,
                Is.Not.EqualTo(buildTimeHash),
                "A build that requests the cheat symbol must hash a different player " +
                "configuration than one that does not.");
        }

        private HybridCLRReleaseBaselineExpectation PublishBaseline(
            HybridCLRReleaseBaselineExpectation expectation = null)
        {
            expectation = expectation ?? CreateExpectation();
            using (HybridCLRReleaseBaselineTransaction transaction =
                   HybridCLRReleaseBaselineTransaction.Stage(
                       expectation,
                       "player",
                       aotSource,
                       CreateVersion(),
                       symbolMappingSource))
            {
                transaction.CommitForTesting();
            }

            return expectation;
        }

        private HybridCLRReleaseBaselineExpectation PublishBaselineWithoutSymbolMapping()
        {
            HybridCLRReleaseBaselineExpectation expectation = CreateExpectation();
            using (HybridCLRReleaseBaselineTransaction transaction =
                   HybridCLRReleaseBaselineTransaction.Stage(
                       expectation,
                       "player",
                       aotSource,
                       CreateVersion(),
                       symbolMappingSourcePath: null))
            {
                transaction.CommitForTesting();
            }

            return expectation;
        }

        private HybridCLRReleaseBaselineExpectation CreateExpectation(
            string finalDirectory = null,
            string buildTarget = "StandaloneWindows64",
            string scriptingBackend = "IL2CPP",
            string unityVersion = "test-editor-version",
            string compatibilityHash = null,
            string providerId = HybridCLRHotUpdateProviderIds.Standard,
            IReadOnlyList<HybridCLRReleaseBaselineProviderEvidence>
                providerEvidence = null)
        {
            string releaseKey = new string('d', 64);
            string destination = finalDirectory ?? Path.Combine(
                buildRoot,
                ".buildpipeline",
                "baselines",
                "hybridclr",
                buildTarget,
                scriptingBackend,
                releaseKey);
            return new HybridCLRReleaseBaselineExpectation(
                projectRoot,
                buildRoot,
                destination,
                releaseKey,
                "com.test.product",
                "1.2.3",
                "hot",
                buildTarget,
                buildTarget == "Android" ? "Android" : "Standalone",
                scriptingBackend,
                unityVersion,
                "HybridCLR.Editor|8.12.0|test",
                providerId,
                providerEvidence
                    ?? Array.Empty<HybridCLRReleaseBaselineProviderEvidence>(),
                new string('a', 64),
                new string('b', 64),
                new string('c', 64),
                compatibilityHash ?? new string('e', 64),
                new[] { "Game.HotUpdate" });
        }

        private BuildVersionContext CreateVersion()
        {
            return new BuildVersionContext(
                "1.2.3",
                "42",
                "1.2.3.42",
                42,
                "0123456789abcdef",
                "42",
                "main",
                "2026-08-07T00:00:00Z",
                "git",
                Build.VersionControl.Editor.VersionControlWorkspaceEvidence.Unknown(
                    Build.VersionControl.Editor.VersionControlWorkspaceEvidence.MetadataUnavailable),
                BuildIdentityOrigin.ExplicitOverride);
        }

        private BuildExecutionContext CreateContext(
            bool debugBuild,
            params BuildStepInvocation[] invocations)
        {
            return CreateContext(
                debugBuild ? BuildPurpose.Development : BuildPurpose.Release,
                invocations);
        }

        private BuildExecutionContext CreateContext(
            BuildPurpose purpose,
            params BuildStepInvocation[] invocations)
        {
            string outputDirectory = Path.Combine(buildRoot, "Output");
            bool debugBuild = purpose == BuildPurpose.Development;
            var request = new BuildRequest(
                "TestCompany",
                "TestProduct",
                "com.test.product",
                "Assets/Generated/VersionInfo.asset",
                Array.Empty<string>(),
                CheatBuildMode.Disabled,
                BuildTarget.StandaloneWindows64,
                NamedBuildTarget.Standalone,
                ScriptingImplementation.IL2CPP,
                projectRoot,
                buildRoot,
                Path.Combine(outputDirectory, "TestProduct.exe"),
                outputDirectory,
                outputIsFolder: false,
                deleteDebugFiles: true,
                debugBuild: debugBuild,
                exportAndroidProject: false,
                allowExternalOutput: false,
                cheatOverride: null,
                batchMode: purpose != BuildPurpose.LocalReleasePreview
                    && purpose != BuildPurpose.LocalUpdatePreview,
                applicationVersion: "1.2.3",
                identityOverride: BuildIdentityOverride.Empty,
                steps: invocations,
                sourceCleanlinessPolicy: BuildSourceCleanlinessPolicy.RequireClean,
                purpose: purpose);
            var context = new BuildExecutionContext(
                request,
                "test-run",
                new NullEventSink());
            var plan = new CompiledBuildStep[invocations.Length];
            for (int index = 0; index < invocations.Length; index++)
            {
                IBuildStep step;
                switch (invocations[index].StepTypeId)
                {
                    case BuildStepTypeIds.HotUpdate:
                        step = new HotUpdateBuildStep();
                        break;
                    case BuildStepTypeIds.AssetContent:
                        step = new AssetContentBuildStep();
                        break;
                    default:
                        step = new PlayerBuildStep();
                        break;
                }

                plan[index] = new CompiledBuildStep(
                    invocations[index],
                    step,
                    isApplicable: true);
            }

            context.SetPlan(plan);
            return context;
        }

        private BuildRequest CreatePlayerHashRequest(bool cheatEnabled)
        {
            string outputDirectory = Path.Combine(buildRoot, "Output");
            return new BuildRequest(
                "TestCompany",
                "TestProduct",
                "com.test.product",
                "Assets/Generated/VersionInfo.asset",
                Array.Empty<string>(),
                cheatEnabled ? CheatBuildMode.Enabled : CheatBuildMode.Disabled,
                BuildTarget.StandaloneWindows64,
                NamedBuildTarget.Standalone,
                ScriptingImplementation.IL2CPP,
                projectRoot,
                buildRoot,
                Path.Combine(outputDirectory, "TestProduct.exe"),
                outputDirectory,
                outputIsFolder: false,
                deleteDebugFiles: true,
                debugBuild: false,
                exportAndroidProject: false,
                allowExternalOutput: false,
                cheatOverride: null,
                batchMode: false,
                applicationVersion: "1.2.3",
                identityOverride: BuildIdentityOverride.Empty,
                steps: Array.Empty<BuildStepInvocation>(),
                sourceCleanlinessPolicy: BuildSourceCleanlinessPolicy.RequireClean,
                purpose: BuildPurpose.Release);
        }

        private HybridCLRReleaseBaselineProviderEvidence CaptureObfuzEvidence(
            string secretMarker,
            string policyIdentity = null)
        {
            string obfuzSettingsPath = Path.Combine(
                projectRoot,
                "ProjectSettings",
                "Obfuz.asset");
            string encryptionVmPath = Path.Combine(
                projectRoot,
                "Assets",
                "Obfuz",
                "GeneratedEncryptionVirtualMachine.cs");
            string staticKeyPath = Path.Combine(
                projectRoot,
                "Assets",
                "Obfuz",
                "StaticKey.bytes");
            string dynamicKeyPath = Path.Combine(
                projectRoot,
                "Assets",
                "Obfuz",
                "DynamicKey.bytes");
            string methodBridgePath = Path.Combine(
                projectRoot,
                "Library",
                "HybridCLR",
                "MethodBridge.inc");
            string aotReferencesPath = Path.Combine(
                projectRoot,
                "Assets",
                "HybridCLR",
                "Generate",
                "AOTGenericReferences.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(obfuzSettingsPath));
            Directory.CreateDirectory(Path.GetDirectoryName(encryptionVmPath));
            Directory.CreateDirectory(Path.GetDirectoryName(methodBridgePath));
            Directory.CreateDirectory(Path.GetDirectoryName(aotReferencesPath));
            File.WriteAllText(
                obfuzSettingsPath,
                "secretSettings:\n  dynamicSecret: " + secretMarker,
                new UTF8Encoding(false));
            File.WriteAllText(
                encryptionVmPath,
                "// Encryption VM " + secretMarker,
                new UTF8Encoding(false));
            WritePaddedSecret(staticKeyPath, "static-" + secretMarker);
            WritePaddedSecret(dynamicKeyPath, "dynamic-" + secretMarker);
            File.WriteAllText(
                methodBridgePath,
                "// MethodBridge " + secretMarker,
                new UTF8Encoding(false));
            File.WriteAllText(
                aotReferencesPath,
                CreateAOTReferenceSource(),
                new UTF8Encoding(false));

            ObfuzBuildPolicy policy =
                ScriptableObject.CreateInstance<ObfuzBuildPolicy>();
            try
            {
                var input = new ObfuzReleaseBaselineEvidenceInput
                {
                    ProjectRoot = projectRoot,
                    Policy = policy,
                    PolicyIdentity = policyIdentity,
                    HotUpdateObfuscationEnabled = true,
                    ObfuzPackageVersion = "4.0.0",
                    ObfuzPackageAssemblyIdentity =
                        "com.code-philosophy.obfuz|4.0.0|test",
                    Obfuz4HybridCLRVersion = "4.0.0",
                    Obfuz4HybridCLRAssemblyIdentity =
                        "com.code-philosophy.obfuz4hybridclr|4.0.0|test",
                    ActiveAssemblyIds = new[] { "Game.HotUpdate" },
                    EncryptionVirtualMachinePath = encryptionVmPath,
                    StaticKeyPath = staticKeyPath,
                    DynamicKeyPath = dynamicKeyPath,
                    DynamicAssemblyIds = new[] { "Game.HotUpdate" },
                    MethodBridgePath = methodBridgePath,
                    AOTGenericReferencesPath = aotReferencesPath,
                    ObfuzSettingsPath = obfuzSettingsPath,
                    Target = "StandaloneWindows64",
                    ScriptingBackend = "IL2CPP",
                    BuildSettings = new ObfuzBuildSettingsSnapshot
                    {
                        BuildPipelineEnabled = true,
                        EnabledPasses = 0x100F03,
                        ConstEncryptionLevel = 1,
                        FieldEncryptionLevel = 1,
                        CallProxyMode = 0,
                        CallObfuscationLevel = 1,
                        ObfuscateMscorlibCalls = false,
                        ControlFlowMinimumInstructionCount = 3
                    }
                };
                return ObfuzReleaseBaselineEvidence.Capture(input);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(policy);
            }
        }

        private HybridCLRReleaseBaselineStore.Manifest ReadManifest(
            HybridCLRReleaseBaselineExpectation expectation)
        {
            return JsonUtility.FromJson<HybridCLRReleaseBaselineStore.Manifest>(
                File.ReadAllText(Path.Combine(
                    expectation.FinalDirectory,
                    HybridCLRReleaseBaselineStore.ManifestFileName)));
        }

        private static void WriteManifest(
            HybridCLRReleaseBaselineExpectation expectation,
            HybridCLRReleaseBaselineStore.Manifest manifest)
        {
            File.WriteAllText(
                Path.Combine(
                    expectation.FinalDirectory,
                    HybridCLRReleaseBaselineStore.ManifestFileName),
                HybridCLRReleaseBaselineStore.SerializeManifest(
                    manifest,
                    prettyPrint: true),
                new UTF8Encoding(false));
        }

        private static void WritePaddedSecret(string path, string value)
        {
            byte[] key = new byte[1024];
            byte[] marker = new UTF8Encoding(false).GetBytes(value);
            Assert.That(marker.Length, Is.LessThanOrEqualTo(key.Length));
            Array.Copy(marker, key, marker.Length);
            File.WriteAllBytes(path, key);
        }

        private static string CreateAOTReferenceSource()
        {
            return string.Join(
                "\n",
                new[]
                {
                    "using System.Collections.Generic;",
                    "public class AOTGenericReferences : UnityEngine.MonoBehaviour",
                    "{",
                    "    // {{ AOT assemblies",
                    "    public static readonly IReadOnlyList<string> PatchedAOTAssemblyList = new List<string>",
                    "    {",
                    "        \"mscorlib.dll\",",
                    "    };",
                    "    // }}",
                    "    // {{ AOT generic types",
                    "    // System.Collections.Generic.List<int>",
                    "    // }}",
                    "    public void RefMethods()",
                    "    {",
                    "        // System.Collections.Generic.List<int>.Add(int)",
                    "    }",
                    "}"
                });
        }

        private void WriteAOT(string fileName, string content)
        {
            File.WriteAllText(
                Path.Combine(aotSource, fileName),
                content,
                new UTF8Encoding(false));
        }

        private static string FindRuntimePackageAssemblyDefinitionPath()
        {
            string[] guids = AssetDatabase.FindAssets(
                "t:AssemblyDefinitionAsset",
                new[] { "Packages" });
            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                if (string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                string normalized = path.Replace('\\', '/');
                if (!normalized.StartsWith("Packages/", StringComparison.Ordinal)
                    || !normalized.EndsWith(
                        ".asmdef",
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    ResolvedHotUpdateAssembly resolved =
                        HotUpdateAssemblyResolver.ResolveAssetPath(normalized);
                    if (!resolved.IsEditorOnly && !resolved.IsTestAssembly)
                    {
                        return normalized;
                    }
                }
                catch (Exception)
                {
                    continue;
                }
            }

            return null;
        }

        private sealed class NullEventSink : IBuildEventSink
        {
            public void RunStarted(
                BuildExecutionContext context,
                System.Collections.Generic.IReadOnlyList<CompiledBuildStep> plan)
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
