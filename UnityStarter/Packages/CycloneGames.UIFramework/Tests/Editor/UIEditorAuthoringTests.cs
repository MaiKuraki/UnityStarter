using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CycloneGames.UIFramework.Editor;
using CycloneGames.UIFramework.Runtime;
using NUnit.Framework;
#if CYCLONEGAMES_HAS_TEXTMESHPRO
using TMPro;
#endif
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Tests.Editor
{
    public sealed class UIEditorAuthoringTests
    {
        private const string RuntimeAssemblyName = "CycloneGames.UIFramework.Runtime";

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            CleanupStaleProjectFixtures();
        }

        private readonly List<UnityEngine.Object> _ownedObjects =
            new List<UnityEngine.Object>(16);

        [TearDown]
        public void TearDown()
        {
            for (int i = _ownedObjects.Count - 1; i >= 0; i--)
            {
                if (_ownedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_ownedObjects[i]);
                }
            }

            _ownedObjects.Clear();
        }

        [TestCase("InventoryWindow", "Inventory")]
        [TestCase("UIWindowInventoryWindow", "Inventory")]
        [TestCase("UIHTTPSettingsWindow", "HTTP Settings")]
        [TestCase("Login", "Login")]
        public void CreatorTitleFormatter_ProducesReadableTemplateTitle(
            string typeName,
            string expected)
        {
            Assert.AreEqual(
                expected,
                UIWindowTitleFormatter.BuildTemplateTitleText(typeName));
        }

        [Test]
        public void CreatorValidator_RejectsKeywordsAndInvalidNamespaceSegments()
        {
            Assert.IsTrue(UIWindowCreationValidator.IsValidCSharpIdentifier("Inventory2"));
            Assert.IsFalse(UIWindowCreationValidator.IsValidCSharpIdentifier("class"));
            Assert.IsFalse(UIWindowCreationValidator.IsValidCSharpIdentifier("9Inventory"));
            Assert.IsFalse(UIWindowCreationValidator.IsValidCSharpIdentifier("Inventory-Window"));

            Assert.IsTrue(UIWindowCreationValidator.IsValidNamespace("Game.UI.Windows"));
            Assert.IsTrue(UIWindowCreationValidator.IsValidNamespace(string.Empty));
            Assert.IsFalse(UIWindowCreationValidator.IsValidNamespace("Game..Windows"));
            Assert.IsFalse(UIWindowCreationValidator.IsValidNamespace("Game.class"));
        }

        [Test]
        public void CreatorValidator_BuildsExactProjectAssetPaths()
        {
            string folderPath = CreateProjectFixtureFolder(out DefaultAsset folder);
            try
            {
                var request = new UIWindowCreationRequest(
                    "CreatorContractWindow",
                    "Game.UI",
                    folder,
                    folder,
                    folder,
                    folder,
                    null,
                    true,
                    UIWindowConfiguration.PrefabSource.PrefabReference,
                    true,
                    string.Empty);

                Assert.IsTrue(
                    UIWindowCreationValidator.TryBuildPaths(
                        request,
                        out UIWindowCreationPaths paths,
                        out string error),
                    error);
                Assert.AreEqual(folderPath + "/CreatorContractWindow.cs", paths.ScriptFilePath);
                Assert.AreEqual(folderPath + "/CreatorContractWindow.prefab", paths.PrefabFilePath);
                Assert.AreEqual(folderPath + "/CreatorContractWindow_Config.asset", paths.ConfigFilePath);
                Assert.AreEqual(folderPath + "/ICreatorContractWindowView.cs", paths.ViewInterfaceFilePath);
                Assert.AreEqual(folderPath + "/CreatorContractWindowPresenter.cs", paths.PresenterFilePath);
            }
            finally
            {
                DeleteProjectFixtureFolder(folderPath);
            }
        }

        [Test]
        public void CreatorScriptTemplates_PlaceUsingAtFileTopAndTrimTrailingBlankLine()
        {
            const string windowName = "InventoryWindow";
            const string namespaceName = "Game.UI.Windows";

            string windowScript = UIWindowCreatorWindow.BuildWindowScript(
                windowName,
                namespaceName,
                true);
            Assert.AreEqual(
                "using CycloneGames.UIFramework.Runtime;\n\n" +
                "namespace Game.UI.Windows\n" +
                "{\n" +
                "    public sealed class InventoryWindow : UIWindow, IInventoryWindowView\n" +
                "    {\n" +
                "        protected override void OnOpened()\n" +
                "        {\n" +
                "            base.OnOpened();\n" +
                "        }\n" +
                "    }\n" +
                "}\n",
                windowScript);

            string viewInterface = UIWindowCreatorWindow.BuildViewInterface(
                windowName,
                namespaceName);
            Assert.AreEqual(
                "namespace Game.UI.Windows\n" +
                "{\n" +
                "    public interface IInventoryWindowView\n" +
                "    {\n" +
                "    }\n" +
                "}\n",
                viewInterface);

            string presenterScript = UIWindowCreatorWindow.BuildPresenter(
                windowName,
                namespaceName);
            Assert.AreEqual(
                "using CycloneGames.UIFramework.Runtime;\n\n" +
                "namespace Game.UI.Windows\n" +
                "{\n" +
                "    public sealed class InventoryWindowPresenter : UIPresenter<IInventoryWindowView>\n" +
                "    {\n" +
                "        protected override void OnViewBound()\n" +
                "        {\n" +
                "            // Register in the composition root with presenterBinder.Register<InventoryWindowPresenter>(\"InventoryWindow\");\n" +
                "        }\n" +
                "    }\n" +
                "}\n",
                presenterScript);

            string rootWindow = UIWindowCreatorWindow.BuildWindowScript(
                windowName,
                string.Empty,
                false);
            Assert.AreEqual(
                "using CycloneGames.UIFramework.Runtime;\n\n" +
                "public sealed class InventoryWindow : UIWindow\n" +
                "{\n" +
                "    protected override void OnOpened()\n" +
                "    {\n" +
                "        base.OnOpened();\n" +
                "    }\n" +
                "}\n",
                rootWindow);

            string rootView = UIWindowCreatorWindow.BuildViewInterface(
                windowName,
                string.Empty);
            Assert.AreEqual(
                "public interface IInventoryWindowView\n" +
                "{\n" +
                "}\n",
                rootView);

            string rootPresenter = UIWindowCreatorWindow.BuildPresenter(
                windowName,
                string.Empty);
            Assert.AreEqual(
                "using CycloneGames.UIFramework.Runtime;\n\n" +
                "public sealed class InventoryWindowPresenter : UIPresenter<IInventoryWindowView>\n" +
                "{\n" +
                "    protected override void OnViewBound()\n" +
                "    {\n" +
                "        // Register in the composition root with presenterBinder.Register<InventoryWindowPresenter>(\"InventoryWindow\");\n" +
                "    }\n" +
                "}\n",
                rootPresenter);

            StringAssert.DoesNotContain("\n\n}\n", windowScript);
            StringAssert.DoesNotContain("\n\n}\n", viewInterface);
            StringAssert.DoesNotContain("\n\n}\n", presenterScript);
            StringAssert.DoesNotContain("using CycloneGames.UIFramework.Runtime;", viewInterface);
            StringAssert.EndsWith("}\n", windowScript);
            StringAssert.EndsWith("}\n", viewInterface);
            StringAssert.EndsWith("}\n", presenterScript);
            StringAssert.EndsWith("}\n", rootWindow);
            StringAssert.EndsWith("}\n", rootView);
            StringAssert.EndsWith("}\n", rootPresenter);
            StringAssert.DoesNotContain("}\n\n", windowScript);
            StringAssert.DoesNotContain("}\n\n", rootWindow);
            StringAssert.DoesNotContain("}\n\n", presenterScript);
            StringAssert.DoesNotContain("}\n\n", rootPresenter);
        }

        [Test]
        public void CreatorGeneratedScript_IsWrittenAsUtf8WithoutBomAndLfOnly()
        {
            string assetPath = IgnoredProbePath("__UIWindowCreatorEncodingProbe.cs");
            string absolutePath = ToAbsoluteAssetPath(assetPath);
            string absoluteFolder = Path.GetDirectoryName(absolutePath);
            Assert.IsNotNull(absoluteFolder);
            Directory.CreateDirectory(absoluteFolder);
            DeleteFileIfPresent(absolutePath);
            DeleteFileIfPresent(absolutePath + ".meta");
            try
            {
                string script = UIWindowCreatorWindow.BuildWindowScript(
                    "InventoryWindow",
                    "Game.UI.Windows",
                    true);
                UIWindowCreatorWindow.WriteAssetText(assetPath, script, false);
                byte[] bytes = File.ReadAllBytes(absolutePath);
                Assert.IsFalse(
                    bytes.Length >= 3
                    && bytes[0] == 0xEF
                    && bytes[1] == 0xBB
                    && bytes[2] == 0xBF,
                    "Generated script must not contain a UTF-8 BOM.");
                Assert.AreEqual(script, new UTF8Encoding(false).GetString(bytes));
                Assert.IsFalse(
                    Array.IndexOf(bytes, (byte)'\r') >= 0,
                    "Generated script must use LF only.");
                Assert.AreEqual((byte)'}', bytes[bytes.Length - 2]);
                Assert.AreEqual((byte)'\n', bytes[bytes.Length - 1]);
            }
            finally
            {
                DeleteFileIfPresent(absolutePath);
                DeleteFileIfPresent(absolutePath + ".meta");
                if (Directory.Exists(absoluteFolder))
                {
                    Directory.Delete(absoluteFolder, true);
                }
            }
        }

        [Test]
        public void CreatorValidator_ResolvesAsmdefAndAsmrefBoundaries()
        {
            string fixtureFolder = CreateProjectFixtureFolder(out _);
            try
            {
                string folderPrefix = fixtureFolder + "/";
                UIWindowAssemblyValidator.InvalidateCache();
                Assert.IsTrue(
                    UIWindowAssemblyValidator.TryResolveOutputAssemblyName(
                        folderPrefix + "GeneratedWindow.cs",
                        out string resolvedAssembly,
                        out string resolutionError),
                    resolutionError);
                Assert.AreEqual("Assembly-CSharp", resolvedAssembly);

                var validationErrors = new List<string>();
                var generatedPaths = new UIWindowCreationPaths(
                    folderPrefix,
                    folderPrefix,
                    folderPrefix,
                    folderPrefix,
                    "GeneratedWindow");
                UIWindowAssemblyValidator.Validate(generatedPaths, true, validationErrors);
                Assert.IsEmpty(validationErrors, string.Join(" | ", validationErrors));
            }
            finally
            {
                DeleteProjectFixtureFolder(fixtureFolder);
                UIWindowAssemblyValidator.InvalidateCache();
            }

            // The asmref forms are covered through the reference resolver instead of probe folders: an
            // asmref checked into the package would change how every consuming project compiles, and
            // importing one during a test run triggers a script recompile that wedges the Test Runner.
            // The runtime asmdef is a committed fixture, so both forms resolve against real metadata.
            string runtimeAsmdef =
                CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(
                    RuntimeAssemblyName);
            Assert.IsNotEmpty(
                runtimeAsmdef,
                $"Assembly '{RuntimeAssemblyName}' must resolve to an asmdef path.");
            string runtimeGuid = AssetDatabase.AssetPathToGUID(runtimeAsmdef);
            Assert.IsNotEmpty(
                runtimeGuid,
                $"Assembly definition '{runtimeAsmdef}' must have a GUID.");

            Assert.IsTrue(
                UIWindowAssemblyValidator.TryResolveReferenceTarget(
                    runtimeAsmdef,
                    RuntimeAssemblyName,
                    out UIWindowAssemblyTarget namedTarget,
                    out string namedReferenceError),
                namedReferenceError);
            Assert.AreEqual(RuntimeAssemblyName, namedTarget.Name);

            Assert.IsTrue(
                UIWindowAssemblyValidator.TryResolveReferenceTarget(
                    runtimeAsmdef,
                    "GUID:" + runtimeGuid,
                    out UIWindowAssemblyTarget guidTarget,
                    out string guidReferenceError),
                guidReferenceError);
            Assert.AreEqual(RuntimeAssemblyName, guidTarget.Name);

            Assert.IsFalse(
                UIWindowAssemblyValidator.TryResolveReferenceTarget(
                    runtimeAsmdef,
                    "CycloneGames.UIFramework.Missing",
                    out _,
                    out string missingNameError));
            Assert.IsTrue(missingNameError.Contains("missing assembly"));
            Assert.IsFalse(
                UIWindowAssemblyValidator.TryResolveReferenceTarget(
                    runtimeAsmdef,
                    "GUID:00000000000000000000000000000000",
                    out _,
                    out string missingGuidError));
            Assert.IsTrue(missingGuidError.Contains("missing GUID"));
            UIWindowAssemblyValidator.InvalidateCache();
        }

        [Test]
        public void CreatorValidator_RejectsIncompatibleAssemblyOutputs()
        {
            UIWindowAssemblyValidator.InvalidateCache();
            Assert.IsTrue(
                UIWindowAssemblyValidator.TryResolveNamedAssembly(
                    UIWindowAssemblyRules.RuntimeAssemblyName,
                    out UIWindowAssemblyTarget runtimeAssembly,
                    out string runtimeError),
                runtimeError);

            UIWindowAssemblyTarget editorOnly = CreateAssemblyTarget(
                "Fixture.EditorOnly",
                references: new[] { UIWindowAssemblyRules.RuntimeAssemblyName },
                includePlatforms: new[] { "Editor" });
            UIWindowAssemblyTarget noEngine = CreateAssemblyTarget(
                "Fixture.NoEngine",
                references: new[] { UIWindowAssemblyRules.RuntimeAssemblyName },
                noEngineReferences: true);
            UIWindowAssemblyTarget unrelated = CreateAssemblyTarget(
                "Fixture.Unrelated");
            UIWindowAssemblyTarget conditional = CreateAssemblyTarget(
                "Fixture.Conditional",
                references: new[] { UIWindowAssemblyRules.RuntimeAssemblyName },
                hasConditionalActivation: true);
            var errors = new List<string>();

            UIWindowAssemblyRules.ValidateViewAssembly(editorOnly, runtimeAssembly, errors);
            Assert.IsTrue(errors.Exists(error => error.Contains("Editor-only")));

            errors.Clear();
            UIWindowAssemblyRules.ValidateViewAssembly(noEngine, runtimeAssembly, errors);
            Assert.IsTrue(errors.Exists(error => error.Contains("noEngineReferences=true")));

            errors.Clear();
            UIWindowAssemblyRules.ValidateViewAssembly(unrelated, runtimeAssembly, errors);
            Assert.IsTrue(errors.Exists(error => error.Contains("cannot reference")));

            errors.Clear();
            UIWindowAssemblyRules.ValidatePresenterAssembly(
                noEngine,
                runtimeAssembly,
                runtimeAssembly,
                errors);
            Assert.IsTrue(errors.Exists(error => error.Contains("cannot reference generated view assembly")));

            errors.Clear();
            UIWindowAssemblyRules.ValidateViewAssembly(
                conditional,
                runtimeAssembly,
                errors,
                IsNeverActive);
            Assert.IsTrue(errors.Exists(error => error.Contains("is not active")));

            UIWindowAssemblyValidator.InvalidateCache();
        }

        [Test]
        public void UIRootEditor_CreateLayerObjectAddsConfiguredChildAndRegistersIt()
        {
            var rootObject = new GameObject(
                "CreateLayerRoot",
                typeof(RectTransform),
                typeof(Canvas));
            rootObject.SetActive(false);
            try
            {
                UIRoot root = rootObject.AddComponent<UIRoot>();
                TestReflection.SetField(
                    root,
                    "rootCanvas",
                    rootObject.GetComponent<Canvas>());

                UILayer first = UIRootEditor.CreateLayerObject(root);
                Assert.IsNotNull(first);
                Assert.AreSame(rootObject.transform, first.transform.parent);
                Assert.AreEqual(rootObject.layer, first.gameObject.layer);
                Assert.AreEqual(
                    rootObject.transform.childCount - 1,
                    first.transform.GetSiblingIndex());
                RectTransform rectTransform = first.GetComponent<RectTransform>();
                Assert.IsNotNull(rectTransform);
                Assert.AreEqual(Vector2.zero, rectTransform.anchorMin);
                Assert.AreEqual(Vector2.one, rectTransform.anchorMax);
                Canvas canvas = first.GetComponent<Canvas>();
                Assert.IsNotNull(canvas);
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
                Assert.IsFalse(canvas.overrideSorting);
                Assert.AreEqual(0, canvas.sortingOrder);
                Assert.AreEqual(
                    AdditionalCanvasShaderChannels.None,
                    canvas.additionalShaderChannels);
                Assert.IsNotNull(first.GetComponent<GraphicRaycaster>());
                Assert.IsNull(first.Configuration);

                SerializedProperty layerList =
                    new SerializedObject(root).FindProperty("layerList");
                Assert.AreEqual(1, layerList.arraySize);
                Assert.AreSame(
                    first,
                    layerList.GetArrayElementAtIndex(0).objectReferenceValue);

                UILayer second = UIRootEditor.CreateLayerObject(root);
                Assert.AreNotEqual(first.gameObject.name, second.gameObject.name);
                Assert.AreEqual(
                    2,
                    new SerializedObject(root).FindProperty("layerList").arraySize);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rootObject);
            }
        }

        [Test]
        public void CreatorAtomicWrite_DoesNotReplaceExistingScriptOrOrphanMetadata()
        {
            string assetPath = IgnoredProbePath("__UIWindowCreatorAtomicWriteProbe.cs");
            string absolutePath = ToAbsoluteAssetPath(assetPath);
            string absoluteFolder = Path.GetDirectoryName(absolutePath);
            Assert.IsNotNull(absoluteFolder);
            Directory.CreateDirectory(absoluteFolder);
            DeleteFileIfPresent(absolutePath);
            DeleteFileIfPresent(absolutePath + ".meta");
            try
            {
                UIWindowCreatorWindow.WriteAssetText(assetPath, "first\n", false);
                Assert.AreEqual("first\n", File.ReadAllText(absolutePath));
                Assert.Throws<IOException>(
                    () => UIWindowCreatorWindow.WriteAssetText(assetPath, "second\n", false));
                Assert.AreEqual("first\n", File.ReadAllText(absolutePath));

                File.Delete(absolutePath);
                File.WriteAllText(
                    absolutePath + ".meta",
                    "fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\n",
                    new UTF8Encoding(false));
                Assert.IsFalse(
                    UIWindowCreationValidator.TryEnsureOutputAvailable(
                        assetPath,
                        ".cs",
                        out _,
                        out string collisionError));
                StringAssert.Contains("orphan metadata", collisionError);
            }
            finally
            {
                DeleteFileIfPresent(absolutePath);
                DeleteFileIfPresent(absolutePath + ".meta");
                if (Directory.Exists(absoluteFolder))
                {
                    Directory.Delete(absoluteFolder, true);
                }
            }
        }

        [Test]
        public void PendingJournalValidation_RejectsUnboundedAndInconsistentRecords()
        {
            const int prefabReference = (int)UIWindowConfiguration.PrefabSource.PrefabReference;
            Assert.IsTrue(
                UIWindowCreatorPostCompileProcessor.ValidatePendingOperationForTests(
                    "JournalWindow",
                    "Game.UI",
                    "Assets/UI/JournalWindow.prefab",
                    "Assets/UI/JournalWindow_Config.asset",
                    prefabReference,
                    0,
                    false,
                    string.Empty,
                    out string validError),
                validError);

            Assert.IsFalse(
                UIWindowCreatorPostCompileProcessor.ValidatePendingOperationForTests(
                    "JournalWindow",
                    "Game.UI",
                    "Assets/UI/../JournalWindow.prefab",
                    "Assets/UI/JournalWindow_Config.asset",
                    prefabReference,
                    0,
                    false,
                    string.Empty,
                    out _));
            Assert.IsFalse(
                UIWindowCreatorPostCompileProcessor.ValidatePendingOperationForTests(
                    "JournalWindow",
                    "Game.UI",
                    "Assets/UI/JournalWindow.prefab",
                    "Assets/UI/JournalWindow_Config.asset",
                    999,
                    0,
                    false,
                    string.Empty,
                    out _));
            Assert.IsFalse(
                UIWindowCreatorPostCompileProcessor.ValidatePendingOperationForTests(
                    new string('A', 129),
                    "Game.UI",
                    "Assets/UI/JournalWindow.prefab",
                    "Assets/UI/JournalWindow_Config.asset",
                    prefabReference,
                    101,
                    false,
                    "unexpected error",
                    out _));
        }

        [Test]
        public void PendingJournalQuarantine_MovesInvalidFileWithoutReplacingAnotherFile()
        {
            string directory = Path.Combine(
                Path.GetTempPath(),
                "CycloneGames.UIFramework.Tests",
                Guid.NewGuid().ToString("N"));
            string sourcePath = Path.Combine(directory, "Pending.json");
            Directory.CreateDirectory(directory);
            File.WriteAllText(sourcePath, "invalid", new UTF8Encoding(false));
            string quarantinePath = string.Empty;
            try
            {
                Assert.IsTrue(
                    UIWindowCreatorPostCompileProcessor.TryQuarantineFile(
                        sourcePath,
                        out quarantinePath,
                        out string error),
                    error);
                Assert.IsFalse(File.Exists(sourcePath));
                Assert.IsTrue(File.Exists(quarantinePath));
                Assert.AreEqual(directory, Path.GetDirectoryName(quarantinePath));
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        [Test]
        public void CreatorRollback_ContinuesAfterUnsafePathAndDeletesOwnedOutput()
        {
            string fixtureFolder = CreateProjectFixtureFolder(out _);
            string assetPath = fixtureFolder + "/__UIWindowCreatorRollbackProbe.asset";
            UIWindowConfiguration ownedAsset =
                ScriptableObject.CreateInstance<UIWindowConfiguration>();
            try
            {
                AssetDatabase.CreateAsset(ownedAsset, assetPath);
                string ownedGuid = AssetDatabase.AssetPathToGUID(assetPath);
                UIWindowCreatorWindow.RollbackResult result =
                    UIWindowCreatorWindow.RollbackCreatedPaths(
                        new[]
                        {
                            new UIWindowCreatorWindow.CreatedAssetRecord(assetPath, ownedGuid),
                            new UIWindowCreatorWindow.CreatedAssetRecord(
                                "Assets/../Outside.cs",
                                "11111111111111111111111111111111")
                        });

                Assert.AreEqual(2, result.AttemptedCount);
                Assert.IsFalse(result.IsComplete);
                Assert.IsNull(AssetDatabase.LoadAssetAtPath<UIWindowConfiguration>(assetPath));
                CollectionAssert.Contains(result.ResidualPaths, "Assets/../Outside.cs");
                Assert.Greater(result.Failures.Length, 0);
            }
            finally
            {
                if (ownedAsset != null && !EditorUtility.IsPersistent(ownedAsset))
                {
                    UnityEngine.Object.DestroyImmediate(ownedAsset);
                }
                DeleteProjectFixtureFolder(fixtureFolder);
            }
        }

        [Test]
        public void CreatorRollback_PreservesReplacementWhenGuidIdentityChanges()
        {
            string fixtureFolder = CreateProjectFixtureFolder(out _);
            string assetPath = fixtureFolder + "/__UIWindowCreatorRollbackReplacementProbe.asset";
            string replacementStagingPath =
                fixtureFolder + "/__UIWindowCreatorRollbackReplacementStagingProbe.asset";
            UIWindowConfiguration original =
                ScriptableObject.CreateInstance<UIWindowConfiguration>();
            UIWindowConfiguration replacement = null;
            try
            {
                AssetDatabase.CreateAsset(original, assetPath);
                string originalGuid = AssetDatabase.AssetPathToGUID(assetPath);
                var ownership =
                    new UIWindowCreatorWindow.CreatedAssetRecord(assetPath, originalGuid);

                replacement = ScriptableObject.CreateInstance<UIWindowConfiguration>();
                AssetDatabase.CreateAsset(replacement, replacementStagingPath);
                string replacementGuid = AssetDatabase.AssetPathToGUID(replacementStagingPath);
                Assert.AreNotEqual(originalGuid, replacementGuid);
                Assert.IsTrue(AssetDatabase.DeleteAsset(assetPath));
                Assert.IsEmpty(
                    AssetDatabase.MoveAsset(replacementStagingPath, assetPath),
                    "The replacement fixture must occupy the original path with its own GUID.");
                Assert.AreEqual(replacementGuid, AssetDatabase.AssetPathToGUID(assetPath));

                UIWindowCreatorWindow.RollbackResult result =
                    UIWindowCreatorWindow.RollbackCreatedPaths(new[] { ownership });

                Assert.IsFalse(result.IsComplete);
                Assert.AreEqual(
                    replacementGuid,
                    AssetDatabase.AssetPathToGUID(assetPath));
                Assert.IsNotNull(
                    AssetDatabase.LoadAssetAtPath<UIWindowConfiguration>(assetPath));
                CollectionAssert.Contains(result.ResidualPaths, assetPath);
            }
            finally
            {
                if (original != null && !EditorUtility.IsPersistent(original))
                {
                    UnityEngine.Object.DestroyImmediate(original);
                }
                if (replacement != null && !EditorUtility.IsPersistent(replacement))
                {
                    UnityEngine.Object.DestroyImmediate(replacement);
                }
                DeleteProjectFixtureFolder(fixtureFolder);
            }
        }

#if CYCLONEGAMES_HAS_TEXTMESHPRO
        [Test]
        public void TemplateProcessor_RemovesPlaceholderWindowAndUpdatesPreferredTmpTitle()
        {
            GameObject root = new GameObject(
                "Template",
                typeof(RectTransform),
                typeof(UIWindow));
            _ownedObjects.Add(root);
            GameObject titleObject = new GameObject(
                "Text (TMP)",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            titleObject.transform.SetParent(root.transform, false);
            TextMeshProUGUI title = titleObject.GetComponent<TextMeshProUGUI>();
            title.text = "Template";

            var processor = new UIWindowTemplateProcessor();
            processor.Process(root, "UIWindowInventoryWindow");

            Assert.IsNull(root.GetComponent<UIWindow>());
            Assert.AreEqual("Inventory", title.text);
        }
#endif

        [Test]
        public void CreatorTemplateInspection_RejectsNestedOrMultipleWindowAuthority()
        {
            GameObject root = new GameObject(
                "Template",
                typeof(RectTransform),
                typeof(UIWindow));
            _ownedObjects.Add(root);
            GameObject nested = new GameObject(
                "NestedWindow",
                typeof(RectTransform),
                typeof(UIWindow));
            nested.transform.SetParent(root.transform, false);

            UIWindowCreatorWindow.TemplateInspection inspection =
                UIWindowCreatorWindow.InspectTemplate(root);

            Assert.AreEqual(2, inspection.WindowComponentCount);
            Assert.IsTrue(inspection.HasRootWindowComponent);
            Assert.IsFalse(inspection.IsValid);
        }

        [Test]
        public void PerformanceAudit_ReusesBuffersAndDoesNotMutateRaycastAuthoring()
        {
            GameObject first = new GameObject("First", typeof(RectTransform));
            _ownedObjects.Add(first);
            first.AddComponent<HorizontalLayoutGroup>();
            first.AddComponent<ContentSizeFitter>();

            var images = new List<Image>(6);
            for (int i = 0; i < 6; i++)
            {
                GameObject child = new GameObject(
                    "Image" + i,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image));
                child.transform.SetParent(first.transform, false);
                Image image = child.GetComponent<Image>();
                image.raycastTarget = true;
                images.Add(image);
            }
            images[0].gameObject.AddComponent<Button>();

            var auditor = new UIPerformanceAuditUtility();
            UIPerformanceAuditUtility.AuditReport firstReport = auditor.Audit(first);

            Assert.AreEqual(6, firstReport.GraphicsCount);
            Assert.AreEqual(6, firstReport.RaycastTargetCount);
            Assert.AreEqual(5, firstReport.LikelyDecorativeRaycastTargetCount);
            Assert.AreEqual(1, firstReport.LayoutAuthorityConflictCount);
            Assert.Greater(firstReport.WarningCount, 0);
            for (int i = 0; i < images.Count; i++)
            {
                Assert.IsTrue(images[i].raycastTarget);
            }

            GameObject second = new GameObject("Second", typeof(RectTransform));
            _ownedObjects.Add(second);
            UIPerformanceAuditUtility.AuditReport secondReport = auditor.Audit(second);
            Assert.AreEqual(0, secondReport.GraphicsCount);
            Assert.AreEqual(0, secondReport.LayoutAuthorityConflictCount);
            Assert.AreEqual(0, secondReport.Issues.Count);
        }

        private static string CreateProjectFixtureFolder(out DefaultAsset folder)
        {
            string folderName =
                "__UIFrameworkTestFixture_" + Guid.NewGuid().ToString("N");
            string folderGuid = AssetDatabase.CreateFolder("Assets", folderName);
            Assert.IsFalse(
                string.IsNullOrEmpty(folderGuid),
                "Temporary project fixture folder creation failed.");
            string folderPath = AssetDatabase.GUIDToAssetPath(folderGuid);
            folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(folderPath);
            Assert.IsNotNull(folder, "Temporary project fixture folder must be importable.");
            return folderPath;
        }

        private static void DeleteProjectFixtureFolder(string folderPath)
        {
            if (!string.IsNullOrEmpty(folderPath) &&
                folderPath.StartsWith("Assets/", StringComparison.Ordinal))
            {
                AssetDatabase.DeleteAsset(folderPath);
            }
        }

        private static string IgnoredProbePath(string fileName)
        {
            return "Assets/__UIFrameworkAuthoringProbe~/" + fileName;
        }

        private static UIWindowAssemblyTarget CreateAssemblyTarget(
            string name,
            string[] references = null,
            string[] includePlatforms = null,
            string[] excludePlatforms = null,
            bool noEngineReferences = false,
            bool autoReferenced = true,
            bool hasConditionalActivation = false,
            bool isPredefined = false)
        {
            string boundaryPath = "Assets/Fixture";
            return new UIWindowAssemblyTarget(
                name,
                string.Empty,
                boundaryPath,
                boundaryPath + "/" + name + ".asmdef",
                references ?? Array.Empty<string>(),
                includePlatforms ?? Array.Empty<string>(),
                excludePlatforms ?? Array.Empty<string>(),
                hasConditionalActivation,
                autoReferenced,
                noEngineReferences,
                isPredefined);
        }

        private static bool IsNeverActive(string assemblyName)
        {
            return false;
        }

        private static void CleanupStaleProjectFixtures()
        {
            string assetsPath = Application.dataPath;
            if (!Directory.Exists(assetsPath))
            {
                return;
            }

            string[] staleFolders = Directory.GetDirectories(
                assetsPath,
                "__UIFrameworkTestFixture_*",
                SearchOption.TopDirectoryOnly);
            for (int index = 0; index < staleFolders.Length; index++)
            {
                string folderName = Path.GetFileName(staleFolders[index]);
                if (!string.IsNullOrEmpty(folderName))
                {
                    AssetDatabase.DeleteAsset("Assets/" + folderName);
                }
            }

            string probeFolder = Path.Combine(assetsPath, "__UIFrameworkAuthoringProbe~");
            if (Directory.Exists(probeFolder))
            {
                Directory.Delete(probeFolder, true);
            }
        }

        private static string ToAbsoluteAssetPath(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(
                Application.dataPath,
                assetPath.Substring("Assets/".Length).Replace('/', Path.DirectorySeparatorChar)));
        }

        private static void DeleteFileIfPresent(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
