using System;

namespace Build.Pipeline.Editor
{
    internal static class ReleaseBaselineDecision
    {
        internal const string Reused = "reused";
        internal const string Created = "created";
        internal const string Rejected = "rejected";

        internal static bool IsKnown(string decision)
        {
            return string.Equals(decision, Reused, StringComparison.Ordinal)
                || string.Equals(decision, Created, StringComparison.Ordinal)
                || string.Equals(decision, Rejected, StringComparison.Ordinal);
        }

        internal static string DescribeKnown()
        {
            return Reused + ", " + Created + ", " + Rejected;
        }
    }

    /// <summary>
    /// One run-scoped HybridCLR release-baseline decision. Key and compatibility
    /// hash mirror the baseline manifest so a rejected build names the baseline
    /// it refused without copying the manifest into the result evidence.
    /// </summary>
    internal sealed class ReleaseBaselineEvidence
    {
        internal ReleaseBaselineEvidence(
            string key,
            string compatibilityHash,
            string decision,
            string reason)
        {
            Key = RequireSha256(key, nameof(key));
            CompatibilityHash = RequireSha256(
                compatibilityHash,
                nameof(compatibilityHash));
            if (!ReleaseBaselineDecision.IsKnown(decision))
            {
                throw new ArgumentException(
                    $"Release baseline decision must be one of: {ReleaseBaselineDecision.DescribeKnown()}.",
                    nameof(decision));
            }

            Decision = decision;
            Reason = reason ?? string.Empty;
        }

        internal string Key { get; }
        internal string CompatibilityHash { get; }
        internal string Decision { get; }
        internal string Reason { get; }

        private static string RequireSha256(string value, string parameterName)
        {
            if (value == null || value.Length != 64)
            {
                throw new ArgumentException(
                    "A lowercase SHA-256 value is required.",
                    parameterName);
            }

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                if (!((character >= '0' && character <= '9')
                      || (character >= 'a' && character <= 'f')))
                {
                    throw new ArgumentException(
                        "A lowercase SHA-256 value is required.",
                        parameterName);
                }
            }

            return value;
        }
    }
}
