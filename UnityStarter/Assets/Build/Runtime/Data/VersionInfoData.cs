using UnityEngine;

namespace Build.Data
{
    /// <summary>
    /// Source revision and build timestamp installed transactionally for Player builds.
    /// Native application versioning remains in <see cref="Application.version"/>.
    /// </summary>
    [CreateAssetMenu(
        fileName = "VersionInfoData",
        menuName = "CycloneGames/Build/Runtime/Version Info Data")]
    public sealed class VersionInfoData : ScriptableObject
    {
        [Header("Build Information")]
        [Tooltip("Application version configured for this build.")]
        public string applicationVersion;

        [Tooltip("Version shown in the game UI, store page, or support report.")]
        public string applicationDisplayVersion;

        [Tooltip("Resolved ContentVersion used by the build pipeline.")]
        public string contentVersion;

        [Tooltip("Default PackageVersion passed to the asset-content provider. A package override replaces this value for that package.")]
        public string packageVersion;

        [Tooltip("The Git commit, Perforce changelist, or Subversion revision captured for the build.")]
        public string commitHash;

        [Tooltip("The provider revision number captured for the build.")]
        public string commitCount;

        [Tooltip("The branch, stream, or repository URL associated with the build revision.")]
        public string commitBranch;

        [Tooltip("The date and time of the source revision used for this build.")]
        public string commitDate;

        [Tooltip("The date and time the build was created.")]
        public string buildDate;
    }
}
