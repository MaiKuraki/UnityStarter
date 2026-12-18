using System;
using System.Threading;
using UnityEngine;

namespace CycloneGames.Logging.Unity
{
    /// <summary>
    /// Resolves settings in order: explicit instance, active provider, Player build override,
    /// Resources canonical asset, built-in defaults. Exactly one provider is active.
    /// </summary>
#if UNITY_6000_7_OR_NEWER
    [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class LoggingSettingsResolver
    {
        public const string BuiltInDefaultsProfileId = "builtin-defaults";
        public const string ResourcesProfileId = "resources-default";
        public const string BuildOverrideProfileId = "build-override";
        public const string ExplicitProfileId = "explicit";

        private static ILoggingSettingsProvider _provider;

        public static ILoggingSettingsProvider Provider => Volatile.Read(ref _provider);

        /// <summary>
        /// Installs or clears the single provider. Pass null to restore the Resources lookup.
        /// </summary>
        public static void SetProvider(ILoggingSettingsProvider provider)
        {
            Volatile.Write(ref _provider, provider);
        }

        public static LoggingSettingsResolution Resolve()
        {
            return ResolveInternal(null);
        }

        public static LoggingSettingsResolution Resolve(LoggingSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return ResolveInternal(settings);
        }

        private static LoggingSettingsResolution ResolveInternal(LoggingSettings explicitSettings)
        {
            if (explicitSettings != null)
            {
                string profileId = string.IsNullOrWhiteSpace(explicitSettings.name)
                    ? ExplicitProfileId
                    : explicitSettings.name;
                return new LoggingSettingsResolution(
                    explicitSettings,
                    LoggingSettingsSourceKind.ExplicitInstance,
                    profileId,
                    "Explicit LoggingSettings instance");
            }

            ILoggingSettingsProvider provider = Volatile.Read(ref _provider);
            if (provider != null && provider.TryResolve(out LoggingSettingsResolution providerResolution))
            {
                if (providerResolution.Source == LoggingSettingsSourceKind.None)
                {
                    providerResolution = providerResolution.HasSettings
                        ? LoggingSettingsResolution.FromProvider(
                            providerResolution.Settings,
                            providerResolution.ProfileId,
                            providerResolution.SourceDetail)
                        : LoggingSettingsResolution.BuiltInDefaults(
                            providerResolution.ProfileId,
                            providerResolution.SourceDetail);
                }

                return providerResolution;
            }

            return ResolveDefaultResources();
        }

        // BeforeSceneLoad precedes Addressables/YooAsset initialization, and those pipelines may log
        // during startup. Resources remains the synchronous fallback; hosts override it through
        // SetProvider or an explicit settings argument.
#pragma warning disable CG0014
        private static LoggingSettingsResolution ResolveDefaultResources()
        {
#if !UNITY_EDITOR
            LoggingSettings buildOverride = Resources.Load<LoggingSettings>(LoggingSettings.BuildOverrideResourcePath);
            if (buildOverride != null)
            {
                return new LoggingSettingsResolution(
                    buildOverride,
                    LoggingSettingsSourceKind.BuildOverride,
                    BuildOverrideProfileId,
                    "Resources/" + LoggingSettings.BuildOverrideResourcePath);
            }
#endif
            LoggingSettings canonical = Resources.Load<LoggingSettings>(LoggingSettings.SettingsResourcePath);
            if (canonical != null)
            {
                return new LoggingSettingsResolution(
                    canonical,
                    LoggingSettingsSourceKind.Resources,
                    ResourcesProfileId,
                    "Resources/" + LoggingSettings.SettingsResourcePath);
            }

            return LoggingSettingsResolution.BuiltInDefaults(
                BuiltInDefaultsProfileId,
                "No LoggingSettings asset found; package defaults selected");
        }
#pragma warning restore CG0014

        internal static void ResetProviderForTests()
        {
            Volatile.Write(ref _provider, null);
        }
    }
}
