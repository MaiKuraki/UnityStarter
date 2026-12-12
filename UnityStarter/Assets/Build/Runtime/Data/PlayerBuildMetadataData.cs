using System;
using UnityEngine;

namespace Build.Data
{
    /// <summary>
    /// Generated Player metadata. Provider payloads are opaque to the Build Core.
    /// </summary>
    public sealed class PlayerBuildMetadataData : ScriptableObject
    {
        public const int CurrentSchemaVersion = 1;
        public const string DefaultFileName = "PlayerBuildMetadata";

        [Tooltip("Schema version for the generic metadata envelope.")]
        public int schemaVersion = CurrentSchemaVersion;

        [Tooltip("Marks this asset as Build-generated so an interrupted run can be recovered safely.")]
        public bool transientGenerated = true;

        [Tooltip("Unique identity for the build run that produced this asset.")]
        public string buildInstanceId;

        [Tooltip("Native build number resolved for the build.")]
        public long buildNumber;

        [Tooltip("Unity BuildTarget used for the Player build.")]
        public string target;

        [Tooltip("Unity scripting backend used for the Player build.")]
        public string scriptingBackend;

        [Tooltip("Unity Editor version used for the Player build.")]
        public string unityVersion;

        [Tooltip("Opaque provider contributions frozen before the Player build.")]
        public PlayerBuildMetadataContribution[] contributions =
            Array.Empty<PlayerBuildMetadataContribution>();

        public bool TryGetContribution(
            string providerId,
            out PlayerBuildMetadataContribution contribution)
        {
            contribution = null;
            if (string.IsNullOrWhiteSpace(providerId) || contributions == null)
            {
                return false;
            }

            string normalized = providerId.Trim();
            for (int index = 0; index < contributions.Length; index++)
            {
                PlayerBuildMetadataContribution candidate =
                    contributions[index];
                if (candidate != null
                    && string.Equals(
                        candidate.providerId,
                        normalized,
                        StringComparison.OrdinalIgnoreCase))
                {
                    contribution = candidate;
                    return true;
                }
            }

            return false;
        }
    }

    [Serializable]
    public sealed class PlayerBuildMetadataContribution
    {
        [Tooltip("Stable provider id owned by the integration.")]
        public string providerId;

        [Tooltip("Provider-owned payload schema version.")]
        public int schemaVersion;

        [Tooltip("Opaque provider-owned metadata text.")]
        public string payload;
    }
}
