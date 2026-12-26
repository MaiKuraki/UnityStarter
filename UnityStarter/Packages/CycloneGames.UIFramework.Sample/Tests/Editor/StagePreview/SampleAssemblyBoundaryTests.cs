using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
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
            AssertSampleEditorShowcase(sampleRoot);
            AssertSampleStructureAndTemplateUsage(sampleRoot, frameworkRoot);
        }

        private static void AssertSampleAssemblies(
            string sampleRoot,
            string frameworkRoot)
        {
            string baseAsmdef = File.ReadAllText(
                sampleRoot
                + "/Samples/CycloneGames.UIFramework.Samples.asmdef");
            StringAssert.Contains("\"autoReferenced\": false", baseAsmdef);
            StringAssert.Contains(
                "\"CycloneGames.UIFramework.Presentation\"",
                baseAsmdef);
            StringAssert.Contains(
                "\"CycloneGames.UIFramework.Presentation.Contracts\"",
                baseAsmdef);
            StringAssert.DoesNotContain(
                "com.unity.render-pipelines.universal",
                baseAsmdef);
            StringAssert.DoesNotContain(
                "CycloneGames.UIFramework.Presentation.UniversalRenderPipeline",
                baseAsmdef);
            StringAssert.DoesNotContain(
                "CycloneGames.UIFramework.Samples.URPComposition",
                baseAsmdef);
            StringAssert.DoesNotContain(
                "CycloneGames.UIFramework.Samples.Editor",
                baseAsmdef);

            string urpAsmdef = File.ReadAllText(
                sampleRoot
                + "/Samples/UniversalRenderPipelineComposition/Runtime/CycloneGames.UIFramework.Samples.URPComposition.asmdef");
            StringAssert.Contains("\"autoReferenced\": false", urpAsmdef);
            StringAssert.Contains("CYCLONEGAMES_URP_14_OR_NEWER", urpAsmdef);
            StringAssert.Contains(
                "com.unity.render-pipelines.universal",
                urpAsmdef);
            StringAssert.Contains(
                "CycloneGames.UIFramework.Presentation.UniversalRenderPipeline",
                urpAsmdef);
            StringAssert.DoesNotContain(
                "\"CycloneGames.UIFramework.Samples\"",
                urpAsmdef);
            StringAssert.DoesNotContain(
                "CycloneGames.UIFramework.Runtime\"",
                urpAsmdef);

            string editorAsmdef = File.ReadAllText(
                sampleRoot
                + "/Samples/Editor/CycloneGames.UIFramework.Samples.Editor.asmdef");
            StringAssert.Contains("\"autoReferenced\": false", editorAsmdef);
            StringAssert.Contains("\"CycloneGames.UIFramework.Editor\"", editorAsmdef);
            StringAssert.Contains("\"Editor\"", editorAsmdef);

            string urpTestAsmdef = File.ReadAllText(
                sampleRoot
                + "/Tests/Editor/URPComposition/CycloneGames.UIFramework.Sample.Tests.URPComposition.Editor.asmdef");
            StringAssert.Contains("\"autoReferenced\": false", urpTestAsmdef);
            StringAssert.Contains("CYCLONEGAMES_URP_14_OR_NEWER", urpTestAsmdef);
            StringAssert.Contains(
                "com.unity.render-pipelines.universal",
                urpTestAsmdef);
            StringAssert.Contains(
                "\"CycloneGames.UIFramework.Samples.URPComposition\"",
                urpTestAsmdef);

            string[] coreAsmdefs =
            {
                frameworkRoot
                    + "/Runtime/Presentation/CycloneGames.UIFramework.Presentation.asmdef",
                frameworkRoot
                    + "/Runtime/Presentation/Contracts/CycloneGames.UIFramework.Presentation.Contracts.asmdef",
                frameworkRoot
                    + "/Runtime/Presentation/Integrations/UniversalRenderPipeline/CycloneGames.UIFramework.Presentation.UniversalRenderPipeline.asmdef",
            };
            for (int index = 0; index < coreAsmdefs.Length; index++)
            {
                string asmdef = File.ReadAllText(coreAsmdefs[index]);
                StringAssert.DoesNotContain(
                    "CycloneGames.UIFramework.Samples",
                    asmdef,
                    coreAsmdefs[index]);
                StringAssert.DoesNotContain(
                    "com.cyclone-games.ui-framework.sample",
                    asmdef,
                    coreAsmdefs[index]);
            }
        }

        private static void AssertSampleSourcesAreNeutral(string sampleRoot)
        {
            string[] baseSources = CollectSources(
                sampleRoot + "/Samples",
                new[]
                {
                    "/Editor/",
                    "/UniversalRenderPipelineComposition/",
                });
            Assert.Greater(baseSources.Length, 0);
            for (int index = 0; index < baseSources.Length; index++)
            {
                string source = File.ReadAllText(baseSources[index]);
                string label = Path.GetFileName(baseSources[index]);
                AssertNeutralSource(source, label);
                StringAssert.DoesNotContain(
                    "UnityEngine.Rendering.Universal",
                    source,
                    label);
                StringAssert.DoesNotContain(
                    "CycloneGames.UIFramework.Presentation.UniversalRenderPipeline",
                    source,
                    label);
            }

            string urpSource = File.ReadAllText(
                sampleRoot
                + "/Samples/UniversalRenderPipelineComposition/Runtime/URPCompositionSampleController.cs");
            StringAssert.Contains(
                "CycloneGames.UIFramework.Presentation.UniversalRenderPipeline",
                urpSource);
            StringAssert.Contains(
                "namespace CycloneGames.UIFramework.Samples.URPComposition",
                urpSource);
            AssertNeutralSource(urpSource, "URPCompositionSampleController.cs");

            string[] editorSources = CollectSources(
                sampleRoot + "/Samples/Editor",
                Array.Empty<string>());
            Assert.Greater(editorSources.Length, 0);
            for (int index = 0; index < editorSources.Length; index++)
            {
                string source = File.ReadAllText(editorSources[index]);
                string label = Path.GetFileName(editorSources[index]);
                AssertEditorNeutralSource(source, label);
                StringAssert.Contains("namespace CycloneGames.UIFramework.Samples.Editor", source, label);
                StringAssert.Contains("InspectorUiUtility.", source, label);
                StringAssert.Contains("[CustomEditor(", source, label);
                StringAssert.Contains("[CanEditMultipleObjects]", source, label);
                StringAssert.Contains("protected override void BindProperties()", source, label);
                StringAssert.Contains("protected override void DrawExtensionFields()", source, label);
            }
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

        private static void AssertEditorNeutralSource(string source, string label)
        {
            for (int tokenIndex = 0;
                 tokenIndex < ForbiddenSampleTokens.Length;
                 tokenIndex++)
            {
                if (string.Equals(
                        ForbiddenSampleTokens[tokenIndex],
                        "UnityEditor",
                        StringComparison.Ordinal))
                {
                    continue;
                }

                StringAssert.DoesNotContain(
                    ForbiddenSampleTokens[tokenIndex],
                    source,
                    label);
            }
        }

        private static void AssertSampleEditorShowcase(string sampleRoot)
        {
            Type baseEditorType = typeof(CycloneGames.UIFramework.Editor.Presentation.UIPresentationCompositionConfigEditor);
            Type profileEditorType = typeof(CycloneGames.UIFramework.Editor.Presentation.UIPresentationProfileEditor);
            Assert.IsFalse(baseEditorType.IsSealed);
            Assert.IsFalse(profileEditorType.IsSealed);
            MethodInfo extensionHook = baseEditorType.GetMethod(
                "DrawExtensionFields",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(extensionHook);
            Assert.IsTrue(extensionHook.IsFamilyOrAssembly || extensionHook.IsFamily);
            Assembly sampleEditorAssembly =
                Assembly.Load("CycloneGames.UIFramework.Samples.Editor");
            Type configEditorType = sampleEditorAssembly.GetType(
                "CycloneGames.UIFramework.Samples.Editor.StagePreviewConfigEditor");
            Type sampleProfileEditorType = sampleEditorAssembly.GetType(
                "CycloneGames.UIFramework.Samples.Editor.StagePreviewProfileEditor");
            Assert.IsNotNull(configEditorType);
            Assert.IsNotNull(sampleProfileEditorType);
            Assert.IsTrue(baseEditorType.IsAssignableFrom(configEditorType));
            Assert.IsTrue(profileEditorType.IsAssignableFrom(sampleProfileEditorType));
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
                "Samples/UniversalRenderPipelineComposition/Scenes/URPCompositionSample.unity",
            };
            for (int index = 0; index < requiredFiles.Length; index++)
            {
                Assert.IsTrue(
                    File.Exists(sampleRoot + "/" + requiredFiles[index]),
                    "Missing sample file: " + requiredFiles[index]);
            }

            string templateFolder = frameworkRoot + "/Editor/Templates/UI";
            Assert.IsTrue(Directory.Exists(templateFolder));
            Assert.IsFalse(Directory.Exists(frameworkRoot + "/Runtime/Prefabs"));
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
                }

                if (relative.StartsWith("/Samples/", StringComparison.Ordinal)
                    && !relative.StartsWith("/Samples/Editor/", StringComparison.Ordinal))
                {
                    AssertNeutralSource(source, relative);
                }
            }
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
    }
}
