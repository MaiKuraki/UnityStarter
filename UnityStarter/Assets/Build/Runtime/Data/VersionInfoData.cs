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
        [Tooltip("The Git commit hash (or Perforce changelist number) at the time of the build.")]
        public string commitHash;

        [Tooltip("The total number of commits (or changelist count) at the time of the build.")]
        public string commitCount;

        [Tooltip("The branch name (Git) or stream name (Perforce) at the time of the build.")]
        public string commitBranch;

        [Tooltip("The date and time of the commit/changelist used for this build.")]
        public string commitDate;

        [Tooltip("The date and time the build was created.")]
        public string buildDate;
    }
}
