using System;
using System.Collections.Generic;
using System.IO;
using CycloneGames.UIFramework.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CycloneGames.UIFramework.Tests.Editor.Prefabs
{
    public sealed class UIPrefabTemplateReferenceGuardTests
    {
        private const string PackageFolderName = "CycloneGames.UIFramework";
        private const string PackageId = "com.cyclone-games.ui-framework";
        private const string DefaultTemplateRelativePath =
            "Editor/Templates/UI/UIFramework_TEMPLATED.prefab";
        private const string WindowTemplateRelativePath =
            "Editor/Templates/UI/UIWindow_TEMPLATED.prefab";
        private const string DefaultTemplateGuid = "f743a9e5598a5c34ab5f5d8a68ebc654";
        private const string WindowTemplateGuid = "37c32b368ca8d4841b923d1b37cf97b9";

        [Test]
        public void ScanReaderDetectsSplitGuidsOnlyOnce()
        {
            var templates = new Dictionary<string, string> { [DefaultTemplateGuid] = "Template.prefab" };
            var violations = new List<UIPrefabTemplateViolation>();
            string text = new string(' ', 51) + DefaultTemplateGuid.ToUpperInvariant() + DefaultTemplateGuid;
            using var reader = new System.IO.StringReader(text);
            UIPrefabTemplateReferenceGuard.ScanReader(reader, "Test.prefab", templates, violations, new char[64]);
            Assert.AreEqual(1, violations.Count);
            Assert.AreEqual(DefaultTemplateGuid, violations[0].TemplateGuid);
        }

        [Test]
        public void Templates_LiveUnderEditorTemplatesWithPreservedGuids()
        {
            string packageRoot = ResolvePackageRoot();
            Assert.IsFalse(
                AssetDatabase.IsValidFolder(packageRoot + "/Runtime/Prefabs"),
                "Runtime/Prefabs must not exist; prefab templates are Editor-only.");
            Assert.IsTrue(AssetDatabase.IsValidFolder(packageRoot + "/Editor/Templates/UI"));

            string defaultPath = packageRoot + "/" + DefaultTemplateRelativePath;
            string windowPath = packageRoot + "/" + WindowTemplateRelativePath;
            Assert.IsTrue(defaultPath.StartsWith(packageRoot + "/Editor/", StringComparison.Ordinal));
            Assert.IsTrue(windowPath.StartsWith(packageRoot + "/Editor/", StringComparison.Ordinal));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(defaultPath), defaultPath);
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(windowPath), windowPath);
            Assert.AreEqual(DefaultTemplateGuid, AssetDatabase.AssetPathToGUID(defaultPath));
            Assert.AreEqual(WindowTemplateGuid, AssetDatabase.AssetPathToGUID(windowPath));

            Assert.IsTrue(
                UIPrefabTemplateReferenceGuard.TryResolveTemplateFolder(
                    out string templateAssetFolder,
                    out string templatePhysicalFolder));
            Assert.IsTrue(templateAssetFolder.EndsWith("/Editor/Templates", StringComparison.Ordinal));
            Assert.IsTrue(templatePhysicalFolder.EndsWith("/Editor/Templates", StringComparison.Ordinal));
            Assert.IsTrue(Directory.Exists(templatePhysicalFolder), templatePhysicalFolder);
            Dictionary<string, string> templates =
                UIPrefabTemplateReferenceGuard.CollectTemplateGuids(
                    templateAssetFolder,
                    templatePhysicalFolder);
            Assert.AreEqual(2, templates.Count);
            Assert.IsTrue(templates.ContainsKey(DefaultTemplateGuid));
            Assert.IsTrue(templates.ContainsKey(WindowTemplateGuid));
        }

        [Test]
        public void Guard_DetectsSerializedReferencesAndFailsClosedOnMutation()
        {
            var templates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { DefaultTemplateGuid, DefaultTemplateRelativePath },
            };
            var violations = new List<UIPrefabTemplateViolation>();

            UIPrefabTemplateReferenceGuard.FindViolationsInText(
                "Assets/Clean.prefab",
                "m_Name: Clean\nm_SourcePrefab: {fileID: 0}\n",
                templates,
                violations);
            Assert.That(violations, Is.Empty);

            UIPrefabTemplateReferenceGuard.FindViolationsInText(
                "Assets/DirectInstance.unity",
                "m_SourcePrefab: {fileID: 100100000, guid: "
                + DefaultTemplateGuid
                + ", type: 3}\n",
                templates,
                violations);
            Assert.AreEqual(1, violations.Count);
            Assert.AreEqual("Assets/DirectInstance.unity", violations[0].AssetPath);
            Assert.AreEqual(DefaultTemplateGuid, violations[0].TemplateGuid);
            Assert.AreEqual(DefaultTemplateRelativePath, violations[0].TemplatePath);
            string message = UIPrefabTemplateReferenceGuard.FormatViolation(violations[0]);
            StringAssert.Contains("Assets/DirectInstance.unity", message);
            StringAssert.Contains(DefaultTemplateRelativePath, message);
            StringAssert.Contains("Duplicate the template", message);

            violations.Clear();
            UIPrefabTemplateReferenceGuard.FindViolationsInText(
                "Assets/WindowConfig.asset",
                "prefabAssetRef:\n  location: \n  editorGuid: "
                + DefaultTemplateGuid.ToUpperInvariant()
                + "\n",
                templates,
                violations);
            Assert.AreEqual(1, violations.Count);

            violations.Clear();
            string clean = "m_Name: Clean\nm_SourcePrefab: {fileID: 0}\n";
            UIPrefabTemplateReferenceGuard.FindViolationsInText(
                "Assets/Mutated.prefab",
                clean,
                templates,
                violations);
            Assert.That(violations, Is.Empty);
            UIPrefabTemplateReferenceGuard.FindViolationsInText(
                "Assets/Mutated.prefab",
                clean + "m_NestedSource: {fileID: 1, guid: " + DefaultTemplateGuid + "}\n",
                templates,
                violations);
            Assert.AreEqual(1, violations.Count);
            string diagnostics = UIPrefabTemplateReferenceGuard.FormatDiagnostics(violations);
            StringAssert.Contains("Build aborted", diagnostics);
            StringAssert.Contains("Assets/Mutated.prefab", diagnostics);
        }

        [Test]
        public void Guard_CurrentProjectContainsNoDirectTemplateReferences()
        {
            var violations = new List<UIPrefabTemplateViolation>();
            UIPrefabTemplateReferenceGuard.CollectProjectViolations(violations);
            Assert.That(
                violations,
                Is.Empty,
                UIPrefabTemplateReferenceGuard.FormatDiagnostics(violations));
        }

        [Test]
        public void UnpackedTemplateInstance_IsDetachedFromTemplatePrefab()
        {
            string packageRoot = ResolvePackageRoot();
            string[] templatePaths =
            {
                packageRoot + "/" + DefaultTemplateRelativePath,
                packageRoot + "/" + WindowTemplateRelativePath,
            };
            for (int index = 0; index < templatePaths.Length; index++)
            {
                string templatePath = templatePaths[index];
                GameObject template = AssetDatabase.LoadAssetAtPath<GameObject>(templatePath);
                Assert.IsNotNull(template, templatePath);
                GameObject instance = PrefabUtility.InstantiatePrefab(template) as GameObject;
                Assert.IsNotNull(instance, templatePath);
                try
                {
                    Assert.IsTrue(PrefabUtility.IsPartOfPrefabInstance(instance));
                    PrefabUtility.UnpackPrefabInstance(
                        instance,
                        PrefabUnpackMode.OutermostRoot,
                        InteractionMode.AutomatedAction);
                    Assert.IsFalse(PrefabUtility.IsPartOfPrefabInstance(instance));
                    Transform[] transforms = instance.GetComponentsInChildren<Transform>(true);
                    for (int childIndex = 0; childIndex < transforms.Length; childIndex++)
                    {
                        Assert.IsFalse(
                            PrefabUtility.IsPartOfPrefabInstance(transforms[childIndex].gameObject),
                            transforms[childIndex].name);
                    }
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
        }

        private static string ResolvePackageRoot()
        {
            foreach (string guid in AssetDatabase.FindAssets(
                         "t:MonoScript UIPrefabTemplateReferenceGuardTests"))
            {
                string directory =
                    Path.GetDirectoryName(AssetDatabase.GUIDToAssetPath(guid))
                        ?.Replace('\\', '/');
                while (!string.IsNullOrEmpty(directory))
                {
                    string leaf = Path.GetFileName(directory);
                    if (string.Equals(leaf, PackageFolderName, StringComparison.Ordinal)
                        || string.Equals(leaf, PackageId, StringComparison.Ordinal))
                    {
                        return directory;
                    }

                    directory = Path.GetDirectoryName(directory)?.Replace('\\', '/');
                }
            }

            Assert.Fail("Could not locate the " + PackageFolderName + " package root.");
            return null;
        }
    }
}
