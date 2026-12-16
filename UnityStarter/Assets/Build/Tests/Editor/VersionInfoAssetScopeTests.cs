using System;
using System.IO;
using System.Runtime.ExceptionServices;
using Build.Data;
using Build.Pipeline.Tests.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Build.Pipeline.Editor.Tests
{
    public sealed class VersionInfoAssetScopeTests
    {
        private string projectRoot;
        private string testAssetDirectory;
        private string testRootAssetPath;
        private string testRootAbsolutePath;

        [SetUp]
        public void SetUp()
        {
            projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            testAssetDirectory = BuildTestAssetPaths.GetSourceDirectory();
            testRootAssetPath = testAssetDirectory +
                "/__VersionInfoAssetScopeTests_" +
                Guid.NewGuid().ToString("N");
            testRootAbsolutePath = Path.Combine(
                projectRoot,
                testRootAssetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.Refresh(
                ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            if (AssetDatabase.IsValidFolder(testRootAssetPath))
            {
                Assert.That(
                    AssetDatabase.DeleteAsset(testRootAssetPath),
                    Is.True,
                    "Failed to remove the fixture-owned VersionInfoAssetScope test folder.");
            }

            Assert.That(Directory.Exists(testRootAbsolutePath), Is.False);
            Assert.That(File.Exists(testRootAbsolutePath + ".meta"), Is.False);
        }

        [Test]
        public void Dispose_WhenTargetAndFolderChainWereAbsent_RemovesEveryOwnedAssetAndFolder()
        {
            string nestedAssetPath = testRootAssetPath + "/Nested";
            string resourcesAssetPath = nestedAssetPath + "/Resources";
            string versionInfoAssetPath = resourcesAssetPath + "/VersionInfoData.asset";

            RunInLiveGlobalStateTransaction(() =>
            {
                VersionInfoAssetScope scope = VersionInfoAssetScope.Create(
                    versionInfoAssetPath,
                    CreateVersionContext("transient-success"));
                try
                {
                    Assert.That(File.Exists(ToAbsolutePath(versionInfoAssetPath)), Is.True);
                    Assert.That(File.Exists(ToAbsolutePath(versionInfoAssetPath) + ".meta"), Is.True);
                    Assert.That(Directory.Exists(testRootAbsolutePath), Is.True);
                    Assert.That(File.Exists(testRootAbsolutePath + ".meta"), Is.True);
                    Assert.That(Directory.Exists(ToAbsolutePath(nestedAssetPath)), Is.True);
                    Assert.That(File.Exists(ToAbsolutePath(nestedAssetPath) + ".meta"), Is.True);
                    Assert.That(Directory.Exists(ToAbsolutePath(resourcesAssetPath)), Is.True);
                    Assert.That(File.Exists(ToAbsolutePath(resourcesAssetPath) + ".meta"), Is.True);
                    VersionInfoData installed =
                        AssetDatabase.LoadAssetAtPath<VersionInfoData>(versionInfoAssetPath);
                    Assert.That(installed, Is.Not.Null);
                    Assert.That(installed.applicationVersion, Is.EqualTo("1.2.3"));
                    Assert.That(
                        installed.applicationDisplayVersion,
                        Is.EqualTo("6.0.0.8249"));
                    Assert.That(installed.contentVersion, Is.EqualTo("42"));
                    Assert.That(installed.packageVersion, Is.EqualTo("42"));
                    Assert.That(installed.sourceProvider, Is.EqualTo("test"));
                    Assert.That(installed.sourceRevision, Is.EqualTo("transient-success"));
                    Assert.That(installed.sourceBranch, Is.EqualTo("test-branch"));
                    Assert.That(installed.sourceCommitCount, Is.EqualTo("42"));
                    Assert.That(installed.sourceCommitDate, Is.EqualTo("2026-01-02T03:04:05Z"));
                    Assert.That(installed.identityOrigin, Is.EqualTo("ExplicitOverride"));
                    Assert.That(installed.buildNumber, Is.EqualTo(42));
                    Assert.That(installed.ciProvider, Is.EqualTo("TeamCity"));
                    Assert.That(installed.ciRunId, Is.EqualTo("run-123"));
                }
                finally
                {
                    scope.Dispose();
                }

                AssertOwnedGeneratedPathsAreAbsent(
                    nestedAssetPath,
                    resourcesAssetPath,
                    versionInfoAssetPath);
            });

            AssertOwnedGeneratedPathsAreAbsent(
                nestedAssetPath,
                resourcesAssetPath,
                versionInfoAssetPath);
        }

        [Test]
        public void Dispose_WhenBuildBodyThrows_RestoresExistingAssetMetaAndDirectoriesExactly()
        {
            string resourcesAssetPath = testRootAssetPath + "/Resources";
            string versionInfoAssetPath = resourcesAssetPath + "/VersionInfoData.asset";
            CreateFolder(testAssetDirectory, Path.GetFileName(testRootAssetPath));
            CreateFolder(testRootAssetPath, "Resources");

            var originalAsset = ScriptableObject.CreateInstance<VersionInfoData>();
            originalAsset.sourceProvider = "original-provider";
            originalAsset.sourceRevision = "original-source";
            originalAsset.sourceBranch = "original-source-branch";
            originalAsset.sourceCommitCount = "17";
            originalAsset.sourceCommitDate = "2026-01-02T03:04:05Z";
            originalAsset.identityOrigin = "LocalPreview";
            originalAsset.buildNumber = 9000002;
            originalAsset.buildDate = "2026-01-02T03:04:06Z";
            AssetDatabase.CreateAsset(originalAsset, versionInfoAssetPath);
            AssetDatabase.SaveAssetIfDirty(originalAsset);
            AssetDatabase.Refresh(
                ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            EditorUtility.ClearDirty(originalAsset);

            FileSnapshot originalAssetSnapshot = CaptureSnapshot(versionInfoAssetPath);
            FileSnapshot originalAssetMetaSnapshot = CaptureSnapshot(versionInfoAssetPath + ".meta");
            FileSnapshot originalRootMetaSnapshot = CaptureSnapshot(testRootAssetPath + ".meta");
            FileSnapshot originalResourcesMetaSnapshot = CaptureSnapshot(resourcesAssetPath + ".meta");

            RunInLiveGlobalStateTransaction(() =>
            {
                InvalidOperationException bodyFailure = Assert.Throws<InvalidOperationException>(() =>
                {
                    using (VersionInfoAssetScope.Create(
                               versionInfoAssetPath,
                               CreateVersionContext("transient-failure")))
                    {
                        VersionInfoData installed =
                            AssetDatabase.LoadAssetAtPath<VersionInfoData>(versionInfoAssetPath);
                        Assert.That(installed, Is.Not.Null);
                        Assert.That(installed.sourceRevision, Is.EqualTo("transient-failure"));
                        throw new InvalidOperationException("Simulated build body failure.");
                    }
                });
                Assert.That(bodyFailure.Message, Is.EqualTo("Simulated build body failure."));

                AssertSnapshot(versionInfoAssetPath, originalAssetSnapshot);
                AssertSnapshot(versionInfoAssetPath + ".meta", originalAssetMetaSnapshot);
                AssertSnapshot(testRootAssetPath + ".meta", originalRootMetaSnapshot);
                AssertSnapshot(resourcesAssetPath + ".meta", originalResourcesMetaSnapshot);
                Assert.That(Directory.Exists(testRootAbsolutePath), Is.True);
                Assert.That(Directory.Exists(ToAbsolutePath(resourcesAssetPath)), Is.True);

                VersionInfoData restored =
                    AssetDatabase.LoadAssetAtPath<VersionInfoData>(versionInfoAssetPath);
                Assert.That(restored, Is.Not.Null);
                Assert.That(restored.sourceProvider, Is.EqualTo("original-provider"));
                Assert.That(restored.sourceRevision, Is.EqualTo("original-source"));
                Assert.That(restored.identityOrigin, Is.EqualTo("LocalPreview"));
                Assert.That(restored.buildNumber, Is.EqualTo(9000002));
                Assert.That(EditorUtility.IsDirty(restored), Is.False);
            });
        }

        private void RunInLiveGlobalStateTransaction(Action body)
        {
            GlobalBuildStateTransaction transaction = BeginLiveGlobalStateTransaction();
            Exception bodyFailure = null;
            Exception cleanupFailure = null;
            try
            {
                body();
            }
            catch (Exception exception)
            {
                bodyFailure = exception;
            }

            try
            {
                transaction.RestoreVersionInfoFiles();
                transaction.ConfirmVersionInfoRestored();
                transaction.RestoreGlobalSettingsFiles();
                transaction.Complete();
            }
            catch (Exception exception)
            {
                cleanupFailure = exception;
            }

            Exception releaseFailure = transaction.Release();
            if (bodyFailure != null && cleanupFailure != null)
            {
                throw new AggregateException(
                    "The test body and live global-state cleanup both failed.",
                    bodyFailure,
                    cleanupFailure);
            }

            if (bodyFailure != null && releaseFailure != null)
            {
                throw new AggregateException(
                    "The test body and global-state lock release both failed.",
                    bodyFailure,
                    releaseFailure);
            }

            if (cleanupFailure != null && releaseFailure != null)
            {
                throw new AggregateException(
                    "Live global-state cleanup and lock release both failed.",
                    cleanupFailure,
                    releaseFailure);
            }

            if (bodyFailure != null)
            {
                ExceptionDispatchInfo.Capture(bodyFailure).Throw();
            }

            if (cleanupFailure != null)
            {
                ExceptionDispatchInfo.Capture(cleanupFailure).Throw();
            }

            if (releaseFailure != null)
            {
                ExceptionDispatchInfo.Capture(releaseFailure).Throw();
            }
        }

        private GlobalBuildStateTransaction BeginLiveGlobalStateTransaction()
        {
            GlobalBuildStateTransaction transaction =
                GlobalBuildStateTransaction.Acquire(projectRoot);
            try
            {
                BuildTarget activeTarget = EditorUserBuildSettings.activeBuildTarget;
                transaction.Begin(
                    "ProjectSettings/ProjectSettings.asset",
                    (int)activeTarget,
                    (int)activeTarget,
                    CreateOwnedPlayerSettingsState());
                transaction.BeginGlobalMutation();
                transaction.MarkEditorBuildSettingsApplied();
                GlobalBuildStateTransaction.PlayerSettingsPersistenceToken token =
                    transaction.CapturePlayerSettingsPersistenceToken();
                transaction.MarkGlobalMutationApplied(
                    token,
                    CreateOwnedPlayerSettingsState());
                return transaction;
            }
            catch (Exception operationException)
            {
                Exception releaseException = transaction.Release();
                if (releaseException != null)
                {
                    throw new AggregateException(
                        "Failed to begin the live global-state test transaction and release its lock.",
                        operationException,
                        releaseException);
                }

                throw;
            }
        }

        private static PlayerSettingsOwnedState CreateOwnedPlayerSettingsState()
        {
            EditorBuildSettingsScene[] scenes =
                EditorBuildSettings.scenes ?? Array.Empty<EditorBuildSettingsScene>();
            var sceneStates = new EditorBuildSceneState[scenes.Length];
            for (int index = 0; index < scenes.Length; index++)
            {
                sceneStates[index] = new EditorBuildSceneState(
                    scenes[index]?.path,
                    scenes[index] != null && scenes[index].enabled);
            }

            return new PlayerSettingsOwnedState(
                (int)ScriptingImplementation.Mono2x,
                "VersionInfoAssetScopeTests",
                "VersionInfoAssetScopeTests",
                "1.0.0",
                "com.example.versioninfoscope.tests",
                1,
                "1",
                EditorUserBuildSettings.exportAsGoogleAndroidProject,
                EditorUserBuildSettings.development,
                sceneStates,
                new PlayerSettingsSplashState(true, true),
                Array.Empty<string>(),
                string.Empty);
        }

        private static BuildVersionContext CreateVersionContext(string sourceRevision)
        {
            return new BuildVersionContext(
                "1.2.3",
                "42",
                "42",
                42,
                sourceRevision,
                "42",
                "test-branch",
                "2026-01-02T03:04:05Z",
                "test",
                Build.VersionControl.Editor.VersionControlWorkspaceEvidence.Unknown(
                    Build.VersionControl.Editor.VersionControlWorkspaceEvidence.MetadataUnavailable),
                BuildIdentityOrigin.ExplicitOverride,
                ciProvider: "TeamCity",
                ciRunId: "run-123",
                applicationDisplayVersion: "6.0.0.8249");
        }

        private static void CreateFolder(string parentAssetPath, string folderName)
        {
            string guid = AssetDatabase.CreateFolder(parentAssetPath, folderName);
            Assert.That(guid, Is.Not.Empty);
        }

        private string ToAbsolutePath(string assetPath)
        {
            return Path.Combine(
                projectRoot,
                assetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        private void AssertOwnedGeneratedPathsAreAbsent(
            string nestedAssetPath,
            string resourcesAssetPath,
            string versionInfoAssetPath)
        {
            Assert.That(File.Exists(ToAbsolutePath(versionInfoAssetPath)), Is.False);
            Assert.That(File.Exists(ToAbsolutePath(versionInfoAssetPath) + ".meta"), Is.False);
            Assert.That(Directory.Exists(ToAbsolutePath(resourcesAssetPath)), Is.False);
            Assert.That(File.Exists(ToAbsolutePath(resourcesAssetPath) + ".meta"), Is.False);
            Assert.That(Directory.Exists(ToAbsolutePath(nestedAssetPath)), Is.False);
            Assert.That(File.Exists(ToAbsolutePath(nestedAssetPath) + ".meta"), Is.False);
            Assert.That(Directory.Exists(testRootAbsolutePath), Is.False);
            Assert.That(File.Exists(testRootAbsolutePath + ".meta"), Is.False);
            Assert.That(
                AssetDatabase.LoadMainAssetAtPath(versionInfoAssetPath),
                Is.Null);
        }

        private FileSnapshot CaptureSnapshot(string assetPath)
        {
            string absolutePath = ToAbsolutePath(assetPath);
            return new FileSnapshot(
                File.ReadAllBytes(absolutePath),
                File.GetLastWriteTimeUtc(absolutePath),
                File.GetAttributes(absolutePath));
        }

        private void AssertSnapshot(string assetPath, FileSnapshot expected)
        {
            string absolutePath = ToAbsolutePath(assetPath);
            Assert.That(File.Exists(absolutePath), Is.True);
            Assert.That(File.ReadAllBytes(absolutePath), Is.EqualTo(expected.Bytes));
            Assert.That(File.GetLastWriteTimeUtc(absolutePath), Is.EqualTo(expected.LastWriteTimeUtc));
            Assert.That(File.GetAttributes(absolutePath), Is.EqualTo(expected.Attributes));
        }

        private sealed class FileSnapshot
        {
            public FileSnapshot(
                byte[] bytes,
                DateTime lastWriteTimeUtc,
                FileAttributes attributes)
            {
                Bytes = bytes;
                LastWriteTimeUtc = lastWriteTimeUtc;
                Attributes = attributes;
            }

            public byte[] Bytes { get; }
            public DateTime LastWriteTimeUtc { get; }
            public FileAttributes Attributes { get; }
        }
    }
}
