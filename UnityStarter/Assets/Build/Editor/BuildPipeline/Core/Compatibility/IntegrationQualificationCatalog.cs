using System;
using System.IO;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [Serializable]
    public sealed class IntegrationQualificationDocument
    {
        public string documentType;
        public int schemaVersion;
        public IntegrationQualificationEntry[] entries;
    }

    [Serializable]
    public sealed class IntegrationQualificationEntry
    {
        public string contractId;
        public string unityStream;
        public string packageRelease;
        public string evidenceSha256;
    }

    // Qualification is an agent capability, not project source.
    internal static class IntegrationQualificationCatalog
    {
        internal const string DocumentType = "integration-compatibility-qualification";
        internal const int SchemaVersion = 1;
        internal const string AgentPathEnvironmentVariable =
            "BUILD_PIPELINE_QUALIFICATION_PATH";
        internal const string LocalStateRelativeDirectory =
            ".buildpipeline/compatibility";
        internal const string FileName = "qualification.json";

        private static IntegrationQualificationEntry[] entries = Array.Empty<IntegrationQualificationEntry>();
        private static bool loaded;

        internal static string ResolveCatalogPath(string projectRoot)
        {
            return ResolveCatalogPath(
                projectRoot,
                Environment.GetEnvironmentVariable(AgentPathEnvironmentVariable));
        }

        internal static string ResolveCatalogPath(
            string projectRoot,
            string agentPath)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                throw new ArgumentException(
                    "A Unity project root is required.",
                    nameof(projectRoot));
            }

            if (!string.IsNullOrWhiteSpace(agentPath))
            {
                if (!Path.IsPathRooted(agentPath))
                {
                    throw new InvalidOperationException(
                        $"{AgentPathEnvironmentVariable} must be an absolute path.");
                }

                return Path.GetFullPath(agentPath);
            }

            return Path.GetFullPath(Path.Combine(
                projectRoot,
                LocalStateRelativeDirectory,
                FileName));
        }

        internal static void Reset()
        {
            entries = Array.Empty<IntegrationQualificationEntry>();
            loaded = false;
        }

        internal static void SetForTest(params IntegrationQualificationEntry[] qualified)
        {
            entries = qualified ?? Array.Empty<IntegrationQualificationEntry>();
            loaded = true;
        }

        // Linear probe over a small project-owned table; no lookup dictionary is
        // allocated because the catalog is read at most once per build.
        internal static bool IsQualified(
            string contractId,
            string unityStream,
            string packageRelease)
        {
            EnsureLoaded();
            for (int index = 0; index < entries.Length; index++)
            {
                IntegrationQualificationEntry entry = entries[index];
                if (entry == null
                    || !string.Equals(entry.contractId, contractId, StringComparison.Ordinal)
                    || !string.Equals(entry.unityStream, unityStream, StringComparison.Ordinal)
                    || !string.Equals(entry.packageRelease, packageRelease, StringComparison.Ordinal)
                    || !IsSha256(entry.evidenceSha256))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private static void EnsureLoaded()
        {
            if (loaded)
            {
                return;
            }

            loaded = true;
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            if (string.IsNullOrEmpty(projectRoot))
            {
                return;
            }

            string path = ResolveCatalogPath(projectRoot);
            if (!File.Exists(path))
            {
                return;
            }

            var info = new FileInfo(path);
            if (info.Length > 256 * 1024)
            {
                return;
            }

            IntegrationQualificationDocument document;
            try
            {
                document = JsonUtility.FromJson<IntegrationQualificationDocument>(
                    File.ReadAllText(path));
            }
            catch (Exception)
            {
                return;
            }

            if (document == null
                || !string.Equals(document.documentType, DocumentType, StringComparison.Ordinal)
                || document.schemaVersion != SchemaVersion
                || document.entries == null)
            {
                return;
            }

            entries = document.entries;
        }

        private static bool IsSha256(string value)
        {
            if (value == null || value.Length != 64)
            {
                return false;
            }

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                bool hex = (character >= '0' && character <= '9')
                    || (character >= 'A' && character <= 'F')
                    || (character >= 'a' && character <= 'f');
                if (!hex)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
