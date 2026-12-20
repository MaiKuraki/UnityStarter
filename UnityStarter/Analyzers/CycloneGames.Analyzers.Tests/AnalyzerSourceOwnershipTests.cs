using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

namespace CycloneGames.Analyzers.Tests
{
    [TestFixture]
    public sealed class AnalyzerSourceOwnershipTests
    {
        private const string Source = """
            namespace UnityEngine
            {
                public sealed class GameObject
                {
                    public static GameObject Find(string name) => null;
                }
            }

            public static class Consumer
            {
                public static UnityEngine.GameObject FindTarget()
                    => UnityEngine.GameObject.Find("Target");
            }
            """;

        private string _fixtureRoot = null!;
        private string _projectRoot = null!;
        private string _reverseDnsAncestorProjectRoot = null!;

        [OneTimeSetUp]
        public void CreatePhysicalUnityProjectMarkers()
        {
            _fixtureRoot = Path.Combine(
                Path.GetTempPath(),
                "CycloneGamesAnalyzerSourceScope-" + Guid.NewGuid().ToString("N"));
            _projectRoot = Path.Combine(_fixtureRoot, "StandardProject");
            _reverseDnsAncestorProjectRoot = Path.Combine(
                _fixtureRoot,
                "Packages",
                "com.company.product",
                "repository",
                "UnityProject");

            CreateUnityProjectMarker(_projectRoot);
            CreateUnityProjectMarker(_reverseDnsAncestorProjectRoot);
            CreatePackage(_projectRoot, "Packages/EmbeddedFixturePackage", "com.cyclone-games.fixture.package");
            CreatePackage(_projectRoot, "Packages/com.vendor.package", "com.vendor.package");
            CreatePackage(_projectRoot, "Packages/CycloneGames.Fake", "com.vendor.fake");
            CreatePackage(_projectRoot, "Assets/GovernedAssetPackage", "com.cyclone-games.asset-package");
            CreatePackage(_projectRoot, "Assets/VendorPackages/VendorAssetPackage", "com.vendor.asset");
            CreatePackage(_reverseDnsAncestorProjectRoot, "Packages/NestedCyclonePackage", "com.cyclone-games.nested");
            CreatePackage(
                _projectRoot,
                "Library/PackageCache/com.cyclone-games.fixture.package@1.0.0",
                "com.cyclone-games.fixture.package");
        }

        [OneTimeTearDown]
        public void DeletePhysicalUnityProjectMarkers()
        {
            if (!string.IsNullOrEmpty(_fixtureRoot) && Directory.Exists(_fixtureRoot))
            {
                Directory.Delete(_fixtureRoot, recursive: true);
            }
        }

        [TestCase("Library/PackageCache/com.unity.test-framework/Runtime/Consumer.cs")]
        [TestCase("Packages/com.vendor.package/Runtime/Consumer.cs")]
        [TestCase("Library/PackageCache/com.vendor/Assets/Consumer.cs")]
        [TestCase("Library/PackageCache/com.cyclone-games.fixture.package@1.0.0/Runtime/Consumer.cs")]
        [TestCase("Packages/com.vendor/Assets/Consumer.cs")]
        [TestCase("Assets/VendorPackages/VendorAssetPackage/Runtime/Consumer.cs")]
        [TestCase("Temp/Generated/Consumer.g.cs")]
        [TestCase("External/Runtime/Consumer.cs")]
        public async Task DoesNotReportDiagnosticsForExternalSource(string pathBelowFixture)
        {
            string sourcePath = Path.Combine(
                _projectRoot,
                pathBelowFixture.Replace('/', Path.DirectorySeparatorChar));

            ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(sourcePath);

            Assert.That(diagnostics, Is.Empty);
        }

        [Test]
        public async Task DoesNotTrustAnAssetsDirectoryWithoutARegularProjectMarker()
        {
            string sourcePath = Path.Combine(
                _fixtureRoot,
                "NotAUnityProject",
                "Assets",
                "Build",
                "Runtime",
                "Consumer.cs");

            ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(sourcePath);

            Assert.That(diagnostics, Is.Empty);
        }

        [Test]
        public async Task DoesNotTrustADirectoryAtTheProjectVersionMarkerPath()
        {
            string invalidRoot = Path.Combine(_fixtureRoot, "DirectoryMarkerProject");
            Directory.CreateDirectory(Path.Combine(
                invalidRoot,
                "ProjectSettings",
                "ProjectVersion.txt"));
            string sourcePath = Path.Combine(
                invalidRoot,
                "Assets",
                "Build",
                "Runtime",
                "Consumer.cs");

            ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(sourcePath);

            Assert.That(diagnostics, Is.Empty);
        }

        [TestCase("Assets/Game/Runtime/Consumer.cs")]
        [TestCase("Assets/Build/Runtime/Consumer.cs")]
        [TestCase("Assets/ThirdParty/Vendor/Runtime/Consumer.cs")]
        [TestCase("Assets/GovernedAssetPackage/Runtime/Consumer.cs")]
        [TestCase("Packages/EmbeddedFixturePackage/Runtime/Consumer.cs")]
        public async Task ReportsDiagnosticsForVerifiedRepositorySource(string projectRelativePath)
        {
            string sourcePath = Path.Combine(
                _projectRoot,
                projectRelativePath.Replace('/', Path.DirectorySeparatorChar));

            ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(sourcePath);

            Assert.That(diagnostics.Select(diagnostic => diagnostic.Id),
                Is.EqualTo(new[] { DiagnosticIds.GameObjectFind }));
        }

        [TestCase("Packages/com.vendor.package/Runtime/Consumer.cs")]
        [TestCase("Packages/CycloneGames.Fake/Runtime/Consumer.cs")]
        [TestCase("Assets/VendorPackages/VendorAssetPackage/Runtime/Consumer.cs")]
        public async Task DoesNotReportDiagnosticsForNonCycloneGamesPackages(
            string projectRelativePath)
        {
            string sourcePath = Path.Combine(
                _projectRoot,
                projectRelativePath.Replace('/', Path.DirectorySeparatorChar));

            ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(sourcePath);

            Assert.That(diagnostics, Is.Empty);
        }

        [Test]
        public async Task ReportsForAnEmbeddedCycloneGamesPackageBelowAReverseDnsAncestor()
        {
            string sourcePath = Path.Combine(
                _reverseDnsAncestorProjectRoot,
                "Packages",
                "NestedCyclonePackage",
                "Runtime",
                "Consumer.cs");

            ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(sourcePath);

            Assert.That(diagnostics.Select(diagnostic => diagnostic.Id),
                Is.EqualTo(new[] { DiagnosticIds.GameObjectFind }));
        }

        [TestCase("Packages/EmbeddedFixturePackage/Runtime/Consumer.cs", true)]
        [TestCase("Packages/com.vendor.package/Runtime/Consumer.cs", false)]
        [TestCase("Packages/CycloneGames.Fake/Runtime/Consumer.cs", false)]
        [TestCase("Assets/GovernedAssetPackage/Runtime/Consumer.cs", true)]
        [TestCase("Assets/VendorPackages/VendorAssetPackage/Runtime/Consumer.cs", false)]
        public void ClassifiesSourceByPackageIdentity(
            string projectRelativePath,
            bool expected)
        {
            string sourcePath = Path.Combine(
                _projectRoot,
                projectRelativePath.Replace('/', Path.DirectorySeparatorChar));
            SyntaxTree tree = CSharpSyntaxTree.ParseText(
                Source,
                new CSharpParseOptions(LanguageVersion.CSharp9),
                sourcePath);

            Assert.That(AnalyzerSourceScope.IsRepositoryOwned(tree), Is.EqualTo(expected));
        }

        [Test]
        public async Task ReportsForARealProjectBelowAReverseDnsPackagesAncestor()
        {
            string sourcePath = Path.Combine(
                _reverseDnsAncestorProjectRoot,
                "Assets",
                "Build",
                "Runtime",
                "Consumer.cs");

            ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(sourcePath);

            Assert.That(diagnostics.Select(diagnostic => diagnostic.Id),
                Is.EqualTo(new[] { DiagnosticIds.GameObjectFind }));
        }

        [TestCase("Assets/Game/Editor/Windows/Consumer.cs")]
        [TestCase("Assets/Game/Tests/Editor/Consumer.cs")]
        [TestCase("Assets/Game/Samples/Demo/Runtime/Consumer.cs")]
        [TestCase("Assets/Game/Sample/Demo/Runtime/Consumer.cs")]
        public async Task DoesNotReportSceneScanDiagnosticsForEditorTestAndSampleFolders(
            string pathBelowFixture)
        {
            string sourcePath = Path.Combine(
                _projectRoot,
                pathBelowFixture.Replace('/', Path.DirectorySeparatorChar));

            ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(sourcePath);

            Assert.That(diagnostics, Is.Empty);
        }

        [TestCase("/repo/Assets/Feature/Editor/Windows/Consumer.cs", true)]
        [TestCase("/repo/Assets/Feature/Tests/Editor/Consumer.cs", true)]
        [TestCase("/repo/Assets/Feature/Samples/Demo/Consumer.cs", true)]
        [TestCase("/repo/Assets/Feature/Sample/Demo/Consumer.cs", true)]
        [TestCase("/repo/Assets/Feature/Runtime/Consumer.cs", false)]
        [TestCase("/repo/Assets/Feature/Editorial/Consumer.cs", false)]
        [TestCase("/repo/Assets/Feature/Runtime/EditorToolkit.cs", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void ClassifiesEditorTestAndSampleLayoutFoldersAsNonProductionRuntime(
            string? sourcePath,
            bool expected)
        {
            Assert.That(
                AnalyzerSourceScope.IsNonProductionRuntimePath(sourcePath),
                Is.EqualTo(expected));
        }

        [TestCase("Assets/Build/Runtime/Consumer.cs", true)]
        [TestCase("Assets/ThirdParty/Vendor/Runtime/Consumer.cs", true)]
        [TestCase("Assets/GovernedAssetPackage/Runtime/Consumer.cs", true)]
        [TestCase("Assets/VendorPackages/VendorAssetPackage/Runtime/Consumer.cs", false)]
        [TestCase("Packages/EmbeddedFixturePackage/Runtime/Consumer.cs", true)]
        [TestCase("Packages/com.vendor.package/Runtime/Consumer.cs", false)]
        [TestCase("Packages/CycloneGames.Fake/Runtime/Consumer.cs", false)]
        [TestCase("Packages/com.vendor/Assets/Consumer.cs", false)]
        [TestCase("Library/PackageCache/com.vendor/Assets/Consumer.cs", false)]
        [TestCase("Temp/Generated/Consumer.g.cs", false)]
        [TestCase("Consumer.cs", false)]
        [TestCase("./Assets/Build/Consumer.cs", false)]
        [TestCase("Assets/../Packages/com.vendor/Consumer.cs", false)]
        public void AppliesExplicitFailClosedRelativePathPolicy(
            string sourcePath,
            bool expected)
        {
            Assert.That(
                AnalyzerSourceScope.IsRepositoryOwned(sourcePath, _projectRoot),
                Is.EqualTo(expected));
        }

        [Test]
        public void FrameworkSourceIdentificationUsesPackageIdentity()
        {
            Assert.That(
                AnalyzerSourceScope.IsCycloneGamesFrameworkSource(
                    Path.Combine(_projectRoot, "Packages", "EmbeddedFixturePackage", "Runtime", "Consumer.cs")),
                Is.True);
            Assert.That(
                AnalyzerSourceScope.IsCycloneGamesFrameworkSource(
                    Path.Combine(_projectRoot, "Packages", "com.vendor.package", "Runtime", "Consumer.cs")),
                Is.False);
            Assert.That(
                AnalyzerSourceScope.IsCycloneGamesFrameworkSource(
                    Path.Combine(_projectRoot, "Assets", "GovernedAssetPackage", "Runtime", "Consumer.cs")),
                Is.True);
            Assert.That(
                AnalyzerSourceScope.IsCycloneGamesFrameworkSource(
                    Path.Combine(_projectRoot, "Assets", "VendorPackages", "VendorAssetPackage", "Runtime", "Consumer.cs")),
                Is.False);
        }

        [Test]
        public void RejectsRelativeSourceWhenTheBaseDirectoryIsNotAVerifiedUnityRoot()
        {
            Assert.That(
                AnalyzerSourceScope.IsRepositoryOwned(
                    "Assets/Build/Runtime/Consumer.cs",
                    Path.Combine(_fixtureRoot, "NotAUnityProject")),
                Is.False);
        }

        [TestCase("Assets/Build/Consumer.cs", true)]
        [TestCase("Packages/EmbeddedFixturePackage/Runtime/Consumer.cs", true)]
        [TestCase("./Assets/Build/Consumer.cs", false)]
        [TestCase("Assets/../Packages/Consumer.cs", false)]
        [TestCase("Assets/Build/Consumer.cs/", false)]
        [TestCase("Consumer.cs", false)]
        [TestCase("", false)]
        public void ValidatesCanonicalRelativeSourcePaths(
            string sourcePath,
            bool expected)
        {
            Assert.That(
                AnalyzerSourceScope.IsCanonicalRelativeSourcePath(sourcePath),
                Is.EqualTo(expected));
        }

        [Test]
        public void KeepsOnlyTheEmptyRoslynTestPathInScope()
        {
            Assert.That(AnalyzerSourceScope.IsRepositoryOwned(string.Empty), Is.True);
            Assert.That(AnalyzerSourceScope.IsRepositoryOwned((string?)null), Is.True);
        }

        [TestCase("Assets/Build/Runtime/Consumer.cs", true)]
        [TestCase("Packages/EmbeddedFixturePackage/Runtime/Consumer.cs", true)]
        [TestCase("Packages/com.vendor.package/Runtime/Consumer.cs", false)]
        public void ReturnsStableOwnershipForTheSameTreeDuringConcurrentAccess(
            string sourcePath,
            bool expected)
        {
            sourcePath = Path.Combine(
                _projectRoot,
                sourcePath.Replace('/', Path.DirectorySeparatorChar));

            SyntaxTree tree = CSharpSyntaxTree.ParseText(
                Source,
                new CSharpParseOptions(LanguageVersion.CSharp9),
                sourcePath);
            var results = new bool[256];

            Parallel.For(
                0,
                results.Length,
                index => results[index] = AnalyzerSourceScope.IsRepositoryOwned(tree));

            Assert.That(results, Is.All.EqualTo(expected));
        }

        private static void CreateUnityProjectMarker(string projectRoot)
        {
            string projectSettings = Path.Combine(projectRoot, "ProjectSettings");
            Directory.CreateDirectory(projectSettings);
            File.WriteAllText(
                Path.Combine(projectSettings, "ProjectVersion.txt"),
                "m_EditorVersion: 2022.3.62f3\n");
        }

        private static void CreatePackage(
            string projectRoot,
            string packageFolderRelative,
            string packageName)
        {
            string packageRoot = Path.Combine(
                projectRoot,
                packageFolderRelative.Replace(
                    Path.AltDirectorySeparatorChar,
                    Path.DirectorySeparatorChar));
            if (!Path.IsPathRooted(packageRoot))
            {
                packageRoot = Path.Combine(projectRoot, packageRoot);
            }

            Directory.CreateDirectory(packageRoot);
            File.WriteAllText(
                Path.Combine(packageRoot, "package.json"),
                "{ \"name\": \"" + packageName + "\", \"version\": \"1.0.0\" }\n");
        }

        private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string sourcePath)
        {
            SyntaxTree tree = CSharpSyntaxTree.ParseText(
                Source,
                new CSharpParseOptions(LanguageVersion.CSharp9),
                sourcePath);
            var compilation = CSharpCompilation.Create(
                "Repository.SourceOwnership",
                new[] { tree },
                LoadPlatformReferences(),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            return await compilation
                .WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(
                    new ForbiddenUnityApiAnalyzer()))
                .GetAnalyzerDiagnosticsAsync();
        }

        private static ImmutableArray<MetadataReference> LoadPlatformReferences()
        {
            string? trustedAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
            if (string.IsNullOrEmpty(trustedAssemblies))
            {
                throw new InvalidOperationException("Trusted platform assemblies are unavailable.");
            }

            return trustedAssemblies
                .Split(Path.PathSeparator)
                .Select(path => MetadataReference.CreateFromFile(path))
                .ToImmutableArray<MetadataReference>();
        }
    }
}
