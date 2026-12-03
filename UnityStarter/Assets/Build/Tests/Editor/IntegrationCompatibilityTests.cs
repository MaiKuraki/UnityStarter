using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Build.Pipeline.Editor.Tests
{
    [TestFixture]
    public sealed class IntegrationCompatibilityTests
    {
        private const string PackageName = PerformanceTestingCompatibility.PackageName;
        private string projectRoot;

        [SetUp]
        public void SetUp()
        {
            IntegrationQualificationCatalog.SetForTest(
                Qualified("2022.3"),
                Qualified("6000.0"),
                Qualified("6000.3"));
            projectRoot = Path.Combine(
                Path.GetTempPath(),
                "BuildFoundation",
                nameof(IntegrationCompatibilityTests),
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(projectRoot);
        }

        [TearDown]
        public void TearDown()
        {
            IntegrationQualificationCatalog.Reset();
            if (!string.IsNullOrEmpty(projectRoot) && Directory.Exists(projectRoot))
            {
                Directory.Delete(projectRoot, recursive: true);
            }
        }

        [TestCase("2022.3.10f1", "2022.3")]
        [TestCase("6000.0.23f1", "6000.0")]
        [TestCase("6000.3.4f1", "6000.3")]
        [TestCase("6000.7.0b1", "6000.7")]
        public void Range_ParsesUnityStream(string unityVersion, string expected)
        {
            Assert.That(
                IntegrationCompatibilityRange.ParseUnityStream(unityVersion),
                Is.EqualTo(expected));
        }

        [TestCase("3.5.0", true)]
        [TestCase("3.5.99-preview.1", true)]
        [TestCase("3.6.0", false)]
        [TestCase("3.4.9", false)]
        public void Range_IsHalfOpen(string version, bool expected)
        {
            Assert.That(
                IntegrationCompatibilityRange.IsInRange(version, "3.5.0", "3.6.0"),
                Is.EqualTo(expected));
        }

        [TestCase("2022.3.10f1", "3.5.0", IntegrationCompatibilityPolicy.Active, "pt-editorprefs-resources")]
        [TestCase("6000.0.23f1", "3.5.0", IntegrationCompatibilityPolicy.Active, "pt-editorprefs-resources")]
        [TestCase("6000.3.4f1", "3.5.0", IntegrationCompatibilityPolicy.Active, "pt-editorprefs-resources")]
        [TestCase("6000.2.1f1", "3.5.0", IntegrationCompatibilityPolicy.Blocked, "pt-editorprefs-resources")]
        [TestCase("6000.0.23f1", "3.6.0", IntegrationCompatibilityPolicy.Inert, "pt-sessionstate-cleanup")]
        [TestCase("6000.3.4f1", "3.7.0", IntegrationCompatibilityPolicy.Inert, "pt-sessionstate-cleanup")]
        [TestCase("6000.6.1f1", "6.6.0", IntegrationCompatibilityPolicy.Inert, "pt-core-package")]
        [TestCase("6000.7.0b1", "6.7.0", IntegrationCompatibilityPolicy.Inert, "pt-core-package")]
        [TestCase("6000.7.0b1", "3.5.0", IntegrationCompatibilityPolicy.Blocked, "pt-editorprefs-resources")]
        [TestCase("2022.3.10f1", "3.4.9", IntegrationCompatibilityPolicy.Passive, "pt-unaudited")]
        [TestCase("6000.3.4f1", "9.9.9", IntegrationCompatibilityPolicy.Passive, "unaudited")]
        public void Matrix_ResolvesPoliciesForUnityStreams(
            string unityVersion,
            string packageVersion,
            IntegrationCompatibilityPolicy expectedPolicy,
            string expectedContractId)
        {
            IntegrationCompatibilityDecision decision = Resolve(unityVersion, packageVersion);

            Assert.That(decision.Policy, Is.EqualTo(expectedPolicy));
            Assert.That(decision.ContractId, Is.EqualTo(expectedContractId));
            Assert.That(decision.AllowsStateMutation, Is.EqualTo(
                expectedPolicy == IntegrationCompatibilityPolicy.Active));
            Assert.That(decision.BlocksBuild, Is.EqualTo(
                expectedPolicy == IntegrationCompatibilityPolicy.Blocked));
            Assert.That(decision.Fingerprint, Has.Length.EqualTo(64));
        }

        [Test]
        public void Matrix_MissingPackage_IsInert()
        {
            BuildEnvironmentSnapshot environment = BuildEnvironmentSnapshot.Create(
                "6000.0.23f1", "Win64");
            IntegrationCompatibilityDecision decision =
                IntegrationCompatibilityRegistry.Resolve(
                    new PerformanceTestingIntegrationContract(),
                    environment);

            Assert.That(decision.Policy, Is.EqualTo(IntegrationCompatibilityPolicy.Inert));
            Assert.That(decision.ContractId, Is.EqualTo("pt-absent"));
            Assert.That(decision.Evidence.PackageRegistered, Is.False);
        }

        [Test]
        public void Matrix_ActiveRuleWithoutQualification_BlocksBuild()
        {
            BuildEnvironmentSnapshot environment = BuildEnvironmentSnapshot.Create(
                "6000.2.1f1",
                "Win64",
                new InstalledPackageSnapshot(PackageName, "3.5.0", "Registry"));
            IntegrationCompatibilityDecision decision =
                IntegrationCompatibilityRegistry.Resolve(
                    new PerformanceTestingIntegrationContract(),
                    environment);

            Assert.That(decision.Policy, Is.EqualTo(IntegrationCompatibilityPolicy.Blocked));
            Assert.That(decision.BlocksBuild, Is.True);
            Assert.That(decision.AllowsStateMutation, Is.False);
            Assert.That(decision.Reason, Does.Contain("known to mutate project state"));
        }

        [Test]
        public void Matrix_InteractiveWithoutQualification_UsesPassive()
        {
            IntegrationQualificationCatalog.SetForTest();
            BuildEnvironmentSnapshot environment = BuildEnvironmentSnapshot.Create(
                "2022.3.10f1",
                "Win64",
                batchMode: false,
                new InstalledPackageSnapshot(PackageName, "3.5.0", "Registry"));

            IntegrationCompatibilityDecision decision =
                IntegrationCompatibilityRegistry.Resolve(
                    new PerformanceTestingIntegrationContract(),
                    environment);

            Assert.That(decision.Policy, Is.EqualTo(IntegrationCompatibilityPolicy.Passive));
            Assert.That(decision.BlocksBuild, Is.False);
            Assert.That(decision.AllowsStateMutation, Is.False);
            Assert.That(decision.Reason, Does.Contain("Interactive Editor builds use Passive"));
        }

        [Test]
        public void Matrix_AllowPassive_ContinuesWithoutQualificationInBatch()
        {
            IntegrationQualificationCatalog.SetForTest();
            BuildEnvironmentSnapshot environment = BuildEnvironmentSnapshot.Create(
                "2022.3.10f1",
                "Win64",
                true,
                IntegrationQualificationPolicy.AllowPassive,
                new InstalledPackageSnapshot(PackageName, "3.5.0", "Registry"));

            IntegrationCompatibilityDecision decision =
                IntegrationCompatibilityRegistry.Resolve(
                    new PerformanceTestingIntegrationContract(),
                    environment);

            Assert.That(decision.Policy, Is.EqualTo(IntegrationCompatibilityPolicy.Passive));
            Assert.That(decision.BlocksBuild, Is.False);
            Assert.That(decision.AllowsStateMutation, Is.False);
        }

        [Test]
        public void Matrix_RequireQualifiedAlways_BlocksInteractiveWithoutQualification()
        {
            IntegrationQualificationCatalog.SetForTest();
            BuildEnvironmentSnapshot environment = BuildEnvironmentSnapshot.Create(
                "2022.3.10f1",
                "Win64",
                false,
                IntegrationQualificationPolicy.RequireQualifiedAlways,
                new InstalledPackageSnapshot(PackageName, "3.5.0", "Registry"));

            IntegrationCompatibilityDecision decision =
                IntegrationCompatibilityRegistry.Resolve(
                    new PerformanceTestingIntegrationContract(),
                    environment);

            Assert.That(decision.Policy, Is.EqualTo(IntegrationCompatibilityPolicy.Blocked));
            Assert.That(decision.BlocksBuild, Is.True);
            Assert.That(decision.AllowsStateMutation, Is.False);
        }

        [Test]
        public void QualificationPath_WithAgentOverride_UsesExternalFile()
        {
            string agentPath = Path.Combine(
                projectRoot,
                "agent-config",
                "qualification.json");

            Assert.That(
                IntegrationQualificationCatalog.ResolveCatalogPath(projectRoot, agentPath),
                Is.EqualTo(Path.GetFullPath(agentPath)));
        }

        [Test]
        public void QualificationPath_ReadsAgentEnvironmentVariable()
        {
            string agentPath = Path.Combine(
                projectRoot,
                "agent-config",
                "qualification.json");
            string previous = Environment.GetEnvironmentVariable(
                IntegrationQualificationCatalog.AgentPathEnvironmentVariable);
            try
            {
                Environment.SetEnvironmentVariable(
                    IntegrationQualificationCatalog.AgentPathEnvironmentVariable,
                    agentPath);

                Assert.That(
                    IntegrationQualificationCatalog.ResolveCatalogPath(projectRoot),
                    Is.EqualTo(Path.GetFullPath(agentPath)));
            }
            finally
            {
                Environment.SetEnvironmentVariable(
                    IntegrationQualificationCatalog.AgentPathEnvironmentVariable,
                    previous);
            }
        }

        [Test]
        public void AgentCatalog_WithValidFile_EnablesActiveDecision()
        {
            string catalogPath = Path.Combine(
                projectRoot,
                "agent-config",
                "qualification.json");
            Directory.CreateDirectory(Path.GetDirectoryName(catalogPath));
            File.WriteAllText(
                catalogPath,
                @"{
    ""documentType"": ""integration-compatibility-qualification"",
    ""schemaVersion"": 1,
    ""entries"": [
        {
            ""contractId"": ""pt-editorprefs-resources"",
            ""unityStream"": ""2022.3"",
            ""packageRelease"": ""3.5.0"",
            ""evidenceSha256"": ""aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa""
        }
    ]
}");
            string previous = Environment.GetEnvironmentVariable(
                IntegrationQualificationCatalog.AgentPathEnvironmentVariable);
            try
            {
                Environment.SetEnvironmentVariable(
                    IntegrationQualificationCatalog.AgentPathEnvironmentVariable,
                    catalogPath);
                IntegrationQualificationCatalog.Reset();

                IntegrationCompatibilityDecision decision =
                    Resolve("2022.3.10f1", "3.5.0");

                Assert.That(decision.Policy, Is.EqualTo(IntegrationCompatibilityPolicy.Active));
                Assert.That(decision.AllowsStateMutation, Is.True);
            }
            finally
            {
                Environment.SetEnvironmentVariable(
                    IntegrationQualificationCatalog.AgentPathEnvironmentVariable,
                    previous);
                IntegrationQualificationCatalog.Reset();
            }
        }

        [Test]
        public void QualificationPath_WithRelativeAgentOverride_IsRejected()
        {
            Assert.That(
                () => IntegrationQualificationCatalog.ResolveCatalogPath(
                    projectRoot,
                    Path.Combine("agent-config", "qualification.json")),
                Throws.InstanceOf<InvalidOperationException>());
        }

        [Test]
        public void QualificationPath_WithoutAgentOverride_UsesIgnoredWorkspaceFallback()
        {
            string expected = Path.GetFullPath(Path.Combine(
                projectRoot,
                ".buildpipeline",
                "compatibility",
                "qualification.json"));

            Assert.That(
                IntegrationQualificationCatalog.ResolveCatalogPath(projectRoot, null),
                Is.EqualTo(expected));
        }

        [Test]
        public void Probe_RecordsBuiltInPackageSource()
        {
            IntegrationCompatibilityDecision decision = Resolve(
                "6000.7.0b1", "6.7.0", "BuiltIn");

            Assert.That(
                decision.Evidence.Capabilities,
                Does.Contain("package.source.builtin"));
            Assert.That(decision.Evidence.PackageSource, Is.EqualTo("BuiltIn"));
        }

        [Test]
        public void Fingerprint_IsStableAndChangesWithToolchain()
        {
            IntegrationCompatibilityDecision first = Resolve("6000.0.23f1", "3.5.0");
            IntegrationCompatibilityDecision same = Resolve("6000.0.23f1", "3.5.0");
            IntegrationCompatibilityDecision upgraded = Resolve("6000.3.4f1", "3.6.0");

            Assert.That(first.Fingerprint, Is.EqualTo(same.Fingerprint));
            Assert.That(first.Fingerprint, Is.Not.EqualTo(upgraded.Fingerprint));
        }

        [Test]
        public void Registry_ResolveAll_DiscoversRegisteredProbe()
        {
            BuildEnvironmentSnapshot environment = BuildEnvironmentSnapshot.Create(
                "6000.0.23f1",
                "Win64",
                new InstalledPackageSnapshot(PackageName, "3.5.0", "Registry"));

            Assert.That(
                IntegrationCompatibilityRegistry.ResolveAll(environment)
                    .Any(candidate => candidate.ProbeId
                        == PerformanceTestingCompatibility.ProbeId),
                Is.True);
        }

        [Test]
        public void EvidenceStore_RoundTripsDecisions()
        {
            var decisions = new[]
            {
                Resolve("6000.0.23f1", "3.5.0"),
                Resolve("6000.7.0b1", "6.7.0")
            };

            string relativePath = IntegrationCompatibilityEvidenceStore.Write(
                projectRoot, decisions);
            Assert.That(
                File.Exists(Path.Combine(projectRoot, relativePath.Replace('/', Path.DirectorySeparatorChar))),
                Is.True);

            IntegrationCompatibilityEvidenceDocument document =
                IntegrationCompatibilityEvidenceStore.Read(projectRoot);
            Assert.That(document.decisions, Has.Length.EqualTo(2));
            Assert.That(document.schemaVersion, Is.EqualTo(1));
            Assert.That(
                document.decisions[0].policy,
                Is.EqualTo(IntegrationCompatibilityPolicy.Active.ToString()));
            Assert.That(document.decisions[0].allowsStateMutation, Is.True);
            Assert.That(
                document.decisions[1].policy,
                Is.EqualTo(IntegrationCompatibilityPolicy.Inert.ToString()));
            Assert.That(document.decisions[1].allowsStateMutation, Is.False);
            IntegrationCompatibilityEvidenceStore.Validate(document);
        }

        [Test]
        public void EvidenceStore_RejectsTamperedPayload()
        {
            IntegrationCompatibilityEvidenceStore.Write(
                projectRoot,
                new[] { Resolve("6000.0.23f1", "3.5.0") });
            IntegrationCompatibilityEvidenceDocument document =
                IntegrationCompatibilityEvidenceStore.Read(projectRoot);
            document.decisions[0].policy =
                IntegrationCompatibilityPolicy.Blocked.ToString();

            Assert.That(
                () => IntegrationCompatibilityEvidenceStore.Validate(document),
                Throws.InstanceOf<InvalidDataException>());
        }

        [Test]
        public void EvidenceStore_RejectsMutationClaimWithoutActivePolicy()
        {
            IntegrationCompatibilityEvidenceStore.Write(
                projectRoot,
                new[] { Resolve("6000.7.0b1", "6.7.0") });
            IntegrationCompatibilityEvidenceDocument document =
                IntegrationCompatibilityEvidenceStore.Read(projectRoot);
            document.decisions[0].allowsStateMutation = true;
            Assert.That(
                () => IntegrationCompatibilityEvidenceStore.Validate(document),
                Throws.InstanceOf<InvalidDataException>());
        }

        [Test]
        public void Registry_CreateBlockedDecision_FailsClosed()
        {
            IntegrationCompatibilityDecision decision =
                IntegrationCompatibilityRegistry.CreateBlockedDecision(
                    PerformanceTestingCompatibility.ProbeId,
                    "Probe catalog unavailable.");

            Assert.That(decision.Policy, Is.EqualTo(IntegrationCompatibilityPolicy.Blocked));
            Assert.That(decision.BlocksBuild, Is.True);
            Assert.That(decision.AllowsStateMutation, Is.False);
            Assert.That(decision.Reason, Does.Contain("Probe catalog unavailable"));
        }

        [Test]
        public void EvidenceStore_AbsentDocument_IsNull()
        {
            Assert.That(
                IntegrationCompatibilityEvidenceStore.Read(projectRoot),
                Is.Null);
        }

        [Test]
        public void GuardedTransaction_RefusesInertDecision()
        {
            IntegrationCompatibilityDecision inert = Resolve("6000.7.0b1", "6.7.0");

            Assert.That(
                () => PerformanceTestingBuildAssetTransaction.Begin(
                    projectRoot,
                    inert,
                    new FakePreferenceStore(),
                    refreshAssets: false),
                Throws.InstanceOf<InvalidOperationException>());
            Assert.That(
                Directory.Exists(Path.Combine(projectRoot, "Assets")),
                Is.False);
        }

        private static IntegrationQualificationEntry Qualified(string unityStream)
        {
            return new IntegrationQualificationEntry
            {
                contractId = "pt-editorprefs-resources",
                unityStream = unityStream,
                packageRelease = "3.5.0",
                evidenceSha256 = new string('a', 64)
            };
        }

        private static IntegrationCompatibilityDecision Resolve(
            string unityVersion,
            string packageVersion,
            string source = "Registry")
        {
            BuildEnvironmentSnapshot environment = BuildEnvironmentSnapshot.Create(
                unityVersion,
                "Win64",
                new InstalledPackageSnapshot(PackageName, packageVersion, source));
            return IntegrationCompatibilityRegistry.Resolve(
                new PerformanceTestingIntegrationContract(),
                environment);
        }

        private sealed class FakePreferenceStore : IPerformanceTestingPreferenceStore
        {
            public bool HasKey(string key) => false;
            public bool GetBool(string key) => false;
            public void SetBool(string key, bool value) { }
            public void DeleteKey(string key) { }
        }
    }
}
