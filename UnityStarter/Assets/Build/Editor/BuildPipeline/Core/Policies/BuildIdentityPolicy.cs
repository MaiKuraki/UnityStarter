using System;
using System.Globalization;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Shared authoring and execution policy for identity text written to
    /// PlayerSettings, paths, logs, and CI manifests.
    /// </summary>
    public static class BuildIdentityPolicy
    {
        public const int MaximumApplicationIdentifierCharacters = 255;
        public const int MaximumApplicationVersionCharacters = 64;
        public const int MaximumBuildIdentifierCharacters = 64;
        public const int MinimumContentRevisionCharacters = 7;
        public const int DefaultContentRevisionCharacters = 8;
        public const int MaximumContentRevisionCharacters = 40;
        public const int MaximumPackageVersionCharacters = 128;
        public const int MaximumApplicationDisplayVersionCharacters = 128;

        public static void ValidateBuildIdentifier(
            string value,
            string displayName)
        {
            ValidatePlainText(
                value,
                displayName,
                MaximumBuildIdentifierCharacters);

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                bool isLowerAsciiLetter = character >= 'a' && character <= 'z';
                bool isAsciiDigit = character >= '0' && character <= '9';
                bool isSeparator = index > 0
                    && (character == '-' || character == '_' || character == '.');
                if (!isLowerAsciiLetter && !isAsciiDigit && !isSeparator)
                {
                    throw new ArgumentException(
                        $"{displayName} must use lowercase ASCII letters, digits, '.', '_' or '-'; " +
                        "the first character must be a letter or digit.",
                        nameof(value));
                }
            }
        }

        public static void ValidatePlainText(
            string value,
            string displayName,
            int maximumCharacters)
        {
            string name = string.IsNullOrWhiteSpace(displayName)
                ? "Value"
                : displayName;
            if (maximumCharacters <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumCharacters),
                    maximumCharacters,
                    "The character budget must be positive.");
            }

            if (string.IsNullOrWhiteSpace(value)
                || value.Length > maximumCharacters
                || !string.Equals(value, value.Trim(), StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"{name} is required, may not have surrounding whitespace, and may not exceed {maximumCharacters} characters.",
                    nameof(value));
            }

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                UnicodeCategory category = char.GetUnicodeCategory(character);
                if (char.IsControl(character)
                    || char.IsSurrogate(character)
                    || category == UnicodeCategory.Format
                    || category == UnicodeCategory.PrivateUse)
                {
                    throw new ArgumentException(
                        $"{name} contains an unsupported control or invisible character.",
                        nameof(value));
                }
            }
        }

        public static void ValidateApplicationIdentifier(string value)
        {
            ValidatePlainText(
                value,
                "Application identifier",
                MaximumApplicationIdentifierCharacters);
            string[] segments = value.Split('.');
            if (segments.Length < 2)
            {
                throw new ArgumentException(
                    "Application identifier must contain at least two dot-separated ASCII identifier segments.",
                    nameof(value));
            }

            foreach (string segment in segments)
            {
                if (segment.Length == 0
                    || segment.Length > 63
                    || !IsAsciiLetter(segment[0]))
                {
                    throw new ArgumentException(
                        $"Application identifier contains an invalid segment: '{segment}'.",
                        nameof(value));
                }

                for (int index = 1; index < segment.Length; index++)
                {
                    char character = segment[index];
                    if (!IsAsciiLetter(character)
                        && (character < '0' || character > '9'))
                    {
                        throw new ArgumentException(
                            $"Application identifier contains an invalid segment: '{segment}'. " +
                            "Use only ASCII letters and digits so one profile remains valid on Android and Apple targets.",
                            nameof(value));
                    }
                }
            }
        }

        /// <summary>
        /// Validates one cross-platform native application version. The profile
        /// intentionally uses the conservative three-integer form accepted by
        /// Apple bundle marketing versions and the other supported targets.
        /// Build/content identity is carried separately by PackageVersion.
        /// </summary>
        public static void ValidateApplicationVersion(string value)
        {
            ValidatePlainText(
                value,
                "Application version",
                MaximumApplicationVersionCharacters);
            string[] segments = value.Split('.');
            if (segments.Length != 3)
            {
                throw new ArgumentException(
                    "Application version must contain exactly three dot-separated unsigned integer components, for example '1.2.3'.",
                    nameof(value));
            }

            foreach (string segment in segments)
            {
                if (segment.Length == 0
                    || (segment.Length > 1 && segment[0] == '0'))
                {
                    throw new ArgumentException(
                        $"Application version contains an invalid component: '{segment}'.",
                        nameof(value));
                }

                uint component = 0;
                for (int index = 0; index < segment.Length; index++)
                {
                    char character = segment[index];
                    if (character < '0' || character > '9')
                    {
                        throw new ArgumentException(
                            $"Application version contains an invalid component: '{segment}'. Use ASCII digits only.",
                            nameof(value));
                    }

                    try
                    {
                        component = checked(component * 10 + (uint)(character - '0'));
                    }
                    catch (OverflowException exception)
                    {
                        throw new ArgumentException(
                            $"Application version component is outside the UInt32 range: '{segment}'.",
                            nameof(value),
                            exception);
                    }
                }
            }
        }

        /// <summary>
        /// Validates the optional version users see in a title screen, store
        /// page, or support tool. This value does not update
        /// PlayerSettings.bundleVersion and may contain a free-form label.
        /// </summary>
        public static void ValidateApplicationDisplayVersion(string value)
        {
            ValidatePlainText(
                value,
                "Application display version",
                MaximumApplicationDisplayVersionCharacters);
        }

        public static void ValidateContentRevisionLength(int value)
        {
            if (value < MinimumContentRevisionCharacters
                || value > MaximumContentRevisionCharacters)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    value,
                    $"Content revision length must be between {MinimumContentRevisionCharacters} and {MaximumContentRevisionCharacters} characters.");
            }
        }

        /// <summary>
        /// Validates a package version used as one portable path segment and
        /// as part of provider artifact file names.
        /// </summary>
        public static void ValidatePackageVersion(
            string value,
            string displayName)
        {
            ValidatePlainText(
                value,
                displayName,
                MaximumPackageVersionCharacters);
            if (IsWindowsDeviceName(value))
            {
                throw new ArgumentException(
                    $"{displayName} may not use a reserved Windows device name.",
                    nameof(value));
            }

            if (!IsAsciiLetterOrDigit(value[0])
                || !IsAsciiLetterOrDigit(value[value.Length - 1]))
            {
                throw new ArgumentException(
                    $"{displayName} must start and end with an ASCII letter or digit.",
                    nameof(value));
            }

            bool previousWasDot = false;
            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                if (IsAsciiLetterOrDigit(character)
                    || character == '-'
                    || character == '_')
                {
                    previousWasDot = false;
                    continue;
                }

                if (character == '.' && !previousWasDot)
                {
                    previousWasDot = true;
                    continue;
                }

                throw new ArgumentException(
                    $"{displayName} may use only ASCII letters, digits, '.', '_' or '-', and may not contain consecutive dots.",
                    nameof(value));
            }
        }

        private static bool IsAsciiLetter(char value)
        {
            return (value >= 'a' && value <= 'z')
                || (value >= 'A' && value <= 'Z');
        }

        private static bool IsAsciiLetterOrDigit(char value)
        {
            return IsAsciiLetter(value)
                || (value >= '0' && value <= '9');
        }

        private static bool IsWindowsDeviceName(string value)
        {
            int baseLength = value.Length;
            int dotIndex = value.IndexOf('.');
            if (dotIndex >= 0)
            {
                baseLength = dotIndex;
            }

            if (baseLength == 3)
            {
                return EqualsAsciiIgnoreCase(value, baseLength, "CON")
                    || EqualsAsciiIgnoreCase(value, baseLength, "PRN")
                    || EqualsAsciiIgnoreCase(value, baseLength, "AUX")
                    || EqualsAsciiIgnoreCase(value, baseLength, "NUL");
            }

            return baseLength == 4
                && value[3] >= '1'
                && value[3] <= '9'
                && (EqualsAsciiIgnoreCase(value, 3, "COM")
                    || EqualsAsciiIgnoreCase(value, 3, "LPT"));
        }

        private static bool EqualsAsciiIgnoreCase(
            string value,
            int length,
            string expected)
        {
            if (length != expected.Length)
            {
                return false;
            }

            for (int index = 0; index < length; index++)
            {
                char character = value[index];
                if (character >= 'a' && character <= 'z')
                {
                    character = (char)(character - ('a' - 'A'));
                }

                if (character != expected[index])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
