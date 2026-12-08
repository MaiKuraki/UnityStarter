using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    internal sealed class HybridCLRReleaseBaselineAotScope : IDisposable
    {
        private const string DebugFlag = "<color=cyan>[HybridCLR]</color>";

        private HybridCLRGenerationTransaction generation;
        private readonly string implicitAotDirectory;
        private bool restored;

        private HybridCLRReleaseBaselineAotScope(
            HybridCLRGenerationTransaction generation,
            string implicitAotDirectory)
        {
            this.generation = generation;
            this.implicitAotDirectory = implicitAotDirectory;
        }

        internal static HybridCLRReleaseBaselineAotScope Bind(
            HybridCLRGenerationTransaction generation,
            string implicitAotDirectory,
            HybridCLRReleaseBaseline baseline)
        {
            if (generation == null)
            {
                throw new ArgumentNullException(nameof(generation));
            }

            if (string.IsNullOrWhiteSpace(implicitAotDirectory))
            {
                throw new ArgumentException(
                    "The HybridCLR implicit AOT directory is required.",
                    nameof(implicitAotDirectory));
            }

            if (baseline == null)
            {
                throw new ArgumentNullException(nameof(baseline));
            }

            string normalizedDirectory =
                Path.GetFullPath(implicitAotDirectory);
            generation.ReplaceMirroredDirectoryForScope(normalizedDirectory);
            var scope = new HybridCLRReleaseBaselineAotScope(
                generation,
                normalizedDirectory);
            try
            {
                CopyBaselineAssemblies(
                    baseline.AOTDirectory,
                    normalizedDirectory);
                Debug.Log(
                    $"{DebugFlag} Bound validated AOT baseline " +
                    $"'{baseline.Directory}' to the implicit HybridCLR directory " +
                    $"for one vendor scope.");
                return scope;
            }
            catch (Exception bindingFailure)
            {
                try
                {
                    scope.Restore();
                }
                catch (Exception restoreFailure)
                {
                    throw new AggregateException(
                        "HybridCLR baseline AOT binding failed and restoration did not complete.",
                        bindingFailure,
                        restoreFailure);
                }

                throw;
            }
        }

        internal void Restore()
        {
            if (restored)
            {
                return;
            }

            HybridCLRGenerationTransaction current = generation;
            if (current == null)
            {
                return;
            }

            current.RestoreMirroredDirectoryForScope(implicitAotDirectory);
            restored = true;
            generation = null;
            Debug.Log(
                $"{DebugFlag} Restored the pre-existing implicit AOT directory " +
                $"after the vendor scope: '{implicitAotDirectory}'.");
        }

        public void Dispose()
        {
            Restore();
        }

        private static void CopyBaselineAssemblies(
            string sourceDirectory,
            string destinationDirectory)
        {
            IReadOnlyList<HybridCLRReleaseBaselineStore.AOTAssembly> entries =
                HybridCLRReleaseBaselineStore.CaptureAOTAssemblies(
                    sourceDirectory);
            string sourceRoot = Path.GetFullPath(sourceDirectory);
            for (int index = 0; index < entries.Count; index++)
            {
                HybridCLRReleaseBaselineStore.AOTAssembly entry =
                    entries[index];
                string sourcePath = Path.Combine(
                    sourceRoot,
                    entry.fileName);
                string destinationPath = Path.Combine(
                    destinationDirectory,
                    entry.fileName);
                HybridCLRFileIdentity identity =
                    HybridCLROutputOwnership.CaptureRequiredFileIdentity(
                        sourcePath,
                        "release-baseline AOT assembly");
                if (identity.size != entry.byteLength
                    || !string.Equals(
                        identity.sha256,
                        entry.sha256,
                        StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        $"Release-baseline AOT assembly changed before binding: " +
                        $"'{entry.fileName}'.");
                }

                HybridCLROutputOwnership.CopyFileAndVerify(
                    sourcePath,
                    destinationPath,
                    identity,
                    "temporary HybridCLR baseline AOT binding");
            }
        }
    }
}
