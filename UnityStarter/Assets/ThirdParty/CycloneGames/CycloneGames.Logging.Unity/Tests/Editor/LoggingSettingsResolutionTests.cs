using System;
using System.Collections.Generic;
using CycloneGames.Logging.Pipeline;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.Logging.Unity.Tests.Editor
{
    public sealed class LoggingSettingsResolutionTests
    {
        private readonly List<LoggingSettings> _createdSettings = new List<LoggingSettings>();

        [SetUp]
        public void SetUp()
        {
            LoggingRuntimeHost.CaptureMainThreadForLifecycle();
            LoggingRuntimeHost.ResetForTests();
            LoggingSettingsResolver.ResetProviderForTests();
        }

        [TearDown]
        public void TearDown()
        {
            LoggingSettingsResolver.ResetProviderForTests();
            LoggingBootstrap.Shutdown(LogFlushMode.Buffered);
            LoggingRuntimeHost.ResetForTests();
            for (int i = 0; i < _createdSettings.Count; i++)
            {
                if (_createdSettings[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdSettings[i]);
                }
            }

            _createdSettings.Clear();
        }

        [Test]
        public void Initialize_ExplicitNullSettings_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() =>
            {
                LoggingBootstrap.Initialize(null);
            });
        }

        [Test]
        public void Reinitialize_ExplicitNullSettings_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() =>
            {
                LoggingBootstrap.Reinitialize(null);
            });
        }

        [Test]
        public void Resolve_ExplicitNullSettings_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() =>
            {
                LoggingSettingsResolver.Resolve(null);
            });
        }

        [Test]
        public void Resolve_ExplicitSettings_OutranksRegisteredProviderAndResources()
        {
            LoggingSettings explicitSettings = CreateSettings("explicit-profile");
            LoggingSettings providerSettings = CreateSettings("provider-profile");
            LoggingSettingsResolver.SetProvider(new FixedProvider(
                LoggingSettingsResolution.FromProvider(providerSettings, "provider-profile", "test provider")));

            LoggingSettingsResolution resolution = LoggingSettingsResolver.Resolve(explicitSettings);

            Assert.AreEqual(LoggingSettingsSourceKind.ExplicitInstance, resolution.Source);
            Assert.AreSame(explicitSettings, resolution.Settings);
            Assert.AreEqual("explicit-profile", resolution.ProfileId);
        }

        [Test]
        public void Resolve_Provider_OverridesDefaultResourcesAndReportsProfile()
        {
            LoggingSettings providerSettings = CreateSettings("nightly");
            LoggingSettingsResolver.SetProvider(new FixedProvider(
                LoggingSettingsResolution.FromProvider(providerSettings, "nightly-profile", "nightly build")));

            LoggingSettingsResolution resolution = LoggingSettingsResolver.Resolve();

            Assert.AreEqual(LoggingSettingsSourceKind.RegisteredProvider, resolution.Source);
            Assert.AreSame(providerSettings, resolution.Settings);
            Assert.AreEqual("nightly-profile", resolution.ProfileId);
            Assert.AreEqual("nightly build", resolution.SourceDetail);
        }

        [Test]
        public void Resolve_ProviderBuiltInDefaults_IntentionalDefaultsWinOverResources()
        {
            LoggingSettingsResolver.SetProvider(new FixedProvider(
                LoggingSettingsResolution.BuiltInDefaults("minimal")));

            LoggingSettingsResolution resolution = LoggingSettingsResolver.Resolve();

            Assert.AreEqual(LoggingSettingsSourceKind.BuiltInDefaults, resolution.Source);
            Assert.IsNull(resolution.Settings);
            Assert.AreEqual("minimal", resolution.ProfileId);
        }

        [Test]
        public void Resolve_DecliningProvider_FallsBackToSameResolutionAsNoProvider()
        {
            LoggingSettingsResolver.ResetProviderForTests();
            LoggingSettingsResolution baseline = LoggingSettingsResolver.Resolve();

            LoggingSettingsResolver.SetProvider(new FixedProvider(default, applies: false));
            LoggingSettingsResolution fallback = LoggingSettingsResolver.Resolve();

            Assert.AreEqual(baseline.Source, fallback.Source);
            Assert.AreEqual(baseline.ProfileId, fallback.ProfileId);
            Assert.AreEqual(baseline.SourceDetail, fallback.SourceDetail);
            Assert.AreSame(baseline.Settings, fallback.Settings);
        }

        [Test]
        public void Resolve_ProviderWithoutExplicitSource_IsNormalizedToRegisteredProvider()
        {
            LoggingSettings providerSettings = CreateSettings("unnamed");
            LoggingSettingsResolver.SetProvider(new FixedProvider(
                new LoggingSettingsResolution(providerSettings, LoggingSettingsSourceKind.None)));

            LoggingSettingsResolution resolution = LoggingSettingsResolver.Resolve();

            Assert.AreEqual(LoggingSettingsSourceKind.RegisteredProvider, resolution.Source);
            Assert.AreSame(providerSettings, resolution.Settings);
            Assert.AreEqual("unnamed", resolution.ProfileId);
        }

        [Test]
        public void AssetProvider_ResolvesAssetWithConfiguredProfileId()
        {
            LoggingSettings asset = CreateSettings("staging-asset");
            LoggingSettingsResolver.SetProvider(new LoggingSettingsAssetProvider(asset, "staging-profile"));

            LoggingSettingsResolution resolution = LoggingSettingsResolver.Resolve();

            Assert.AreEqual(LoggingSettingsSourceKind.RegisteredProvider, resolution.Source);
            Assert.AreSame(asset, resolution.Settings);
            Assert.AreEqual("staging-profile", resolution.ProfileId);
        }

        [Test]
        public void RuntimeConfiguration_WebLikeCapabilities_NormalizesThreadingOverflowAndFileSink()
        {
            LoggingSettings settings = CreateSettings("web-profile");
            settings.executionMode = LoggingSettings.ExecutionMode.Threaded;
            settings.overflowPolicy = LogQueueOverflowPolicy.Block;
            settings.registerFileLogSink = true;
            settings.registerUnityConsoleLogSink = true;

            LoggingRuntimeConfiguration configuration = LoggingRuntimeConfiguration.Create(
                LoggingSettingsResolution.FromProvider(settings, "web-profile"),
                LoggingPlatformCapabilities.SupportsUnityConsoleSink);

            Assert.IsFalse(configuration.UseThreadedPipeline);
            Assert.IsFalse(configuration.UseFileSink);
            Assert.IsTrue(configuration.UseUnityConsole);
            Assert.AreEqual(LogQueueOverflowPolicy.DropNewest, configuration.PipelineOptions.OverflowPolicy);
            Assert.IsTrue((configuration.Adjustments
                & LoggingConfigurationAdjustment.ThreadingDisabledForPlatform) != 0);
            Assert.IsTrue((configuration.Adjustments
                & LoggingConfigurationAdjustment.BlockingOverflowReplacedWithDropNewest) != 0);
            Assert.IsTrue((configuration.Adjustments
                & LoggingConfigurationAdjustment.FileSinkDisabledForPlatform) != 0);
            Assert.IsTrue((configuration.Adjustments
                & LoggingConfigurationAdjustment.UnityConsoleSinkDisabledForPlatform) == 0);
        }

        [Test]
        public void RuntimeConfiguration_ServerLikeCapabilities_DisablesUnityConsoleSink()
        {
            LoggingSettings settings = CreateSettings("server-profile");
            settings.registerUnityConsoleLogSink = true;
            settings.registerConsoleLogSink = false;
            settings.registerFileLogSink = false;

            LoggingRuntimeConfiguration configuration = LoggingRuntimeConfiguration.Create(
                LoggingSettingsResolution.FromProvider(settings, "server-profile"),
                LoggingPlatformCapabilities.All & ~LoggingPlatformCapabilities.SupportsUnityConsoleSink);

            Assert.IsFalse(configuration.UseUnityConsole);
            Assert.IsFalse(configuration.UseProcessConsole);
            Assert.IsFalse(configuration.UseFileSink);
            Assert.IsTrue((configuration.Adjustments
                & LoggingConfigurationAdjustment.UnityConsoleSinkDisabledForPlatform) != 0);
        }

        [Test]
        public void RuntimeConfiguration_ServerWithoutSettings_DefaultsToProcessConsole()
        {
            LoggingRuntimeConfiguration configuration = LoggingRuntimeConfiguration.Create(
                LoggingSettingsResolution.BuiltInDefaults(),
                LoggingPlatformCapabilities.All & ~LoggingPlatformCapabilities.SupportsUnityConsoleSink);

            Assert.IsFalse(configuration.UseUnityConsole);
            Assert.IsTrue(configuration.UseProcessConsole);
            Assert.IsFalse(configuration.UseFileSink);
            Assert.AreEqual(LoggingConfigurationAdjustment.None, configuration.Adjustments);
        }

        [Test]
        public void RuntimeConfiguration_DefaultCapabilities_CopiesSettingsWithoutAdjustments()
        {
            LoggingSettings settings = CreateSettings("desktop-profile");

            LoggingRuntimeConfiguration configuration = LoggingRuntimeConfiguration.Create(
                LoggingSettingsResolution.FromProvider(settings, "desktop-profile"),
                LoggingPlatformCapabilities.All);

            Assert.AreEqual(LoggingConfigurationAdjustment.None, configuration.Adjustments);
            Assert.IsTrue(configuration.UseUnityConsole);
            Assert.IsFalse(configuration.UseProcessConsole);
            Assert.IsFalse(configuration.UseFileSink);
            Assert.IsTrue(configuration.UseThreadedPipeline);
            Assert.IsTrue(configuration.HasFilteringOverride);
            Assert.AreEqual(settings.maxQueuedMessages, configuration.PipelineOptions.MaxQueuedMessages);
            Assert.AreEqual(settings.unityConsoleMaxQueuedMessages, configuration.UnityConsoleOptions.MaxQueuedMessages);
            Assert.AreEqual(settings.minimumSeverity, configuration.MinimumSeverity);
            Assert.AreEqual(settings.categoryFilter, configuration.CategoryFilter);
        }

        [Test]
        public void RuntimeConfiguration_InvalidUnityHandoffBlock_FailsValidation()
        {
            LoggingSettings settings = CreateSettings("invalid-profile");
            settings.unityConsoleOverflowPolicy = LogQueueOverflowPolicy.Block;

            Assert.Throws<ArgumentOutOfRangeException>(() =>
            {
                LoggingRuntimeConfiguration.Create(
                    LoggingSettingsResolution.FromProvider(settings, "invalid-profile"),
                    LoggingPlatformCapabilities.All);
            });
        }

        [Test]
        public void Initialize_UsesRegisteredProvider_AndReportsSourceMetadata()
        {
            LoggingSettings providerSettings = CreateSettings("provider-profile");
            providerSettings.executionMode = LoggingSettings.ExecutionMode.SingleThreaded;
            providerSettings.registerUnityConsoleLogSink = true;
            providerSettings.registerConsoleLogSink = false;
            providerSettings.registerFileLogSink = false;
            LoggingSettingsResolver.SetProvider(new LoggingSettingsAssetProvider(
                providerSettings,
                "provider-profile"));

            LoggingInitializationResult result = LoggingBootstrap.Initialize();

            Assert.IsTrue(result.IsInitialized);
            Assert.AreEqual(LoggingSettingsSourceKind.RegisteredProvider, result.SettingsSource);
            Assert.AreEqual("provider-profile", result.SettingsProfileId);
            Assert.AreEqual(LoggingConfigurationAdjustment.None, result.PlatformAdjustments);
        }

        [Test]
        public void Initialize_ExplicitSettings_ReportsExplicitSourceMetadata()
        {
            LoggingSettings explicitSettings = CreateSettings("explicit-profile");
            explicitSettings.executionMode = LoggingSettings.ExecutionMode.SingleThreaded;
            explicitSettings.registerUnityConsoleLogSink = true;
            explicitSettings.registerConsoleLogSink = false;
            explicitSettings.registerFileLogSink = false;
            LoggingSettingsResolver.SetProvider(new FixedProvider(
                LoggingSettingsResolution.BuiltInDefaults("provider")));

            LoggingInitializationResult result = LoggingBootstrap.Initialize(explicitSettings);

            Assert.IsTrue(result.IsInitialized);
            Assert.AreEqual(LoggingSettingsSourceKind.ExplicitInstance, result.SettingsSource);
            Assert.AreEqual("explicit-profile", result.SettingsProfileId);
            Assert.AreEqual(LoggingConfigurationAdjustment.None, result.PlatformAdjustments);
        }

        private LoggingSettings CreateSettings(string name)
        {
            var settings = ScriptableObject.CreateInstance<LoggingSettings>();
            settings.name = name;
            _createdSettings.Add(settings);
            return settings;
        }

        private sealed class FixedProvider : ILoggingSettingsProvider
        {
            private readonly LoggingSettingsResolution _resolution;
            private readonly bool _applies;

            internal FixedProvider(LoggingSettingsResolution resolution, bool applies = true)
            {
                _resolution = resolution;
                _applies = applies;
            }

            public bool TryResolve(out LoggingSettingsResolution resolution)
            {
                if (!_applies)
                {
                    resolution = default;
                    return false;
                }

                resolution = _resolution;
                return true;
            }
        }
    }
}
