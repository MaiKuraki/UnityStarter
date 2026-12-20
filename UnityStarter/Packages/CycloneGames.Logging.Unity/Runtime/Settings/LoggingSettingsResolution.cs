using System;

namespace CycloneGames.Logging.Unity
{
    public enum LoggingSettingsSourceKind : byte
    {
        None = 0,
        BuiltInDefaults = 1,
        Resources = 2,
        BuildOverride = 3,
        RegisteredProvider = 4,
        ExplicitInstance = 5
    }

    [Flags]
    public enum LoggingConfigurationAdjustment : uint
    {
        None = 0,
        ThreadingDisabledForPlatform = 1u << 0,
        BlockingOverflowReplacedWithDropNewest = 1u << 1,
        FileSinkDisabledForPlatform = 1u << 2,
        UnityConsoleSinkDisabledForPlatform = 1u << 3
    }

    public interface ILoggingSettingsProvider
    {
        /// <summary>
        /// Returns false when no profile applies. A null resolution setting is valid only with
        /// <see cref="LoggingSettingsSourceKind.BuiltInDefaults"/>.
        /// </summary>
        bool TryResolve(out LoggingSettingsResolution resolution);
    }

    public readonly struct LoggingSettingsResolution
    {
        public readonly LoggingSettings Settings;
        public readonly LoggingSettingsSourceKind Source;
        public readonly string ProfileId;
        public readonly string SourceDetail;

        public bool HasSettings => Settings != null;

        public LoggingSettingsResolution(
            LoggingSettings settings,
            LoggingSettingsSourceKind source,
            string profileId = null,
            string sourceDetail = null)
        {
            Settings = settings;
            Source = source;
            ProfileId = profileId ?? string.Empty;
            SourceDetail = sourceDetail ?? string.Empty;
        }

        public static LoggingSettingsResolution FromProvider(
            LoggingSettings settings,
            string profileId = null,
            string sourceDetail = null)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            string resolvedProfileId = profileId;
            if (string.IsNullOrWhiteSpace(resolvedProfileId))
            {
                resolvedProfileId = settings.name;
            }

            if (string.IsNullOrWhiteSpace(resolvedProfileId))
            {
                resolvedProfileId = "provider";
            }

            return new LoggingSettingsResolution(
                settings,
                LoggingSettingsSourceKind.RegisteredProvider,
                resolvedProfileId,
                string.IsNullOrWhiteSpace(sourceDetail)
                    ? "Registered logging settings provider"
                    : sourceDetail);
        }

        /// <summary>Explicitly selects package defaults and bypasses any Resources asset.</summary>
        public static LoggingSettingsResolution BuiltInDefaults(
            string profileId = null,
            string sourceDetail = null)
        {
            return new LoggingSettingsResolution(
                null,
                LoggingSettingsSourceKind.BuiltInDefaults,
                string.IsNullOrWhiteSpace(profileId) ? "builtin-defaults" : profileId,
                string.IsNullOrWhiteSpace(sourceDetail) ? "Package built-in defaults" : sourceDetail);
        }
    }

    public sealed class LoggingSettingsAssetProvider : ILoggingSettingsProvider
    {
        private readonly LoggingSettings _settings;
        private readonly string _profileId;
        private readonly string _sourceDetail;

        public LoggingSettingsAssetProvider(
            LoggingSettings settings,
            string profileId = null,
            string sourceDetail = null)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            _settings = settings;
            _profileId = profileId;
            _sourceDetail = sourceDetail;
        }

        public bool TryResolve(out LoggingSettingsResolution resolution)
        {
            if (_settings == null)
            {
                resolution = default;
                return false;
            }

            resolution = LoggingSettingsResolution.FromProvider(
                _settings,
                _profileId,
                string.IsNullOrWhiteSpace(_sourceDetail) ? "Asset provider profile" : _sourceDetail);
            return true;
        }
    }
}
