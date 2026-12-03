using System;
using System.IO;
using Build.Pipeline.Editor;
using UnityEditor;

namespace Build.Pipeline.Integrations.YooAsset3.Publication
{
    /// <summary>
    /// Single recovery owner for Player-build artifact relocations. Priority 110 runs
    /// before publication recovery at priority 100, so moved metadata and backups are
    /// restored before the publication transaction rolls back.
    /// </summary>
    [BuildRecoveryRegistration(ParticipantId, 110)]
    public sealed class RelocationRecoveryCoordinator : IBuildRecoveryParticipant
    {
        public const string ParticipantId = "YooAsset3Relocation";

        // Must match RelocationJournalStore.StateRootRelativePath: this is the claim the workspace
        // service scans, and the journal directory itself.
        private static readonly string[] StatePaths =
        {
            ".buildpipeline/transactions/yooasset3-relocations"
        };

        public string Id => ParticipantId;

        // Descending-order contract (BuildWorkspaceService.RecoverPhase): 110 executes before the
        // publication participant (100).
        public int Priority => 110;

        public System.Collections.Generic.IReadOnlyList<string> StateDirectoryRelativePaths => StatePaths;

        public void Recover(string projectRoot)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                throw new ArgumentException("A Unity project root is required.", nameof(projectRoot));
            }

            string normalizedProjectRoot = Path.GetFullPath(projectRoot);
            string providerStateRoot = PublicationPaths.GetProviderStateRoot(
                normalizedProjectRoot);
            using (PublicationBuildLock.Acquire(
                       normalizedProjectRoot,
                       providerStateRoot,
                       providerStateRoot))
            {
                // Lock contract: relocation restoration mutates the same StreamingAssets artifacts
                // and Temp staging root as the publication recovery participant, so both recovery
                // paths must be mutually exclusive. The workspace recovery lease already
                // serializes whole recovery runs; this lock adds the same protection the
                // publication participant relies on against a concurrent publication session.
                int restored = RelocationRecovery.RestorePending(
                    normalizedProjectRoot,
                    UnityJournalSerializer.Instance,
                    message => UnityEngine.Debug.Log(message));

                if (restored > 0)
                {
                    UnityEngine.Debug.Log(
                        $"[BuildPipeline] Relocation recovery restored {restored} Player-build "
                        + "publication artifact(s).");
                }
            }
        }
    }
}
