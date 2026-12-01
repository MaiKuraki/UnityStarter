using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [Serializable]
    public sealed class IntegrationCompatibilityEvidenceDocument
    {
        public string documentType;
        public int schemaVersion;
        public string capturedUtc;
        public string unityVersion;
        public string aggregateFingerprint;
        public string checksum;
        public IntegrationCompatibilityEvidenceEntry[] decisions;
    }

    [Serializable]
    public sealed class IntegrationCompatibilityEvidenceEntry
    {
        public string probeId;
        public string contractId;
        public string ruleId;
        public string policy;
        public string qualification;
        public string reason;
        public string fingerprint;
        public string unityVersion;
        public string unityStream;
        public string activeBuildTarget;
        public string packageName;
        public string packageVersion;
        public string packageSource;
        public string capabilities;
        public bool packageRegistered;
        public bool vendorEditorApiPresent;
        public bool allowsStateMutation;
    }

    public static class IntegrationCompatibilityEvidenceStore
    {
        public const string DocumentType = "integration-compatibility-decisions";
        public const int SchemaVersion = 1;
        public const string StateRelativeDirectory = ".buildpipeline/compatibility";
        public const string FileName = "active.json";

        private const int MaximumDocumentBytes = 256 * 1024;
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        // Serialize once, archive by run id, then publish the
        // same bytes as the active pointer. Readers never see a partial document.
        public static string Write(
            string projectRoot,
            IReadOnlyList<IntegrationCompatibilityDecision> decisions,
            string runId = null)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                throw new ArgumentException("A project root is required.", nameof(projectRoot));
            }

            if (decisions == null)
            {
                throw new ArgumentNullException(nameof(decisions));
            }

            string directory = Path.Combine(projectRoot, StateRelativeDirectory);
            Directory.CreateDirectory(directory);
            string archiveName = string.IsNullOrEmpty(runId)
                ? FileName
                : ValidateRunId(runId) + ".json";
            string finalPath = Path.Combine(directory, archiveName);
            string temporaryPath = finalPath + ".tmp";

            var entries = new IntegrationCompatibilityEvidenceEntry[decisions.Count];
            var fingerprints = new List<string>(decisions.Count);
            for (int index = 0; index < decisions.Count; index++)
            {
                IntegrationCompatibilityDecision decision = decisions[index];
                if (decision == null)
                {
                    throw new ArgumentException(
                        "The compatibility decision list contains a null entry.",
                        nameof(decisions));
                }

                IntegrationCapabilityEvidence evidence = decision.Evidence;
                entries[index] = new IntegrationCompatibilityEvidenceEntry
                {
                    probeId = decision.ProbeId,
                    contractId = decision.ContractId,
                    ruleId = decision.RuleId,
                    policy = decision.Policy.ToString(),
                    qualification = decision.Qualification.ToString(),
                    reason = decision.Reason,
                    fingerprint = decision.Fingerprint,
                    unityVersion = evidence.UnityVersion,
                    unityStream = evidence.UnityStream,
                    activeBuildTarget = evidence.ActiveBuildTarget,
                    packageName = evidence.PackageName,
                    packageVersion = evidence.PackageVersion,
                    packageSource = evidence.PackageSource,
                    capabilities = string.Join(",", evidence.Capabilities ?? Array.Empty<string>()),
                    packageRegistered = evidence.PackageRegistered,
                    vendorEditorApiPresent = evidence.VendorEditorApiPresent,
                    allowsStateMutation = decision.AllowsStateMutation
                };
                fingerprints.Add(decision.Fingerprint);
            }

            fingerprints.Sort(StringComparer.Ordinal);
            var document = new IntegrationCompatibilityEvidenceDocument
            {
                documentType = DocumentType,
                schemaVersion = SchemaVersion,
                capturedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                unityVersion = Application.unityVersion ?? string.Empty,
                aggregateFingerprint = ComputeSha256(string.Join("\n", fingerprints)),
                decisions = entries
            };
            document.checksum = ComputeChecksum(document);

            byte[] bytes = StrictUtf8.GetBytes(JsonUtility.ToJson(document, prettyPrint: true));
            if (bytes.Length > MaximumDocumentBytes)
            {
                throw new IOException(
                    "Integration compatibility evidence exceeds the bounded document size.");
            }

            using (var stream = new FileStream(
                       temporaryPath,
                       FileMode.Create,
                       FileAccess.Write,
                       FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            File.Copy(temporaryPath, finalPath, overwrite: true);
            if (!string.Equals(archiveName, FileName, StringComparison.Ordinal))
            {
                File.Copy(temporaryPath, Path.Combine(directory, FileName), overwrite: true);
            }

            File.Delete(temporaryPath);
            return StateRelativeDirectory + "/" + archiveName;
        }

        private static string ValidateRunId(string runId)
        {
            for (int index = 0; index < runId.Length; index++)
            {
                char character = runId[index];
                bool allowed = (character >= 'a' && character <= 'z')
                    || (character >= 'A' && character <= 'Z')
                    || (character >= '0' && character <= '9')
                    || character == '-'
                    || character == '_';
                if (!allowed)
                {
                    throw new ArgumentException(
                        "A run id may contain only ASCII letters, digits, '-' and '_'.",
                        nameof(runId));
                }
            }

            return runId;
        }

        public static IntegrationCompatibilityEvidenceDocument Read(
            string projectRoot,
            string runId = null)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                throw new ArgumentException("A project root is required.", nameof(projectRoot));
            }

            string name = string.IsNullOrEmpty(runId)
                ? FileName
                : ValidateRunId(runId) + ".json";
            string path = Path.Combine(projectRoot, StateRelativeDirectory, name);
            if (!File.Exists(path))
            {
                return null;
            }

            var info = new FileInfo(path);
            if (info.Length > MaximumDocumentBytes)
            {
                throw new InvalidDataException(
                    "Integration compatibility evidence exceeds the bounded document size.");
            }

            string json = File.ReadAllText(path, StrictUtf8);
            IntegrationCompatibilityEvidenceDocument document =
                JsonUtility.FromJson<IntegrationCompatibilityEvidenceDocument>(json);
            Validate(document);
            return document;
        }

        public static void Validate(IntegrationCompatibilityEvidenceDocument document)
        {
            if (document == null
                || !string.Equals(document.documentType, DocumentType, StringComparison.Ordinal)
                || document.schemaVersion != SchemaVersion
                || document.decisions == null
                || string.IsNullOrWhiteSpace(document.aggregateFingerprint)
                || string.IsNullOrWhiteSpace(document.checksum))
            {
                throw new InvalidDataException(
                    "Integration compatibility evidence header is invalid.");
            }

            string checksum = document.checksum;
            document.checksum = string.Empty;
            string computed = ComputeChecksum(document);
            document.checksum = checksum;
            if (!string.Equals(checksum, computed, StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "Integration compatibility evidence checksum does not match its payload.");
            }

            for (int index = 0; index < document.decisions.Length; index++)
            {
                IntegrationCompatibilityEvidenceEntry entry = document.decisions[index];
                if (entry == null
                    || string.IsNullOrWhiteSpace(entry.probeId)
                    || string.IsNullOrWhiteSpace(entry.contractId)
                    || string.IsNullOrWhiteSpace(entry.ruleId)
                    || string.IsNullOrWhiteSpace(entry.fingerprint)
                    || string.IsNullOrWhiteSpace(entry.policy)
                    || !Enum.TryParse(
                        entry.policy,
                        out IntegrationCompatibilityPolicy policy)
                    || !Enum.IsDefined(typeof(IntegrationCompatibilityPolicy), policy))
                {
                    throw new InvalidDataException(
                        $"Integration compatibility evidence decision {index} is invalid.");
                }

                if (entry.allowsStateMutation
                    && policy != IntegrationCompatibilityPolicy.Active)
                {
                    throw new InvalidDataException(
                        $"Integration compatibility evidence decision {index} claims state " +
                        "mutation without an Active policy.");
                }
            }
        }

        // The checksum covers the canonical payload and excludes its own field.
        private static string ComputeChecksum(IntegrationCompatibilityEvidenceDocument document)
        {
            var builder = new StringBuilder();
            builder.Append(document.documentType).Append('\n');
            builder.Append(document.schemaVersion).Append('\n');
            builder.Append(document.capturedUtc).Append('\n');
            builder.Append(document.unityVersion).Append('\n');
            builder.Append(document.aggregateFingerprint).Append('\n');
            IntegrationCompatibilityEvidenceEntry[] entries =
                document.decisions ?? Array.Empty<IntegrationCompatibilityEvidenceEntry>();
            for (int index = 0; index < entries.Length; index++)
            {
                IntegrationCompatibilityEvidenceEntry entry = entries[index];
                if (entry == null)
                {
                    builder.Append("<null>\n");
                    continue;
                }

                builder.Append(entry.probeId).Append('|')
                    .Append(entry.contractId).Append('|')
                    .Append(entry.ruleId).Append('|')
                    .Append(entry.policy).Append('|')
                    .Append(entry.qualification).Append('|')
                    .Append(entry.reason).Append('|')
                    .Append(entry.fingerprint).Append('|')
                    .Append(entry.unityVersion).Append('|')
                    .Append(entry.unityStream).Append('|')
                    .Append(entry.activeBuildTarget).Append('|')
                    .Append(entry.packageName).Append('|')
                    .Append(entry.packageVersion).Append('|')
                    .Append(entry.packageSource).Append('|')
                    .Append(entry.capabilities).Append('|')
                    .Append(entry.packageRegistered ? '1' : '0').Append('|')
                    .Append(entry.vendorEditorApiPresent ? '1' : '0').Append('|')
                    .Append(entry.allowsStateMutation ? '1' : '0').Append('\n');
            }

            return ComputeSha256(builder.ToString());
        }

        private static string ComputeSha256(string value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(StrictUtf8.GetBytes(value ?? string.Empty));
                var builder = new StringBuilder(hash.Length * 2);
                for (int index = 0; index < hash.Length; index++)
                {
                    builder.Append(hash[index].ToString("x2", CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }
    }
}
