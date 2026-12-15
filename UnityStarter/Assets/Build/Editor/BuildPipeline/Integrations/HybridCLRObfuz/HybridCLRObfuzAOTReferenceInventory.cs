using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    internal static class HybridCLRObfuzAOTReferenceInventory
    {
        private const string AssemblyListMarker =
            "public static readonly IReadOnlyList<string> PatchedAOTAssemblyList = new List<string>";
        private const string GenericTypeStartMarker =
            "// {{ AOT generic types";
        private const string SectionEndMarker = "// }}";
        private const string MethodDeclarationMarker =
            "public void RefMethods()";

        private sealed class Inventory
        {
            internal IReadOnlyList<string> Assemblies { get; set; }
            internal IReadOnlyList<string> Types { get; set; }
            internal IReadOnlyList<string> Methods { get; set; }
            internal string Checksum { get; set; }
        }

        internal static void CaptureEntries(
            ICollection<HybridCLRReleaseBaselineEvidenceEntry> entries,
            ICollection<string> requiredKinds,
            string projectRoot,
            string aotGenericReferencesPath)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            if (requiredKinds == null)
            {
                throw new ArgumentNullException(nameof(requiredKinds));
            }

            Inventory inventory = Read(
                projectRoot,
                aotGenericReferencesPath);
            Debug.Log(
                "[Obfuz][Compatibility] AOTReference baseline captured. " +
                $"assemblies={inventory.Assemblies.Count}, " +
                $"types={inventory.Types.Count}, " +
                $"methods={inventory.Methods.Count}, " +
                $"inventorySha256={inventory.Checksum}.");
            AddDerivedEntry(
                entries,
                ObfuzReleaseBaselineEvidence.AOTReferenceInventoryKind,
                inventory.Checksum,
                inventory.Checksum);
            requiredKinds.Add(
                ObfuzReleaseBaselineEvidence.AOTReferenceInventoryKind);

            for (int index = 0; index < inventory.Assemblies.Count; index++)
            {
                string assembly = inventory.Assemblies[index];
                AddDerivedEntry(
                    entries,
                    ObfuzReleaseBaselineEvidence.AOTReferenceAssemblyKind,
                    assembly,
                    ComputeTextHash("aot-reference-assembly", assembly));
            }

            if (inventory.Assemblies.Count > 0)
            {
                requiredKinds.Add(
                    ObfuzReleaseBaselineEvidence.AOTReferenceAssemblyKind);
            }

            for (int index = 0; index < inventory.Types.Count; index++)
            {
                string identity = inventory.Types[index];
                AddDerivedEntry(
                    entries,
                    ObfuzReleaseBaselineEvidence.AOTReferenceTypeKind,
                    identity,
                    ComputeTextHash("aot-reference-type", identity));
            }

            if (inventory.Types.Count > 0)
            {
                requiredKinds.Add(
                    ObfuzReleaseBaselineEvidence.AOTReferenceTypeKind);
            }

            for (int index = 0; index < inventory.Methods.Count; index++)
            {
                string identity = inventory.Methods[index];
                AddDerivedEntry(
                    entries,
                    ObfuzReleaseBaselineEvidence.AOTReferenceMethodKind,
                    identity,
                    ComputeTextHash("aot-reference-method", identity));
            }

            if (inventory.Methods.Count > 0)
            {
                requiredKinds.Add(
                    ObfuzReleaseBaselineEvidence.AOTReferenceMethodKind);
            }

            if (entries.Count
                > HybridCLRReleaseBaselineStore
                    .MaximumProviderEvidenceEntryCount)
            {
                throw new InvalidDataException(
                    "HybridCLR AOTGenericReferences contains too many compatibility entries for release-baseline provider evidence.");
            }
        }

        internal static void ValidateCompatibility(
            HybridCLRReleaseBaselineProviderEvidence evidence,
            string projectRoot,
            string aotGenericReferencesPath)
        {
            HybridCLRReleaseBaselineEvidenceEntry inventoryEntry =
                RequireEntry(
                    evidence,
                    ObfuzReleaseBaselineEvidence.AOTReferenceInventoryKind,
                    null);
            string[] expectedAssemblies = CollectIdentities(
                evidence,
                ObfuzReleaseBaselineEvidence.AOTReferenceAssemblyKind);
            string[] expectedTypes = CollectIdentities(
                evidence,
                ObfuzReleaseBaselineEvidence.AOTReferenceTypeKind);
            string[] expectedMethods = CollectIdentities(
                evidence,
                ObfuzReleaseBaselineEvidence.AOTReferenceMethodKind);
            string expectedChecksum = ComputeChecksum(
                expectedAssemblies,
                expectedTypes,
                expectedMethods);
            if (!string.Equals(
                    inventoryEntry.identity,
                    expectedChecksum,
                    StringComparison.Ordinal)
                || !string.Equals(
                    inventoryEntry.sha256,
                    expectedChecksum,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "Obfuz baseline AOT reference inventory checksum does not match its entries. " +
                    "Full Player rebuild required.");
            }

            Inventory current = Read(
                projectRoot,
                aotGenericReferencesPath);
            HybridCLRReleaseBaselineEvidenceEntry rawReferenceEntry =
                RequireEntry(
                    evidence,
                    ObfuzReleaseBaselineEvidence.AOTGenericReferencesKind,
                    null);
            var rawInfo = new FileInfo(
                Path.GetFullPath(aotGenericReferencesPath));
            string rawSha256 =
                HybridCLRReleaseBaselineStore.ComputeFileSha256(
                    rawInfo.FullName);
            bool rawFileMatched =
                rawReferenceEntry.byteLength == rawInfo.Length
                && string.Equals(
                    rawReferenceEntry.sha256,
                    rawSha256,
                    StringComparison.Ordinal);
            string summary =
                $"rawFileMatched={rawFileMatched}, " +
                $"baselineAssemblies={expectedAssemblies.Length}, " +
                $"baselineTypes={expectedTypes.Length}, " +
                $"baselineMethods={expectedMethods.Length}, " +
                $"currentAssemblies={current.Assemblies.Count}, " +
                $"currentTypes={current.Types.Count}, " +
                $"currentMethods={current.Methods.Count}, " +
                $"baselineInventorySha256={expectedChecksum}, " +
                $"currentInventorySha256={current.Checksum}, " +
                $"currentRawSha256={rawSha256}.";
            try
            {
                RequireSubset(
                    "AOT assembly",
                    expectedAssemblies,
                    current.Assemblies);
                RequireSubset(
                    "generic type",
                    expectedTypes,
                    current.Types);
                RequireSubset(
                    "generic method",
                    expectedMethods,
                    current.Methods);
            }
            catch (InvalidDataException exception)
            {
                string diagnosticPath = PreserveGeneratedReferencesForDiagnostics(
                    projectRoot,
                    aotGenericReferencesPath);
                int typesOnlyInBaseline = CountOnlyInExpected(
                    expectedTypes,
                    current.Types);
                Debug.LogError(
                    $"[Obfuz][Compatibility] AOTReference subset=false. {summary} " +
                    $"baselineAssemblyNames=[{string.Join(", ", expectedAssemblies)}], " +
                    $"currentAssemblyNames=[{string.Join(", ", current.Assemblies)}], " +
                    $"typesOnlyInBaseline={typesOnlyInBaseline}, " +
                    $"diagnostic={diagnosticPath} " +
                    $"error={exception.Message}");
                throw;
            }

            Debug.Log(
                $"[Obfuz][Compatibility] AOTReference subset=true. {summary}");
        }

        private static string PreserveGeneratedReferencesForDiagnostics(
            string projectRoot,
            string aotGenericReferencesPath)
        {
            try
            {
                string directory = Path.Combine(
                    Path.GetFullPath(projectRoot),
                    ".buildpipeline",
                    "compatibility");
                Directory.CreateDirectory(directory);
                string target = Path.Combine(
                    directory,
                    "AOTGenericReferences.failed.cs");
                File.Copy(
                    Path.GetFullPath(aotGenericReferencesPath),
                    target,
                    overwrite: true);
                return target;
            }
            catch (Exception exception)
            {
                return $"unavailable ({exception.GetType().Name})";
            }
        }

        private static int CountOnlyInExpected(
            IReadOnlyList<string> expected,
            IReadOnlyList<string> current)
        {
            var currentSet = new HashSet<string>(current, StringComparer.Ordinal);
            var expectedSet = new HashSet<string>(expected, StringComparer.Ordinal);
            int count = 0;
            foreach (string value in expectedSet)
            {
                if (!currentSet.Contains(value))
                {
                    count++;
                }
            }

            return count;
        }

        private static Inventory Read(
            string projectRoot,
            string aotGenericReferencesPath)
        {
            if (string.IsNullOrWhiteSpace(aotGenericReferencesPath))
            {
                throw new FileNotFoundException(
                    "HybridCLR AOTGenericReferences output path is empty.");
            }

            string readable = BuildPathPolicy.EnsureSafeReadableFile(
                Path.GetFullPath(projectRoot),
                Path.GetFullPath(aotGenericReferencesPath));
            HybridCLRReleaseBaselineStore.RejectReparsePoint(
                readable,
                "HybridCLR AOTGenericReferences");
            var info = new FileInfo(readable);
            if (info.Length <= 0
                || info.Length
                > HybridCLRReleaseBaselineStore.MaximumProviderEvidenceArtifactBytes)
            {
                throw new InvalidDataException(
                    "HybridCLR AOTGenericReferences is outside the allowed baseline evidence size range.");
            }

            var assemblies = new HashSet<string>(StringComparer.Ordinal);
            var types = new HashSet<string>(StringComparer.Ordinal);
            var methods = new HashSet<string>(StringComparer.Ordinal);
            bool readingAssemblies = false;
            bool readingTypes = false;
            bool readingMethods = false;
            bool expectingMethodBody = false;
            bool sawAssemblies = false;
            bool sawTypes = false;
            bool sawMethods = false;
            string[] lines = File.ReadAllLines(readable);
            for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                string line = lines[lineIndex]?.Trim() ?? string.Empty;
                if (readingAssemblies)
                {
                    if (string.Equals(line, "};", StringComparison.Ordinal))
                    {
                        readingAssemblies = false;
                        continue;
                    }

                    if (string.Equals(line, "{", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (line.Length >= 4
                        && line[0] == '"'
                        && line[line.Length - 2] == '"'
                        && line[line.Length - 1] == ',')
                    {
                        assemblies.Add(
                            line.Substring(1, line.Length - 3));
                        continue;
                    }

                    if (line.Length != 0)
                    {
                        throw new InvalidDataException(
                            $"HybridCLR AOTGenericReferences contains an invalid AOT assembly entry at line {lineIndex + 1}.");
                    }

                    continue;
                }

                if (readingTypes)
                {
                    if (string.Equals(
                            line,
                            SectionEndMarker,
                            StringComparison.Ordinal))
                    {
                        readingTypes = false;
                        continue;
                    }

                    AddIdentity(
                        types,
                        "aot-reference-type",
                        line);
                    continue;
                }

                if (readingMethods)
                {
                    if (string.Equals(line, "}", StringComparison.Ordinal))
                    {
                        readingMethods = false;
                        continue;
                    }

                    AddIdentity(
                        methods,
                        "aot-reference-method",
                        line);
                    continue;
                }

                if (expectingMethodBody)
                {
                    if (string.Equals(line, "{", StringComparison.Ordinal))
                    {
                        expectingMethodBody = false;
                        readingMethods = true;
                        sawMethods = true;
                    }

                    continue;
                }

                if (string.Equals(
                        line,
                        AssemblyListMarker,
                        StringComparison.Ordinal))
                {
                    readingAssemblies = true;
                    sawAssemblies = true;
                }
                else if (string.Equals(
                             line,
                             GenericTypeStartMarker,
                             StringComparison.Ordinal))
                {
                    readingTypes = true;
                    sawTypes = true;
                }
                else if (string.Equals(
                             line,
                             MethodDeclarationMarker,
                             StringComparison.Ordinal))
                {
                    expectingMethodBody = true;
                }
            }

            if (readingAssemblies
                || readingTypes
                || readingMethods
                || expectingMethodBody
                || !sawAssemblies
                || !sawTypes
                || !sawMethods)
            {
                throw new InvalidDataException(
                    "HybridCLR AOTGenericReferences writer format is not supported. " +
                    "Expected the HybridCLR AOT assembly-list, generic-type, and RefMethods sections.");
            }

            string[] sortedAssemblies = SortIdentities(assemblies);
            string[] sortedTypes = SortIdentities(types);
            string[] sortedMethods = SortIdentities(methods);
            return new Inventory
            {
                Assemblies = sortedAssemblies,
                Types = sortedTypes,
                Methods = sortedMethods,
                Checksum = ComputeChecksum(
                    sortedAssemblies,
                    sortedTypes,
                    sortedMethods)
            };
        }

        private static void AddIdentity(
            ICollection<string> identities,
            string kind,
            string line)
        {
            if (!line.StartsWith("// ", StringComparison.Ordinal))
            {
                if (line.Length == 0)
                {
                    return;
                }

                throw new InvalidDataException(
                    "HybridCLR AOTGenericReferences contains an invalid generic reference entry.");
            }

            string normalized = line.Substring(3).Trim();
            if (normalized.Length == 0)
            {
                throw new InvalidDataException(
                    "HybridCLR AOTGenericReferences contains an empty generic reference entry.");
            }

            identities.Add(ComputeTextHash(kind, normalized));
        }

        private static HybridCLRReleaseBaselineEvidenceEntry RequireEntry(
            HybridCLRReleaseBaselineProviderEvidence evidence,
            string kind,
            string identity)
        {
            HybridCLRReleaseBaselineEvidenceEntry selected = null;
            for (int index = 0; index < evidence.entries.Length; index++)
            {
                HybridCLRReleaseBaselineEvidenceEntry candidate =
                    evidence.entries[index];
                if (!string.Equals(
                        candidate.kind,
                        kind,
                        StringComparison.Ordinal)
                    || (identity != null
                        && !string.Equals(
                            candidate.identity,
                            identity,
                            StringComparison.Ordinal)))
                {
                    continue;
                }

                if (selected != null)
                {
                    throw new InvalidDataException(
                        $"Obfuz baseline evidence contains duplicate '{kind}' entries.");
                }

                selected = candidate;
            }

            return selected
                ?? throw new InvalidDataException(
                    identity == null
                        ? $"Obfuz baseline evidence is missing required kind '{kind}'. Full Player rebuild required."
                        : $"Obfuz baseline evidence is missing '{kind}:{identity}'. Full Player rebuild required.");
        }

        private static string[] CollectIdentities(
            HybridCLRReleaseBaselineProviderEvidence evidence,
            string kind)
        {
            var identities = new List<string>();
            for (int index = 0; index < evidence.entries.Length; index++)
            {
                HybridCLRReleaseBaselineEvidenceEntry entry =
                    evidence.entries[index];
                if (string.Equals(entry.kind, kind, StringComparison.Ordinal))
                {
                    identities.Add(entry.identity);
                }
            }

            return SortIdentities(identities);
        }

        private static void RequireSubset(
            string displayName,
            IReadOnlyList<string> expected,
            IReadOnlyList<string> current)
        {
            var expectedSet = new HashSet<string>(
                expected,
                StringComparer.Ordinal);
            var missing = new List<string>();
            for (int index = 0; index < current.Count; index++)
            {
                if (!expectedSet.Contains(current[index]))
                {
                    missing.Add(current[index]);
                }
            }

            if (missing.Count == 0)
            {
                return;
            }

            var sample = new StringBuilder(512);
            int sampleCount = Math.Min(5, missing.Count);
            for (int index = 0; index < sampleCount; index++)
            {
                if (index > 0)
                {
                    sample.Append(", ");
                }

                sample.Append(missing[index]);
            }

            throw new InvalidDataException(
                $"HybridCLR AOTGenericReferences adds {missing.Count} {displayName} " +
                $"entries that are absent from the Full Player baseline. " +
                $"Samples: [{sample}]. Full Player rebuild required.");
        }

        private static string[] SortIdentities(
            IEnumerable<string> identities)
        {
            var sorted = new List<string>(identities);
            sorted.Sort(StringComparer.Ordinal);
            return sorted.ToArray();
        }

        private static string ComputeChecksum(
            IReadOnlyList<string> assemblies,
            IReadOnlyList<string> types,
            IReadOnlyList<string> methods)
        {
            var builder = new StringBuilder(4096);
            Append(builder, "hybridclr-aot-reference-inventory");
            Append(
                builder,
                assemblies.Count.ToString(CultureInfo.InvariantCulture));
            Append(
                builder,
                types.Count.ToString(CultureInfo.InvariantCulture));
            Append(
                builder,
                methods.Count.ToString(CultureInfo.InvariantCulture));
            for (int index = 0; index < assemblies.Count; index++)
            {
                Append(builder, assemblies[index]);
            }

            for (int index = 0; index < types.Count; index++)
            {
                Append(builder, types[index]);
            }

            for (int index = 0; index < methods.Count; index++)
            {
                Append(builder, methods[index]);
            }

            return HybridCLRReleaseBaselineStore.ComputeTextSha256(
                builder.ToString());
        }

        private static string ComputeTextHash(
            string kind,
            string value)
        {
            return HybridCLRReleaseBaselineStore.ComputeTextSha256(
                kind + "\n" + value);
        }

        private static void AddDerivedEntry(
            ICollection<HybridCLRReleaseBaselineEvidenceEntry> entries,
            string kind,
            string identity,
            string sha256)
        {
            entries.Add(new HybridCLRReleaseBaselineEvidenceEntry
            {
                kind = kind,
                identity = identity,
                byteLength = 0,
                sha256 = sha256
            });
        }

        private static void Append(StringBuilder builder, string value)
        {
            string normalized = value ?? string.Empty;
            builder.Append(normalized.Length.ToString(
                CultureInfo.InvariantCulture));
            builder.Append(':');
            builder.Append(normalized);
            builder.Append('\n');
        }
    }
}
