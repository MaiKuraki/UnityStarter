using System;

namespace Build.Pipeline.Editor
{
    internal static class BuildResultManifestFormat
    {
        internal const string DocumentType = "build-result";
        internal const string StartedDocumentType = "build-run-started";

        [Serializable]
        internal sealed class Document
        {
            public string documentType;
            public string operation;
            public string runId;
            public bool succeeded;
            public bool partial;
            public string startedUtc;
            public string finishedUtc;
            public string unityVersion;
            public string target;
            public string namedBuildTarget;
            public string scriptingBackend;
            public bool debugBuild;
            public string buildPurpose;
            public bool releaseBaselinePolicyEligible;
            public bool deleteDebugFiles;
            public bool exportAndroidProject;
            public bool allowExternalOutput;
            public bool outputIsFolder;
            public string applicationVersion;
            public string applicationDisplayVersion;
            public string contentVersion;
            public string packageVersion;
            public BuildIdentityEntry detectedIdentity;
            public BuildIdentityEntry effectiveIdentity;
            public string identityOrigin;
            public CiIdentityEntry ciIdentity;
            public SourceWorkspaceEntry sourceWorkspace;
            public string integrationQualificationPolicy;
            public IntegrationCompatibilityEntry[] integrations;
            public string buildRoot;
            public string outputPath;
            public string outputDirectory;
            public string versionInfoAssetPath;
            public string[] buildScenePaths;
            public string cheatBuildMode;
            public bool cheatEnabled;
            public DefinesEntry defines;
            public BaselineEntry[] baseline;
            public BuildMetadataEntry buildMetadata;
            public string playerExtensionFingerprint;
            public string failure;
            public string[] nonFatalFailures;
            public RecipeInvocationEntry[] recipeInvocations;
            public StepEntry[] steps;
            public ContentEntry[] content;
        }

        [Serializable]
        internal sealed class RecipeInvocationEntry
        {
            public int order;
            public string invocationId;
            public string stepTypeId;
            public string incrementality;
            public DependencyEntry[] dependencies;
            public bool hasConfiguration;
            public string configurationAssetPath;
            public string configurationAssetGuid;
            public string configurationLocalFileId;
            public string configurationType;
            public string configurationAssetSha256;
            public string configurationDependencyHash;
            public int configurationDependencyCount;
            public string validationError;
        }

        /// <summary>
        /// Summarizes the run-scoped scripting define set. Only the ordered digest
        /// is recorded so evidence never carries symbol text authored elsewhere.
        /// </summary>
        [Serializable]
        internal sealed class DefinesEntry
        {
            public int count;
            public string orderedSha256;
            public bool cheatSymbolPresent;
        }

        [Serializable]
        internal sealed class BaselineEntry
        {
            public string key;
            public string compatibilityHash;
            public string decision;
            public string reason;
        }

        [Serializable]
        internal sealed class BuildMetadataEntry
        {
            public int schemaVersion;
            public string runtimeAssetPath;
            public string buildInstanceId;
            public long buildNumber;
            public string target;
            public string scriptingBackend;
            public string unityVersion;
            public ProviderMetadataEntry[] contributions;
        }

        [Serializable]
        internal sealed class ProviderMetadataEntry
        {
            public string providerId;
            public int schemaVersion;
            public string payload;
        }

        [Serializable]
        internal sealed class StepEntry
        {
            public string invocationId;
            public string stepTypeId;
            public string status;
            public double durationSeconds;
            public string message;
        }

        [Serializable]
        internal sealed class ContentEntry
        {
            public string invocationId;
            public bool succeeded;
            public string providerId;
            public string packageName;
            public string packageVersion;
            public string failedTask;
            public string errorInfo;
            public string errorStack;
            public string outputPackageDirectory;
            public string bundledPackageDirectory;
            public string reportPath;
            public string[] artifacts;
            public string[] warnings;
        }

        [Serializable]
        internal sealed class DependencyEntry
        {
            public string invocationId;
            public string mode;
        }

        [Serializable]
        internal sealed class BuildIdentityEntry
        {
            public bool hasBuildNumber;
            public long buildNumber;
            public string sourceProvider;
            public string sourceRevision;
            public string sourceBranch;
            public string sourceCommitCount;
            public string sourceCommitDate;
        }

        [Serializable]
        internal sealed class CiIdentityEntry
        {
            public string provider;
            public string runId;
        }

        [Serializable]
        internal sealed class SourceWorkspaceEntry
        {
            public string policy;
            public bool required;
            public string overallStatus;
            public string failureCode;
            public WorkspaceComponentEntry trackedChanges;
            public WorkspaceComponentEntry untrackedChanges;
            public WorkspaceComponentEntry submodules;
            public WorkspaceComponentEntry gitLfs;
        }

        [Serializable]
        internal sealed class WorkspaceComponentEntry
        {
            public string status;
            public bool hasChangeCount;
            public int changeCount;
        }

        [Serializable]
        internal sealed class IntegrationCompatibilityEntry
        {
            public string probeId;
            public string contractId;
            public string ruleId;
            public string policy;
            public string qualification;
            public bool batchMode;
            public bool guardEnabled;
            public string packageName;
            public string packageVersion;
            public string packageSource;
            public string reason;
            public string fingerprint;
        }
    }
}
