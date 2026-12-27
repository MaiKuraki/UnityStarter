using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using CycloneGames.UIFramework.Samples.StagePreview;
using CycloneGames.UIFramework.Stage3D;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace CycloneGames.UIFramework.Tests.Editor
{
    [TestFixture]
    public sealed class SampleAssemblyBoundaryTests
    {
        private static readonly string[] ForbiddenSampleTokens =
        {
            "CycloneGames.AssetManagement",
            "System.Linq",
            "Resources.Load(",
            "Shader.Find(",
            "AssetDatabase",
            "EventBus",
            "public const",
            "UnityEditor",
        };

        [Test]
        public void SampleAssemblies_AreGatedNeutralAndFreeOfForbiddenPatterns()
        {
            PackageInfo samplePackage = PackageInfo.FindForAssetPath(
                SampleTestPaths.SamplePackagePath);
            PackageInfo frameworkPackage = PackageInfo.FindForAssetPath(
                SampleTestPaths.FrameworkPackagePath);
            Assert.IsNotNull(samplePackage);
            Assert.IsNotNull(frameworkPackage);
            string sampleRoot = samplePackage.resolvedPath.Replace('\\', '/');
            string frameworkRoot =
                frameworkPackage.resolvedPath.Replace('\\', '/');

            AssertSampleAssemblies(sampleRoot, frameworkRoot);
            AssertSampleSourcesAreNeutral(sampleRoot);
            AssertSampleComponentTypes();
            AssertSampleStructureAndTemplateUsage(sampleRoot, frameworkRoot);
        }

        private static void AssertSampleAssemblies(
            string sampleRoot,
            string frameworkRoot)
        {
            AssertAsmdef(
                sampleRoot + "/Samples/CycloneGames.UIFramework.Samples.asmdef",
                new[]
                {
                    "UniTask",
                    "CycloneGames.Logging.Core",
                    "CycloneGames.UIFramework.Runtime",
                    "CycloneGames.UIFramework.Stage3D",
                    "UnityEngine.UI",
                },
                Array.Empty<string>(),
                new[] { "UNITY_EDITOR" },
                autoReferenced: false);

            AssertAsmdef(
                sampleRoot + "/Tests/Editor/CycloneGames.UIFramework.Sample.Tests.Editor.asmdef",
                new[]
                {
                    "CycloneGames.UIFramework.Runtime",
                    "CycloneGames.UIFramework.Stage3D",
                    "CycloneGames.UIFramework.Samples",
                    "UnityEngine.UI",
                    "CycloneGames.Logging.Core",
                    "UniTask",
                    "CycloneGames.UIFramework.Sample.Editor",
                    "CycloneGames.UIFramework.Editor",
                },
                new[] { "Editor" },
                Array.Empty<string>(),
                autoReferenced: false);

            AssertAsmdef(
                sampleRoot + "/Editor/CycloneGames.UIFramework.Sample.Editor.asmdef",
                Array.Empty<string>(),
                new[] { "Editor" },
                Array.Empty<string>(),
                autoReferenced: false);

            string[] sampleAsmdefs = Directory.GetFiles(
                sampleRoot,
                "*.asmdef",
                SearchOption.AllDirectories);
            var sampleAsmdefNames = new List<string>();
            for (int index = 0; index < sampleAsmdefs.Length; index++)
            {
                sampleAsmdefNames.Add(Path.GetFileName(sampleAsmdefs[index]));
            }

            CollectionAssert.AreEquivalent(
                new[]
                {
                    "CycloneGames.UIFramework.Samples.asmdef",
                    "CycloneGames.UIFramework.Sample.Editor.asmdef",
                    "CycloneGames.UIFramework.Sample.Tests.Editor.asmdef",
                },
                sampleAsmdefNames);

            AssertAsmdef(
                frameworkRoot + "/Runtime/Stage3D/CycloneGames.UIFramework.Stage3D.asmdef",
                new[] { "UniTask", "UnityEngine.UI", "CycloneGames.Logging.Core" },
                Array.Empty<string>(),
                Array.Empty<string>(),
                autoReferenced: false);

            AssertAsmdef(
                frameworkRoot + "/Editor/CycloneGames.UIFramework.Editor.asmdef",
                new[]
                {
                    "CycloneGames.IO.SystemIO",
                    "CycloneGames.Logging.Core",
                    "CycloneGames.UIFramework.Runtime",
                    "CycloneGames.UIFramework.Stage3D",
                },
                new[] { "Editor" },
                Array.Empty<string>(),
                autoReferenced: true);

            AssertAsmdef(
                frameworkRoot + "/Tests/Editor/CycloneGames.UIFramework.Tests.Editor.asmdef",
                new[]
                {
                    "CycloneGames.UIFramework.Runtime",
                    "CycloneGames.UIFramework.Editor",
                    "CycloneGames.UIFramework.Stage3D",
                    "CycloneGames.Logging.Core",
                    "Unity.TextMeshPro",
                    "UnityEngine.UI",
                    "UniTask",
                },
                new[] { "Editor" },
                Array.Empty<string>(),
                autoReferenced: false);

            string[] runtimeAsmdefs = Directory.GetFiles(
                frameworkRoot + "/Runtime",
                "*.asmdef",
                SearchOption.AllDirectories);
            Assert.AreEqual(7, runtimeAsmdefs.Length, "Runtime asmdef count");
        }

        private static void AssertSampleSourcesAreNeutral(string sampleRoot)
        {
            string[] baseSources = CollectSources(
                sampleRoot + "/Samples",
                Array.Empty<string>());

            var relativeSources = new List<string>();
            for (int index = 0; index < baseSources.Length; index++)
            {
                string relative = baseSources[index]
                    .Replace('\\', '/')
                    .Substring(sampleRoot.Length + 1);
                relativeSources.Add(relative);
            }

            CollectionAssert.AreEquivalent(
                new[]
                {
                    "Samples/ClassicWindow/Scripts/ClassicWindowMvpSampleBootstrap.cs",
                    "Samples/ClassicWindow/Scripts/ClassicWindowSampleBootstrap.cs",
                    "Samples/ClassicWindow/Scripts/DelegatedUIWindowAssetProvider.cs",
                    "Samples/ClassicWindow/Scripts/ISampleClassicView.cs",
                    "Samples/ClassicWindow/Scripts/ISampleClassicViewListener.cs",
                    "Samples/ClassicWindow/Scripts/SampleClassicPresenter.cs",
                    "Samples/ClassicWindow/Scripts/SampleClassicWindow.cs",
                    "Samples/Diagnostics/UIFrameworkSamplesLog.cs",
                    "Samples/StagePreview/Scripts/Controller/StagePreviewSampleController.cs",
                    "Samples/StagePreview/Scripts/Interaction/UIStage3DOrbitController.cs",
                },
                relativeSources);

            for (int index = 0; index < baseSources.Length; index++)
            {
                string source = File.ReadAllText(baseSources[index]);
                string label = Path.GetFileName(baseSources[index]);
                AssertNeutralSource(source, label);
                StringAssert.DoesNotContain(
                    "UnityEngine.Rendering.Universal",
                    source,
                    label);
            }
        }

        private static void AssertSampleComponentTypes()
        {
            Assembly sampleAssembly = typeof(StagePreviewSampleController).Assembly;
            Assert.AreEqual("CycloneGames.UIFramework.Samples", sampleAssembly.GetName().Name);
            Assert.AreEqual(
                "CycloneGames.UIFramework.Samples.StagePreview",
                typeof(StagePreviewSampleController).Namespace);
            Assert.IsTrue(
                typeof(MonoBehaviour).IsAssignableFrom(typeof(StagePreviewSampleController)));

            FieldInfo panelField = typeof(StagePreviewSampleController).GetField(
                "panel",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(panelField);
            Assert.AreEqual(typeof(UIEmbedded3DPanel), panelField.FieldType);

            FieldInfo bridgeField = typeof(StagePreviewSampleController).GetField(
                "inputBridge",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(bridgeField);
            Assert.AreEqual(typeof(UIEmbedded3DInputBridge), bridgeField.FieldType);

            Assert.AreEqual(
                "CycloneGames.UIFramework.Samples.StagePreview",
                typeof(UIStage3DOrbitController).Namespace);
            Assert.IsTrue(
                typeof(IUIStage3DPointerHandler).IsAssignableFrom(
                    typeof(UIStage3DOrbitController)));

            Assembly stageAssembly = typeof(UIEmbedded3DPanel).Assembly;
            Assert.AreEqual(
                "CycloneGames.UIFramework.Stage3D",
                stageAssembly.GetName().Name);

            foreach (Type exportedType in stageAssembly.GetExportedTypes())
            {
                Assert.IsNotNull(exportedType.Namespace);
                StringAssert.StartsWith(
                    "CycloneGames.UIFramework.Stage3D",
                    exportedType.Namespace);
            }

            AssemblyName[] stageReferences = stageAssembly.GetReferencedAssemblies();
            for (int index = 0; index < stageReferences.Length; index++)
            {
                StringAssert.DoesNotStartWith(
                    "CycloneGames.UIFramework.Samples",
                    stageReferences[index].Name,
                    stageAssembly.GetName().Name);
            }
        }

        private static void AssertSampleStructureAndTemplateUsage(
            string sampleRoot,
            string frameworkRoot)
        {
            string[] requiredFiles =
            {
                "Samples/ClassicWindow/Scenes/ClassicWindowSample.unity",
                "Samples/ClassicWindow/Prefabs/SampleClassicWindow.prefab",
                "Samples/ClassicWindow/Prefabs/SampleUIFramework.prefab",
                "Samples/StagePreview/Scenes/StagePreviewSample.unity",
                "Samples/StagePreview/Prefabs/StagePreviewVisual.prefab",
                "Samples/StagePreview/Config/StagePreviewStageConfig.asset",
            };
            for (int index = 0; index < requiredFiles.Length; index++)
            {
                Assert.IsTrue(
                    File.Exists(sampleRoot + "/" + requiredFiles[index]),
                    "Missing sample file: " + requiredFiles[index]);
            }

            string templateFolder = frameworkRoot + "/Editor/Templates/UI";
            Assert.IsTrue(Directory.Exists(templateFolder));
            string[] templateMetas = Directory.GetFiles(
                templateFolder,
                "*.prefab.meta",
                SearchOption.TopDirectoryOnly);
            Assert.AreEqual(2, templateMetas.Length);
            var templateGuids = new List<string>();
            for (int index = 0; index < templateMetas.Length; index++)
            {
                string guid = ReadMetaGuid(templateMetas[index]);
                Assert.IsFalse(string.IsNullOrEmpty(guid), templateMetas[index]);
                templateGuids.Add(guid);
            }

            string[] serializedExtensions = { ".prefab", ".unity", ".asset" };
            string[] serializedSampleFiles = Directory.GetFiles(
                sampleRoot + "/Samples",
                "*",
                SearchOption.AllDirectories);
            for (int fileIndex = 0; fileIndex < serializedSampleFiles.Length; fileIndex++)
            {
                string extension = Path.GetExtension(serializedSampleFiles[fileIndex]);
                if (!IsSerializedExtension(extension, serializedExtensions))
                {
                    continue;
                }

                string text = File.ReadAllText(serializedSampleFiles[fileIndex]);
                for (int guidIndex = 0; guidIndex < templateGuids.Count; guidIndex++)
                {
                    StringAssert.DoesNotContain(
                        templateGuids[guidIndex],
                        text,
                        serializedSampleFiles[fileIndex]);
                }
            }

            string[] sampleSources = CollectSources(
                sampleRoot + "/Samples",
                Array.Empty<string>());
            for (int index = 0; index < sampleSources.Length; index++)
            {
                string source = File.ReadAllText(sampleSources[index]);
                string relative = sampleSources[index]
                    .Substring(sampleRoot.Length)
                    .Replace('\\', '/');
                if (relative.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.LessOrEqual(
                        CountPublicTopLevelTypes(source),
                        1,
                        relative + ": multiple public top-level types");
                    AssertNeutralSource(source, relative);
                }
            }
        }

        private static void AssertAsmdef(
            string path,
            string[] expectedReferences,
            string[] expectedIncludePlatforms,
            string[] expectedDefineConstraints,
            bool autoReferenced)
        {
            Assert.IsTrue(File.Exists(path), path);
            string json = File.ReadAllText(path);
            CollectionAssert.AreEquivalent(
                expectedReferences,
                ReadStringArrayProperty(json, "references"),
                path + " references");
            CollectionAssert.AreEquivalent(
                expectedIncludePlatforms,
                ReadStringArrayProperty(json, "includePlatforms"),
                path + " includePlatforms");
            CollectionAssert.AreEquivalent(
                expectedDefineConstraints,
                ReadStringArrayProperty(json, "defineConstraints"),
                path + " defineConstraints");

            Match autoRefMatch = Regex.Match(
                json,
                "\"autoReferenced\"[ \\t\\r\\n]*:[ \\t\\r\\n]*(true|false)");
            Assert.IsTrue(autoRefMatch.Success, path + " autoReferenced missing");
            Assert.AreEqual(
                autoReferenced,
                autoRefMatch.Groups[1].Value == "true",
                path + " autoReferenced");
        }

        private static string[] ReadStringArrayProperty(string json, string propertyName)
        {
            Match match = Regex.Match(
                json,
                "\"" + Regex.Escape(propertyName) + "\"[ \\t\\r\\n]*:[ \\t\\r\\n]*\\[(?<body>[^\\]]*)\\]");
            Assert.IsTrue(match.Success, "Missing array property: " + propertyName);

            var values = new List<string>();
            foreach (Match item in Regex.Matches(match.Groups["body"].Value, "\"([^\"]+)\""))
            {
                values.Add(item.Groups[1].Value);
            }

            return values.ToArray();
        }

        private static bool IsSerializedExtension(
            string extension,
            string[] serializedExtensions)
        {
            for (int index = 0; index < serializedExtensions.Length; index++)
            {
                if (string.Equals(
                        extension,
                        serializedExtensions[index],
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string ReadMetaGuid(string metaPath)
        {
            string[] lines = File.ReadAllLines(metaPath);
            for (int index = 0; index < lines.Length; index++)
            {
                if (lines[index].StartsWith("guid:", StringComparison.Ordinal))
                {
                    return lines[index].Substring("guid:".Length).Trim();
                }
            }

            return null;
        }

        private static int CountPublicTopLevelTypes(string source)
        {
            MatchCollection matches = Regex.Matches(
                source,
                @"(?m)^    (?:public|protected)\s+(?:(?:static|sealed|abstract|partial|readonly)\s+)*(?:class|struct|interface|enum)\s+[A-Za-z_][A-Za-z0-9_]*");
            return matches.Count;
        }

        private static string[] CollectSources(
            string root,
            string[] excludedPathFragments)
        {
            string[] all = Directory.GetFiles(
                root,
                "*.cs",
                SearchOption.AllDirectories);
            Array.Sort(all, StringComparer.Ordinal);
            if (excludedPathFragments.Length == 0)
            {
                return all;
            }

            var result = new List<string>(all.Length);
            string normalizedRoot = Path.GetFullPath(root)
                .Replace('\\', '/')
                .TrimEnd('/');
            for (int index = 0; index < all.Length; index++)
            {
                string normalized = Path.GetFullPath(all[index])
                    .Replace('\\', '/');
                string relative = normalized.Substring(normalizedRoot.Length);
                bool excluded = false;
                for (int fragmentIndex = 0;
                     fragmentIndex < excludedPathFragments.Length;
                     fragmentIndex++)
                {
                    if (relative.StartsWith(
                            excludedPathFragments[fragmentIndex],
                            StringComparison.Ordinal))
                    {
                        excluded = true;
                        break;
                    }
                }

                if (!excluded)
                {
                    result.Add(all[index]);
                }
            }

            return result.ToArray();
        }

        private static void AssertNeutralSource(string source, string label)
        {
            for (int tokenIndex = 0;
                 tokenIndex < ForbiddenSampleTokens.Length;
                 tokenIndex++)
            {
                StringAssert.DoesNotContain(
                    ForbiddenSampleTokens[tokenIndex],
                    source,
                    label);
            }
        }
    }
}
