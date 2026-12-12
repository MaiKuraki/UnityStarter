using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    /// <summary>
    /// Guards the assembly layering of the build module. The core editor assembly
    /// may only reference the layer below it, so an optional integration cannot
    /// leak into every project through the shared core.
    /// Definitions are located by assembly name, never by folder layout.
    /// </summary>
    public sealed class AssemblyArchitectureTests
    {
        private const string CoreAssemblyName = "Build.Pipeline.Editor";
        private const string GuidReferencePrefix = "GUID:";

        private static readonly string[] LowerLayerAssemblyNames =
        {
            "Build.Data",
            "Build.VersionControl.Editor"
        };

        [Test]
        public void CoreAssembly_ReferencesExactlyTheDeclaredLayer()
        {
            string[] references = ReadReferenceNames(CoreAssemblyName);

            var unexpected = new List<string>();
            for (int index = 0; index < references.Length; index++)
            {
                if (Array.IndexOf(LowerLayerAssemblyNames, references[index]) < 0)
                {
                    unexpected.Add(references[index]);
                }
            }

            var missing = new List<string>();
            for (int index = 0; index < LowerLayerAssemblyNames.Length; index++)
            {
                if (Array.IndexOf(references, LowerLayerAssemblyNames[index]) < 0)
                {
                    missing.Add(LowerLayerAssemblyNames[index]);
                }
            }

            Assert.That(
                unexpected,
                Is.Empty,
                CoreAssemblyName + " references assemblies outside its declared layer: " +
                string.Join(", ", unexpected));
            Assert.That(
                missing,
                Is.Empty,
                CoreAssemblyName + " dropped declared references: " +
                string.Join(", ", missing));
            Assert.That(
                references.Length,
                Is.EqualTo(LowerLayerAssemblyNames.Length),
                CoreAssemblyName + " must reference each declared assembly exactly once: " +
                string.Join(", ", references));
        }

        [Test]
        public void LowerLayerAssemblies_DoNotReferenceTheCoreAssembly()
        {
            for (int index = 0; index < LowerLayerAssemblyNames.Length; index++)
            {
                string assemblyName = LowerLayerAssemblyNames[index];
                string[] references = ReadReferenceNames(assemblyName);
                Assert.That(
                    Array.IndexOf(references, CoreAssemblyName),
                    Is.EqualTo(-1),
                    assemblyName + " references " + CoreAssemblyName +
                    " and would create an assembly cycle.");
            }
        }

        [Test]
        public void CoreAssembly_DoesNotReferenceProjectOrVendorAssemblies()
        {
            string[] references = ReadReferenceNames(CoreAssemblyName);
            string[] forbiddenPrefixes =
            {
                "NEGame.",
                "YooAsset",
                "Unity.Addressables",
                "HybridCLR",
                "Obfuz",
                "CycloneGames."
            };

            var invalid = new List<string>();
            for (int referenceIndex = 0;
                 referenceIndex < references.Length;
                 referenceIndex++)
            {
                for (int prefixIndex = 0;
                     prefixIndex < forbiddenPrefixes.Length;
                     prefixIndex++)
                {
                    if (references[referenceIndex].StartsWith(
                            forbiddenPrefixes[prefixIndex],
                            StringComparison.Ordinal))
                    {
                        invalid.Add(references[referenceIndex]);
                        break;
                    }
                }
            }

            Assert.That(
                invalid,
                Is.Empty,
                CoreAssemblyName +
                " contains project or vendor assembly references: " +
                string.Join(", ", invalid));
        }

        [Test]
        public void GenericBuildSource_DoesNotContainProjectAssemblyIdentity()
        {
            string coreDefinitionPath =
                FindAssemblyDefinitionPath(CoreAssemblyName);
            string editorDirectory =
                Path.GetDirectoryName(coreDefinitionPath);
            string buildRoot =
                Directory.GetParent(
                    Directory.GetParent(editorDirectory).FullName)
                    .FullName;
            var offenders = new List<string>();
            string[] sourceRoots =
            {
                Path.Combine(buildRoot, "Editor"),
                Path.Combine(buildRoot, "Runtime")
            };
            for (int rootIndex = 0;
                 rootIndex < sourceRoots.Length;
                 rootIndex++)
            {
                string root = sourceRoots[rootIndex];
                if (!Directory.Exists(root))
                {
                    continue;
                }

                string[] files = Directory.GetFiles(
                    root,
                    "*.cs",
                    SearchOption.AllDirectories);
                for (int fileIndex = 0;
                     fileIndex < files.Length;
                     fileIndex++)
                {
                    string path = files[fileIndex];
                    string source = File.ReadAllText(path);
                    if (source.IndexOf(
                            "NEGame",
                            StringComparison.Ordinal) >= 0)
                    {
                        offenders.Add(path);
                    }
                }
            }

            Assert.That(
                offenders,
                Is.Empty,
                "Generic Build source contains a project assembly identity: "
                + string.Join(", ", offenders));
        }

        [Test]
        public void GenericObfuzIntegration_DoesNotTreatPassthroughAsCoverage()
        {
            string coreDefinitionPath =
                FindAssemblyDefinitionPath(CoreAssemblyName);
            string buildRoot =
                Directory.GetParent(
                    Directory.GetParent(
                        Path.GetDirectoryName(coreDefinitionPath))
                    .FullName)
                    .FullName;
            string obfuzRoot = Path.Combine(
                buildRoot,
                "Editor",
                "BuildPipeline",
                "Integrations",
                "Obfuz");
            string[] files = Directory.GetFiles(
                obfuzRoot,
                "*.cs",
                SearchOption.AllDirectories);
            var offenders = new List<string>();
            for (int index = 0; index < files.Length; index++)
            {
                string source = File.ReadAllText(files[index]);
                if (source.IndexOf(
                        "nonObfuscatedButReferencingObfuscatedAssemblies",
                        StringComparison.Ordinal) >= 0)
                {
                    offenders.Add(files[index]);
                }
            }

            Assert.That(
                offenders,
                Is.Empty,
                "Obfuz passthrough assemblies must not satisfy obfuscation coverage: "
                + string.Join(", ", offenders));
        }

        private static string[] ReadReferenceNames(string assemblyName)
        {
            string assetPath = FindAssemblyDefinitionPath(assemblyName);
            AssemblyDefinitionProbe definition = TryReadDefinition(assetPath);
            Assert.That(
                definition,
                Is.Not.Null,
                "Assembly definition for '" + assemblyName + "' is not readable JSON.");
            string[] references = definition.references ?? Array.Empty<string>();
            var names = new string[references.Length];
            for (int index = 0; index < references.Length; index++)
            {
                names[index] = ResolveReferenceName(references[index]);
            }

            return names;
        }

        private static string FindAssemblyDefinitionPath(string assemblyName)
        {
            string[] guids = AssetDatabase.FindAssets("t:AssemblyDefinitionAsset");
            for (int index = 0; index < guids.Length; index++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[index]);
                if (string.IsNullOrEmpty(assetPath))
                {
                    continue;
                }

                AssemblyDefinitionProbe definition = TryReadDefinition(assetPath);
                if (definition != null
                    && string.Equals(definition.name, assemblyName, StringComparison.Ordinal))
                {
                    return assetPath;
                }
            }

            Assert.Fail(
                "No assembly definition in the project declares the assembly name '" +
                assemblyName + "'.");
            return string.Empty;
        }

        // A reference is either a plain assembly name or 'GUID:<guid>', which the
        // editor emits once an assembly definition opts into GUID references.
        private static string ResolveReferenceName(string reference)
        {
            if (string.IsNullOrEmpty(reference)
                || !reference.StartsWith(GuidReferencePrefix, StringComparison.Ordinal))
            {
                return reference;
            }

            string assetPath = AssetDatabase.GUIDToAssetPath(
                reference.Substring(GuidReferencePrefix.Length).Trim());
            if (string.IsNullOrEmpty(assetPath))
            {
                return reference;
            }

            AssemblyDefinitionProbe definition = TryReadDefinition(assetPath);
            return definition != null && !string.IsNullOrEmpty(definition.name)
                ? definition.name
                : reference;
        }

        private static AssemblyDefinitionProbe TryReadDefinition(string assetPath)
        {
            var asset = AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(assetPath);
            return asset == null
                ? null
                : JsonUtility.FromJson<AssemblyDefinitionProbe>(asset.text);
        }

        [Serializable]
        private sealed class AssemblyDefinitionProbe
        {
            public string name;
            public string[] references;
        }
    }
}
