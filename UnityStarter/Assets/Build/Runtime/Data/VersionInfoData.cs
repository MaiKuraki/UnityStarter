using UnityEngine;

namespace Build.Data
{
    /// <summary>
    /// Source revision and build timestamp installed transactionally for Player builds.
    /// Native application versioning remains in <see cref="Application.version"/>.
    /// </summary>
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

        [Tooltip("Source provider that produced this build (for example Git, Perforce, or Subversion).")]
        public string sourceProvider;

        [Tooltip("Source revision captured for this build.")]
        public string sourceRevision;

        [Tooltip("Branch, stream, or repository URL associated with the source revision.")]
        public string sourceBranch;

        [Tooltip("Provider revision number captured for the build.")]
        public string sourceCommitCount;

        [Tooltip("Date and time of the source revision used for this build.")]
        public string sourceCommitDate;

        [Tooltip("Identity origin that resolved this build's versions (for example ExplicitOverride).")]
        public string identityOrigin;

        [Tooltip("Native build number resolved for this build.")]
        public long buildNumber;

        [Tooltip("CI provider identity supplied to this build, when present.")]
        public string ciProvider;

        [Tooltip("CI run identity supplied to this build, when present.")]
        public string ciRunId;

        [Tooltip("The date and time the build was created.")]
        public string buildDate;
    }
}
