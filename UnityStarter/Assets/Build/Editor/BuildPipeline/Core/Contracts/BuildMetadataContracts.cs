using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using Build.Data;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Provider-owned metadata carried through a build without interpretation by
    /// the Build Core.
    /// </summary>
    public readonly struct BuildMetadataContribution
    {
        public BuildMetadataContribution(
            string providerId,
            int schemaVersion,
            string payload)
        {
            if (string.IsNullOrWhiteSpace(providerId)
                || !string.Equals(
                    providerId,
                    providerId.Trim(),
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Build metadata provider id is required and may not have surrounding whitespace.",
                    nameof(providerId));
            }

            BuildIdentityPolicy.ValidateBuildIdentifier(
                providerId,
                "Build metadata provider id");
            if (schemaVersion <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(schemaVersion),
                    schemaVersion,
                    "Build metadata schema version must be positive.");
            }

            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            int payloadBytes = Encoding.UTF8.GetByteCount(payload);
            if (payloadBytes > BuildMetadataPolicy.MaximumPayloadUtf8Bytes)
            {
                throw new ArgumentException(
                    $"Build metadata payload exceeds the {BuildMetadataPolicy.MaximumPayloadUtf8Bytes}-byte limit.",
                    nameof(payload));
            }

            ProviderId = providerId;
            SchemaVersion = schemaVersion;
            Payload = payload;
        }

        public string ProviderId { get; }
        public int SchemaVersion { get; }
        public string Payload { get; }
    }

    internal static class BuildMetadataPolicy
    {
        internal const int MaximumContributionCount = 16;
        internal const int MaximumPayloadUtf8Bytes = 16 * 1024;
        internal const int MaximumTotalPayloadUtf8Bytes = 64 * 1024;
        internal const string RuntimeAssetFileName =
            Build.Data.PlayerBuildMetadataData.DefaultFileName + ".asset";

        internal static BuildMetadataSnapshot Freeze(
            string buildInstanceId,
            long buildNumber,
            BuildTarget target,
            ScriptingImplementation scriptingBackend,
            string unityVersion,
            string versionInfoAssetPath,
            IReadOnlyList<BuildMetadataContribution> source)
        {
            if (string.IsNullOrWhiteSpace(buildInstanceId)
                || !string.Equals(
                    buildInstanceId,
                    buildInstanceId.Trim(),
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Build metadata instance id is required.",
                    nameof(buildInstanceId));
            }

            if (buildNumber <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(buildNumber),
                    buildNumber,
                    "Build metadata build number must be positive.");
            }

            if (string.IsNullOrWhiteSpace(unityVersion)
                || !string.Equals(
                    unityVersion,
                    unityVersion.Trim(),
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Build metadata Unity version is required.",
                    nameof(unityVersion));
            }

            string runtimeAssetPath =
                ResolveRuntimeAssetPath(versionInfoAssetPath);
            int count = source?.Count ?? 0;
            if (count > MaximumContributionCount)
            {
                throw new InvalidOperationException(
                    $"A build may contain at most {MaximumContributionCount} build metadata contributions.");
            }

            var ordered = new BuildMetadataContribution[count];
            var providerIds = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            long totalPayloadBytes = 0;
            for (int index = 0; index < count; index++)
            {
                BuildMetadataContribution contribution = source[index];
                if (string.IsNullOrWhiteSpace(contribution.ProviderId))
                {
                    throw new InvalidOperationException(
                        $"Build metadata contribution at index {index} has no provider id.");
                }

                if (!providerIds.Add(contribution.ProviderId))
                {
                    throw new InvalidOperationException(
                        $"Build metadata provider '{contribution.ProviderId}' was registered more than once.");
                }

                totalPayloadBytes += Encoding.UTF8.GetByteCount(
                    contribution.Payload);
                if (totalPayloadBytes > MaximumTotalPayloadUtf8Bytes)
                {
                    throw new InvalidOperationException(
                        $"Build metadata payload exceeds the {MaximumTotalPayloadUtf8Bytes}-byte total limit.");
                }

                ordered[index] = contribution;
            }

            Array.Sort(
                ordered,
                (left, right) => string.Compare(
                    left.ProviderId,
                    right.ProviderId,
                    StringComparison.Ordinal));
            return new BuildMetadataSnapshot(
                buildInstanceId,
                buildNumber,
                target.ToString(),
                scriptingBackend.ToString(),
                unityVersion,
                runtimeAssetPath,
                new ReadOnlyCollection<BuildMetadataContribution>(ordered));
        }

        internal static string ResolveRuntimeAssetPath(
            string versionInfoAssetPath)
        {
            try
            {
                RuntimeVersionInfoPathPolicy.Validate(versionInfoAssetPath);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException(
                    "VersionInfoData path must contain an exact Resources directory below Assets.",
                    exception);
            }

            string parent = versionInfoAssetPath.Substring(
                0,
                versionInfoAssetPath.LastIndexOf('/'));
            string runtimeAssetPath =
                parent + "/" + RuntimeAssetFileName;
            if (string.Equals(
                    runtimeAssetPath,
                    versionInfoAssetPath,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "VersionInfoData path collides with the reserved Player metadata asset path.");
            }

            return runtimeAssetPath;
        }
    }

    internal sealed class BuildMetadataSnapshot
    {
        internal BuildMetadataSnapshot(
            string buildInstanceId,
            long buildNumber,
            string target,
            string scriptingBackend,
            string unityVersion,
            string runtimeAssetPath,
            IReadOnlyList<BuildMetadataContribution> contributions)
        {
            BuildInstanceId = buildInstanceId
                ?? throw new ArgumentNullException(nameof(buildInstanceId));
            BuildNumber = buildNumber;
            Target = target ?? throw new ArgumentNullException(nameof(target));
            ScriptingBackend = scriptingBackend
                ?? throw new ArgumentNullException(nameof(scriptingBackend));
            UnityVersion = unityVersion
                ?? throw new ArgumentNullException(nameof(unityVersion));
            RuntimeAssetPath = runtimeAssetPath
                ?? throw new ArgumentNullException(nameof(runtimeAssetPath));
            Contributions = contributions
                ?? throw new ArgumentNullException(nameof(contributions));
        }

        internal string BuildInstanceId { get; }
        internal long BuildNumber { get; }
        internal string Target { get; }
        internal string ScriptingBackend { get; }
        internal string UnityVersion { get; }
        internal string RuntimeAssetPath { get; }
        internal IReadOnlyList<BuildMetadataContribution> Contributions { get; }
    }

    internal sealed class BuildMetadataAssetScope : IDisposable
    {
        private readonly string assetPath;
        private readonly string absolutePath;
        private bool disposed;

        private BuildMetadataAssetScope(string assetPath)
        {
            this.assetPath = assetPath;
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            absolutePath = Path.GetFullPath(
                Path.Combine(projectRoot, assetPath));
        }

        internal static BuildMetadataAssetScope Create(
            BuildMetadataSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            string assetPath = snapshot.RuntimeAssetPath;
            var scope = new BuildMetadataAssetScope(assetPath);
            PlayerBuildMetadataData existing =
                AssetDatabase.LoadMainAssetAtPath(assetPath)
                    as PlayerBuildMetadataData;
            if (existing != null && existing.transientGenerated)
            {
                if (!AssetDatabase.DeleteAsset(assetPath))
                {
                    throw new IOException(
                        $"Failed to remove stale generated Player metadata: '{assetPath}'.");
                }

                AssetDatabase.Refresh(
                    ImportAssetOptions.ForceUpdate |
                    ImportAssetOptions.ForceSynchronousImport);
            }

            if (File.Exists(scope.absolutePath)
                || File.Exists(scope.absolutePath + ".meta")
                || AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
            {
                throw new InvalidOperationException(
                    $"The reserved Player build metadata path already exists: '{assetPath}'. " +
                    "Remove the stale generated asset before retrying.");
            }

            var data = ScriptableObject.CreateInstance<PlayerBuildMetadataData>();
            try
            {
                data.name = Path.GetFileNameWithoutExtension(assetPath);
                data.schemaVersion = PlayerBuildMetadataData.CurrentSchemaVersion;
                data.transientGenerated = true;
                data.buildInstanceId = snapshot.BuildInstanceId;
                data.buildNumber = snapshot.BuildNumber;
                data.target = snapshot.Target;
                data.scriptingBackend = snapshot.ScriptingBackend;
                data.unityVersion = snapshot.UnityVersion;
                data.contributions = CreateRuntimeContributions(snapshot);
                AssetDatabase.CreateAsset(data, assetPath);
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssetIfDirty(data);
                AssetDatabase.Refresh(
                    ImportAssetOptions.ForceUpdate |
                    ImportAssetOptions.ForceSynchronousImport);

                PlayerBuildMetadataData installed =
                    AssetDatabase.LoadAssetAtPath<PlayerBuildMetadataData>(
                        assetPath);
                if (installed == null)
                {
                    throw new InvalidOperationException(
                        $"Runtime Player metadata could not be loaded from '{assetPath}'.");
                }

                ValidateInstalled(installed, snapshot);
                return scope;
            }
            catch
            {
                TryDelete(scope);
                if (AssetDatabase.LoadMainAssetAtPath(assetPath) == null
                    && data != null)
                {
                    UnityEngine.Object.DestroyImmediate(data);
                }

                throw;
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null
                && !AssetDatabase.DeleteAsset(assetPath))
            {
                throw new IOException(
                    $"Failed to remove transient Player build metadata asset: '{assetPath}'.");
            }

            AssetDatabase.Refresh(
                ImportAssetOptions.ForceUpdate |
                ImportAssetOptions.ForceSynchronousImport);
            if (File.Exists(absolutePath)
                || File.Exists(absolutePath + ".meta")
                || AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
            {
                throw new IOException(
                    $"Transient Player build metadata still exists after cleanup: '{assetPath}'.");
            }
        }

        private static PlayerBuildMetadataContribution[]
            CreateRuntimeContributions(BuildMetadataSnapshot snapshot)
        {
            var contributions =
                new PlayerBuildMetadataContribution[
                    snapshot.Contributions.Count];
            for (int index = 0; index < contributions.Length; index++)
            {
                BuildMetadataContribution source =
                    snapshot.Contributions[index];
                contributions[index] =
                    new PlayerBuildMetadataContribution
                    {
                        providerId = source.ProviderId,
                        schemaVersion = source.SchemaVersion,
                        payload = source.Payload
                    };
            }

            return contributions;
        }

        private static void ValidateInstalled(
            PlayerBuildMetadataData installed,
            BuildMetadataSnapshot snapshot)
        {
            if (installed.schemaVersion
                    != PlayerBuildMetadataData.CurrentSchemaVersion
                || !string.Equals(
                    installed.buildInstanceId,
                    snapshot.BuildInstanceId,
                    StringComparison.Ordinal)
                || !installed.transientGenerated
                || installed.buildNumber != snapshot.BuildNumber
                || !string.Equals(
                    installed.target,
                    snapshot.Target,
                    StringComparison.Ordinal)
                || !string.Equals(
                    installed.scriptingBackend,
                    snapshot.ScriptingBackend,
                    StringComparison.Ordinal)
                || !string.Equals(
                    installed.unityVersion,
                    snapshot.UnityVersion,
                    StringComparison.Ordinal)
                || installed.contributions == null
                || installed.contributions.Length
                    != snapshot.Contributions.Count)
            {
                throw new InvalidOperationException(
                    "Installed Player build metadata does not match the frozen contribution snapshot.");
            }

            for (int index = 0;
                 index < snapshot.Contributions.Count;
                 index++)
            {
                BuildMetadataContribution expected =
                    snapshot.Contributions[index];
                PlayerBuildMetadataContribution actual =
                    installed.contributions[index];
                if (actual == null
                    || !string.Equals(
                        actual.providerId,
                        expected.ProviderId,
                        StringComparison.Ordinal)
                    || actual.schemaVersion != expected.SchemaVersion
                    || !string.Equals(
                        actual.payload,
                        expected.Payload,
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Installed Player build metadata contribution '{expected.ProviderId}' was altered.");
                }
            }
        }

        private static void TryDelete(BuildMetadataAssetScope scope)
        {
            try
            {
                if (AssetDatabase.LoadMainAssetAtPath(scope.assetPath) != null)
                {
                    AssetDatabase.DeleteAsset(scope.assetPath);
                }

                AssetDatabase.Refresh(
                    ImportAssetOptions.ForceUpdate |
                    ImportAssetOptions.ForceSynchronousImport);
            }
            catch
            {
                // Preserve the original creation exception.
            }
        }
    }
}
