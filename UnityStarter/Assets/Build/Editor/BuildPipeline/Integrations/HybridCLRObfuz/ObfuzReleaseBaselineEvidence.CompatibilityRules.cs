using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    internal static partial class ObfuzReleaseBaselineEvidence
    {
        private interface ICompatibilityRule
        {
            void Capture(
                ObfuzReleaseBaselineEvidenceInput input,
                string projectRoot,
                ICollection<HybridCLRReleaseBaselineEvidenceEntry> entries,
                ICollection<string> requiredKinds);

            void ValidateInput(
                HybridCLRReleaseBaselineProviderEvidence evidence);

            void ValidateIncremental(
                CompatibilityValidationContext context,
                HybridCLRReleaseBaselineProviderEvidence evidence);
        }

        private sealed class CompatibilityValidationContext
        {
            internal CompatibilityValidationContext(
                string projectRoot,
                string methodBridgePath,
                string aotGenericReferencesPath)
            {
                ProjectRoot = projectRoot;
                MethodBridgePath = methodBridgePath;
                AOTGenericReferencesPath = aotGenericReferencesPath;
            }

            internal string ProjectRoot { get; }
            internal string MethodBridgePath { get; }
            internal string AOTGenericReferencesPath { get; }
        }

        private sealed class MethodBridgeCompatibilityRule :
            ICompatibilityRule
        {
            public void Capture(
                ObfuzReleaseBaselineEvidenceInput input,
                string projectRoot,
                ICollection<HybridCLRReleaseBaselineEvidenceEntry> entries,
                ICollection<string> requiredKinds)
            {
                AddCompatibilityFileEntry(
                    entries,
                    projectRoot,
                    input.MethodBridgePath,
                    MethodBridgeKind,
                    "HybridCLR MethodBridge");
                requiredKinds.Add(MethodBridgeKind);
            }

            public void ValidateInput(
                HybridCLRReleaseBaselineProviderEvidence evidence)
            {
                RequireEvidenceEntry(evidence, MethodBridgeKind, null);
            }

            public void ValidateIncremental(
                CompatibilityValidationContext context,
                HybridCLRReleaseBaselineProviderEvidence evidence)
            {
                ValidateGeneratedFingerprint(
                    evidence,
                    context.ProjectRoot,
                    MethodBridgeKind,
                    context.MethodBridgePath,
                    "HybridCLR MethodBridge");
            }
        }

        private sealed class AOTReferenceCompatibilityRule :
            ICompatibilityRule
        {
            public void Capture(
                ObfuzReleaseBaselineEvidenceInput input,
                string projectRoot,
                ICollection<HybridCLRReleaseBaselineEvidenceEntry> entries,
                ICollection<string> requiredKinds)
            {
                AddCompatibilityFileEntry(
                    entries,
                    projectRoot,
                    input.AOTGenericReferencesPath,
                    AOTGenericReferencesKind,
                    "HybridCLR AOTGenericReferences");
                HybridCLRObfuzAOTReferenceInventory.CaptureEntries(
                    entries,
                    requiredKinds,
                    projectRoot,
                    input.AOTGenericReferencesPath);
                requiredKinds.Add(AOTGenericReferencesKind);
            }

            public void ValidateInput(
                HybridCLRReleaseBaselineProviderEvidence evidence)
            {
                RequireEvidenceEntry(
                    evidence,
                    AOTGenericReferencesKind,
                    null);
                RequireEvidenceEntry(
                    evidence,
                    AOTReferenceInventoryKind,
                    null);
            }

            public void ValidateIncremental(
                CompatibilityValidationContext context,
                HybridCLRReleaseBaselineProviderEvidence evidence)
            {
                HybridCLRObfuzAOTReferenceInventory.ValidateCompatibility(
                    evidence,
                    context.ProjectRoot,
                    context.AOTGenericReferencesPath);
            }
        }

        private static IReadOnlyList<ICompatibilityRule>
            CreateCompatibilityRules()
        {
            return new ICompatibilityRule[]
            {
                new MethodBridgeCompatibilityRule(),
                new AOTReferenceCompatibilityRule()
            };
        }

        private static void AddCompatibilityFileEntry(
            ICollection<HybridCLRReleaseBaselineEvidenceEntry> entries,
            string projectRoot,
            string path,
            string kind,
            string displayName)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new FileNotFoundException(
                    $"{displayName} output path is empty.");
            }

            string readable = BuildPathPolicy.EnsureSafeReadableFile(
                Path.GetFullPath(projectRoot),
                Path.GetFullPath(path));
            HybridCLRReleaseBaselineStore.RejectReparsePoint(
                readable,
                displayName);
            var info = new FileInfo(readable);
            if (info.Length <= 0
                || info.Length
                > HybridCLRReleaseBaselineStore.MaximumProviderEvidenceArtifactBytes)
            {
                throw new InvalidDataException(
                    $"{displayName} is outside the allowed baseline evidence size range.");
            }

            AddFileEntry(
                entries,
                kind,
                ToProjectRelativePath(
                    projectRoot,
                    readable,
                    displayName),
                info.Length,
                HybridCLRReleaseBaselineStore.ComputeFileSha256(readable));
        }

        private static void ValidateGeneratedFingerprint(
            HybridCLRReleaseBaselineProviderEvidence evidence,
            string projectRoot,
            string kind,
            string path,
            string displayName)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new FileNotFoundException(
                    $"{displayName} output path is empty.");
            }

            string fullPath = Path.GetFullPath(path);
            string readable = BuildPathPolicy.EnsureSafeReadableFile(
                projectRoot,
                fullPath);
            HybridCLRReleaseBaselineStore.RejectReparsePoint(
                readable,
                displayName);
            var info = new FileInfo(readable);
            if (info.Length <= 0
                || info.Length
                > HybridCLRReleaseBaselineStore.MaximumProviderEvidenceArtifactBytes)
            {
                throw new InvalidDataException(
                    $"{displayName} is outside the allowed baseline evidence size range.");
            }

            string identity = ToProjectRelativePath(
                projectRoot,
                readable,
                displayName);
            HybridCLRReleaseBaselineEvidenceEntry expected =
                RequireEvidenceEntry(evidence, kind, identity);
            string sha256 =
                HybridCLRReleaseBaselineStore.ComputeFileSha256(readable);
            if (expected.byteLength != info.Length
                || !string.Equals(
                    expected.sha256,
                    sha256,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"Obfuz incremental compatibility fingerprint changed for " +
                    $"'{displayName}' ({identity}). " +
                    $"Expected byteLength={expected.byteLength}, sha256={expected.sha256}; " +
                    $"actual byteLength={info.Length}, sha256={sha256}. " +
                    "Full Player rebuild required.");
            }

            Debug.Log(
                $"[Obfuz][Compatibility] {displayName} matched. " +
                $"byteLength={info.Length}, baselineSha256={expected.sha256}, actualSha256={sha256}.");
        }
    }
}
