using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class HotUpdateAssemblyResolverTests
    {
        private const string RuntimeAssetPath =
            "Assets/Build/Runtime/Data/Build.Data.asmdef";
        private const string SecondaryRuntimeAssetPath =
            "Assets/Build/Runtime/Integrations/Obfuz/Build.Pipeline.Integrations.Obfuz.Runtime.asmdef";
        private const string EditorAssemblyPath =
            "Assets/Build/Editor/BuildPipeline/Build.Pipeline.Editor.asmdef";
        private const string TestAssemblyPath =
            "Assets/Build/Tests/Editor/Build.Pipeline.Tests.Editor.asmdef";

        private readonly List<ScriptableObject> ownedAssets =
            new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            for (int index = 0; index < ownedAssets.Count; index++)
            {
                UnityEngine.Object.DestroyImmediate(ownedAssets[index]);
            }

            ownedAssets.Clear();
        }

        [Test]
        public void ResolveAssetPath_AssetsRuntimeAsmdef_ReturnsMetadata()
        {
            ResolvedHotUpdateAssembly assembly =
                HotUpdateAssemblyResolver.ResolveAssetPath(RuntimeAssetPath);

            Assert.That(assembly.Name, Is.EqualTo("Build.Data"));
            Assert.That(assembly.AssetPath, Is.EqualTo(RuntimeAssetPath));
            Assert.That(assembly.IsPackageAssembly, Is.False);
            Assert.That(assembly.IsEditorOnly, Is.False);
            Assert.That(assembly.IsTestAssembly, Is.False);
            Assert.That(assembly.Definition, Is.Not.Null);
        }

        [Test]
        public void ResolveAssetPath_NormalizesBackslashPath()
        {
            ResolvedHotUpdateAssembly assembly =
                HotUpdateAssemblyResolver.ResolveAssetPath(
                    RuntimeAssetPath.Replace('/', '\\'));

            Assert.That(assembly.AssetPath, Is.EqualTo(RuntimeAssetPath));
        }

        [Test]
        public void ResolveAssetPath_EditorOnlyAsmdef_FlagsEditorOnly()
        {
            ResolvedHotUpdateAssembly assembly =
                HotUpdateAssemblyResolver.ResolveAssetPath(EditorAssemblyPath);

            Assert.That(assembly.IsEditorOnly, Is.True);
        }

        [Test]
        public void ResolveAssetPath_TestAsmdef_FlagsTestAssembly()
        {
            ResolvedHotUpdateAssembly assembly =
                HotUpdateAssemblyResolver.ResolveAssetPath(TestAssemblyPath);

            Assert.That(assembly.IsTestAssembly, Is.True);
        }

        [TestCase("Library/Foo.asmdef")]
        [TestCase("Assets/Build/Runtime/Data/Build.Data.txt")]
        [TestCase("../Build.Data.asmdef")]
        public void ResolveAssetPath_InvalidPath_FailsClosed(string assetPath)
        {
            Assert.Throws<InvalidOperationException>(() =>
                HotUpdateAssemblyResolver.ResolveAssetPath(assetPath));
        }

        [Test]
        public void ResolveAssetPath_EmptyPath_IsRejected()
        {
            Assert.Throws<ArgumentException>(() =>
                HotUpdateAssemblyResolver.ResolveAssetPath(string.Empty));
        }

        [Test]
        public void ResolveAssetPath_PackageAsmdef_ResolvesFromPackages()
        {
            string packagePath = FindRuntimePackageAssemblyDefinitionPath();
            if (packagePath == null)
            {
                Assert.Ignore(
                    "No runtime package assembly definition is installed.");
            }

            ResolvedHotUpdateAssembly assembly =
                HotUpdateAssemblyResolver.ResolveAssetPath(packagePath);

            Assert.That(assembly.AssetPath, Does.StartWith("Packages/"));
            Assert.That(assembly.IsPackageAssembly, Is.True);
            Assert.That(assembly.Name, Is.Not.Empty);
        }

        [Test]
        public void ResolveReference_PackageAsmdefMissingGuid_IsSkipped()
        {
            MethodInfo resolveReference = ResolveReferenceMethod();

            object result = resolveReference.Invoke(
                null,
                new object[]
                {
                    "GUID:ffffffffffffffffffffffffffffffff",
                    "Packages/com.example.package/Runtime/Example.asmdef"
                });

            Assert.That(result, Is.Null);
        }

        [Test]
        public void ResolveReference_ProjectAsmdefMissingGuid_FailsClosed()
        {
            MethodInfo resolveReference = ResolveReferenceMethod();

            TargetInvocationException exception =
                Assert.Throws<TargetInvocationException>(() =>
                    resolveReference.Invoke(
                        null,
                        new object[]
                        {
                            "GUID:ffffffffffffffffffffffffffffffff",
                            RuntimeAssetPath
                        }));

            Assert.That(
                exception.InnerException,
                Is.InstanceOf<InvalidOperationException>());
            StringAssert.Contains(
                "missing assembly definition GUID",
                exception.InnerException.Message);
        }

        [Test]
        public void DefinitionSource_ResolvesDeclaredPathsInOrder()
        {
            HotUpdateAssemblyDefinitionSource source = CreateSource(
                LoadAssemblyDefinition(SecondaryRuntimeAssetPath),
                LoadAssemblyDefinition(RuntimeAssetPath));
            try
            {
                IReadOnlyList<string> paths =
                    source.GetAssemblyDefinitionPaths("group");
                CollectionAssert.AreEqual(
                    new[] { SecondaryRuntimeAssetPath, RuntimeAssetPath },
                    paths);

                HotUpdateAssemblyGraph graph =
                    HotUpdateAssemblyResolver.Resolve(source, "group");
                CollectionAssert.AreEqual(
                    new[]
                    {
                        "Build.Pipeline.Integrations.Obfuz.Runtime",
                        "Build.Data"
                    },
                    graph.AssemblyNames);
            }
            finally
            {
                DestroySource(source);
            }
        }

        [Test]
        public void DefinitionSource_NullEntry_FailsClosed()
        {
            HotUpdateAssemblyDefinitionSource source = CreateSource();
            var serialized = new SerializedObject(source);
            SerializedProperty definitions = serialized.FindProperty(
                HotUpdateAssemblyDefinitionSource
                    .AssemblyDefinitionsPropertyName);
            definitions.arraySize = 1;
            definitions.GetArrayElementAtIndex(0).objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                Assert.Throws<InvalidOperationException>(() =>
                    HotUpdateAssemblyResolver.Resolve(source, "group"));
            }
            finally
            {
                DestroySource(source);
            }
        }

        [Test]
        public void ResolvePaths_RejectsEditorOnlyAndTestMembers()
        {
            var errors = new List<string>();
            IReadOnlyList<ResolvedHotUpdateAssembly> assemblies = new[]
            {
                CreateSyntheticAssembly(
                    "Editor.Assembly",
                    EditorAssemblyPath,
                    isEditorOnly: true),
                CreateSyntheticAssembly(
                    "Tests.Assembly",
                    "Assets/Tests/Tests.Assembly.asmdef",
                    isTestAssembly: true)
            };

            HotUpdateAssemblyGraph graph =
                HotUpdateAssemblyResolver.BuildGraph(
                    assemblies,
                    resolveExternalAssembly: null,
                    errors: errors);

            Assert.That(graph, Is.Null);
            Assert.That(
                errors.Any(error => error.Contains("Editor-only")),
                Is.True);
            Assert.That(
                errors.Any(error => error.Contains("test assembly")),
                Is.True);
        }

        [Test]
        public void Graph_OrdersDependenciesBeforeDependents()
        {
            ResolvedHotUpdateAssembly dependency = CreateSyntheticAssembly(
                "Hot.Dependency",
                "Assets/Test/Hot.Dependency.asmdef");
            ResolvedHotUpdateAssembly dependent = CreateSyntheticAssembly(
                "Hot.Dependent",
                "Assets/Test/Hot.Dependent.asmdef",
                references: new[] { "Hot.Dependency" });
            var errors = new List<string>();

            HotUpdateAssemblyGraph graph =
                HotUpdateAssemblyResolver.BuildGraph(
                    new[] { dependent, dependency },
                    resolveExternalAssembly: null,
                    errors: errors);

            Assert.That(errors, Is.Empty);
            CollectionAssert.AreEqual(
                new[] { "Hot.Dependency", "Hot.Dependent" },
                graph.AssemblyNames);
        }

        [Test]
        public void Graph_DetectsDependencyCycle()
        {
            ResolvedHotUpdateAssembly first = CreateSyntheticAssembly(
                "Hot.First",
                "Assets/Test/Hot.First.asmdef",
                references: new[] { "Hot.Second" });
            ResolvedHotUpdateAssembly second = CreateSyntheticAssembly(
                "Hot.Second",
                "Assets/Test/Hot.Second.asmdef",
                references: new[] { "Hot.First" });
            var errors = new List<string>();

            HotUpdateAssemblyGraph graph =
                HotUpdateAssemblyResolver.BuildGraph(
                    new[] { first, second },
                    resolveExternalAssembly: null,
                    errors: errors);

            Assert.That(graph, Is.Null);
            Assert.That(
                errors.Any(
                    error => error.Contains("cycle")
                        && error.Contains("Hot.First")
                        && error.Contains("Hot.Second")),
                Is.True);
        }

        [Test]
        public void Graph_RejectsDuplicateAssemblyName()
        {
            var errors = new List<string>();
            HotUpdateAssemblyGraph graph =
                HotUpdateAssemblyResolver.BuildGraph(
                    new[]
                    {
                        CreateSyntheticAssembly(
                            "Hot.Duplicate",
                            "Assets/Test/First.asmdef"),
                        CreateSyntheticAssembly(
                            "Hot.Duplicate",
                            "Assets/Test/Second.asmdef")
                    },
                    resolveExternalAssembly: null,
                    errors: errors);

            Assert.That(graph, Is.Null);
            Assert.That(
                errors.Any(error => error.Contains("Hot.Duplicate")),
                Is.True);
        }

        [Test]
        public void Graph_RejectsEditorOnlyAndTestExternalReferences()
        {
            ResolvedHotUpdateAssembly member = CreateSyntheticAssembly(
                "Hot.Member",
                "Assets/Test/Hot.Member.asmdef",
                references: new[]
                {
                    "External.Editor",
                    "External.Tests",
                    "Precompiled.Engine"
                });
            var external = new Dictionary<string, ResolvedHotUpdateAssembly>(
                StringComparer.Ordinal)
            {
                ["External.Editor"] = CreateSyntheticAssembly(
                    "External.Editor",
                    "Packages/com.example.editor/External.Editor.asmdef",
                    isEditorOnly: true),
                ["External.Tests"] = CreateSyntheticAssembly(
                    "External.Tests",
                    "Packages/com.example.tests/External.Tests.asmdef",
                    isTestAssembly: true)
            };
            var errors = new List<string>();

            HotUpdateAssemblyGraph graph =
                HotUpdateAssemblyResolver.BuildGraph(
                    new[] { member },
                    name => external.TryGetValue(name, out var value)
                        ? value
                        : null,
                    errors);

            Assert.That(graph, Is.Null);
            Assert.That(
                errors.Any(
                    error => error.Contains("Editor-only assembly 'External.Editor'")),
                Is.True);
            Assert.That(
                errors.Any(
                    error => error.Contains("test assembly 'External.Tests'")),
                Is.True);
            Assert.That(
                errors.Any(error => error.Contains("Precompiled.Engine")),
                Is.False);
        }

        [Test]
        public void ResolvePaths_DuplicatePathFailsClosed()
        {
            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(() =>
                    HotUpdateAssemblyResolver.ResolvePaths(
                        new[] { RuntimeAssetPath, RuntimeAssetPath }));

            StringAssert.Contains("more than once", exception.Message);
        }

        [Test]
        public void ResolvePaths_EmptyListFailsClosed()
        {
            Assert.Throws<InvalidOperationException>(() =>
                HotUpdateAssemblyResolver.ResolvePaths(
                    Array.Empty<string>()));
        }

        private HotUpdateAssemblyDefinitionSource CreateSource(
            params AssemblyDefinitionAsset[] assemblies)
        {
            HotUpdateAssemblyDefinitionSource source =
                ScriptableObject.CreateInstance<
                    HotUpdateAssemblyDefinitionSource>();
            var serialized = new SerializedObject(source);
            SerializedProperty definitions = serialized.FindProperty(
                HotUpdateAssemblyDefinitionSource
                    .AssemblyDefinitionsPropertyName);
            definitions.arraySize = assemblies.Length;
            for (int index = 0; index < assemblies.Length; index++)
            {
                definitions.GetArrayElementAtIndex(index)
                    .objectReferenceValue = assemblies[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return source;
        }

        private void DestroySource(HotUpdateAssemblyDefinitionSource source)
        {
            if (source != null)
            {
                UnityEngine.Object.DestroyImmediate(source);
            }
        }

        private static AssemblyDefinitionAsset LoadAssemblyDefinition(
            string path)
        {
            AssemblyDefinitionAsset definition =
                AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(path);
            Assert.That(
                definition,
                Is.Not.Null,
                $"Missing test assembly definition '{path}'.");
            return definition;
        }

        private static MethodInfo ResolveReferenceMethod()
        {
            MethodInfo method = typeof(HotUpdateAssemblyResolver).GetMethod(
                "ResolveReference",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            return method;
        }

        private static ResolvedHotUpdateAssembly CreateSyntheticAssembly(
            string name,
            string assetPath,
            string[] references = null,
            bool isEditorOnly = false,
            bool isTestAssembly = false)
        {
            return new ResolvedHotUpdateAssembly(
                name,
                assetPath,
                definition: null,
                references ?? Array.Empty<string>(),
                isEditorOnly,
                isTestAssembly);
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
    }
}
