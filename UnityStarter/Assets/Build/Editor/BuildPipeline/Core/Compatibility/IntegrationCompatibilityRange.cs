using System.Globalization;

namespace Build.Pipeline.Editor
{
    public static class IntegrationCompatibilityRange
    {
        public static string ParseUnityStream(string unityVersion)
        {
            if (string.IsNullOrWhiteSpace(unityVersion))
            {
                return string.Empty;
            }

            string[] segments = unityVersion.Split('.');
            if (segments.Length < 2
                || !TryParseComponent(segments[0], out int major)
                || !TryParseComponent(segments[1], out int minor))
            {
                return string.Empty;
            }

            return major.ToString(CultureInfo.InvariantCulture)
                   + "." + minor.ToString(CultureInfo.InvariantCulture);
        }

        // Bounds are half-open; prerelease and build suffixes are ignored so a
        // package release stays in the same capability band as its preview builds.
        public static bool IsInRange(string value, string fromInclusive, string beforeExclusive)
        {
            if (!TryParse(value, out NumericTriple candidate))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(fromInclusive))
            {
                if (!TryParse(fromInclusive, out NumericTriple lower)
                    || Compare(candidate, lower) < 0)
                {
                    return false;
                }
            }

            if (!string.IsNullOrWhiteSpace(beforeExclusive))
            {
                if (!TryParse(beforeExclusive, out NumericTriple upper)
                    || Compare(candidate, upper) >= 0)
                {
                    return false;
                }
            }

            return true;
        }

        public static bool TryParse(string value, out NumericTriple result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string core = value;
            int suffixIndex = core.IndexOfAny(new[] { '-', '+' });
            if (suffixIndex >= 0)
            {
                core = core.Substring(0, suffixIndex);
            }

            string[] segments = core.Split('.');
            if (segments.Length < 2 || segments.Length > 3)
            {
                return false;
            }

            if (!TryParseComponent(segments[0], out int major)
                || !TryParseComponent(segments[1], out int minor))
            {
                return false;
            }

            int patch = 0;
            if (segments.Length == 3 && !TryParseComponent(segments[2], out patch))
            {
                return false;
            }

            result = new NumericTriple(major, minor, patch);
            return true;
        }

        public static int Compare(NumericTriple left, NumericTriple right)
        {
            int comparison = left.Major.CompareTo(right.Major);
            if (comparison != 0)
            {
                return comparison;
            }

            comparison = left.Minor.CompareTo(right.Minor);
            return comparison != 0 ? comparison : left.Patch.CompareTo(right.Patch);
        }

        private static bool TryParseComponent(string text, out int value)
        {
            return int.TryParse(
                text,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out value);
        }

        public readonly struct NumericTriple
        {
            public NumericTriple(int major, int minor, int patch)
            {
                Major = major;
                Minor = minor;
                Patch = patch;
            }

            public int Major { get; }
            public int Minor { get; }
            public int Patch { get; }
        }
    }
}
