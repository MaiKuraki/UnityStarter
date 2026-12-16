#if CYCLONEGAMES_HAS_YOOASSET
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

using Cysharp.Threading.Tasks;

namespace CycloneGames.AssetManagement.Runtime
{
    internal static class YooAssetHex
    {
        internal static string FormatSha256(byte[] digest)
        {
            if (digest == null || digest.Length == 0)
            {
                return string.Empty;
            }

            var chars = new char[digest.Length * 2];
            for (int i = 0; i < digest.Length; i++)
            {
                byte value = digest[i];
                int high = value >> 4;
                int low = value & 0x0f;
                chars[i * 2] = (char)(high < 10 ? '0' + high : 'a' + high - 10);
                chars[i * 2 + 1] = (char)(low < 10 ? '0' + low : 'a' + low - 10);
            }

            return new string(chars);
        }
    }

    internal interface IYooAssetObservedOptions
    {
        YooAssetManifestObservation Observation { get; }
    }

    internal sealed class YooAssetManifestObservation
    {
        private readonly byte[] _digest = new byte[32];
        private int _byteLength;
        private bool _capturing;
        private bool _hasDigest;

        internal void BeginCapture()
        {
            _byteLength = 0;
            _hasDigest = false;
            _capturing = true;
        }

        internal void Record(byte[] bytes, int byteCount)
        {
            if (!_capturing || bytes == null || byteCount <= 0)
            {
                return;
            }

            using SHA256 algorithm = SHA256.Create();
            byte[] digest = algorithm.ComputeHash(bytes, 0, byteCount);
            Buffer.BlockCopy(digest, 0, _digest, 0, digest.Length);
            _byteLength = byteCount;
            _hasDigest = true;
        }

        internal bool EndCapture(out string sha256Hex, out int byteLength)
        {
            _capturing = false;
            if (!_hasDigest)
            {
                sha256Hex = string.Empty;
                byteLength = 0;
                return false;
            }

            sha256Hex = YooAssetHex.FormatSha256(_digest);
            byteLength = _byteLength;
            return true;
        }
    }

    internal sealed class YooAssetManifestVerifierBridge : global::YooAsset.IManifestDecryptor
    {
        private readonly IManifestIntegrityVerifier _verifier;
        private readonly YooAssetManifestObservation _observation;

        internal YooAssetManifestVerifierBridge(
            IManifestIntegrityVerifier verifier,
            YooAssetManifestObservation observation)
        {
            _verifier = verifier;
            _observation = observation;
        }

        public byte[] Decrypt(byte[] fileData)
        {
            if (fileData != null && _verifier != null && !_verifier.VerifyManifest(fileData, fileData.Length))
            {
                throw new InvalidDataException("Manifest bytes were rejected by the integrity verifier.");
            }

            if (fileData != null)
            {
                _observation?.Record(fileData, fileData.Length);
            }

            // YooAsset uses the returned array as the manifest source. Returning the same array
            // keeps verification allocation-free apart from digest capture and the verifier's work.
            return fileData;
        }
    }

    internal sealed class YooAssetRemoteServiceBridge : global::YooAsset.IRemoteService
    {
        private readonly Func<string, IReadOnlyList<string>> _resolver;

        internal YooAssetRemoteServiceBridge(Func<string, IReadOnlyList<string>> resolver)
        {
            _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        }

        public IReadOnlyList<string> GetRemoteUrls(string fileName)
        {
            IReadOnlyList<string> urls = _resolver(fileName);
            if (urls == null || urls.Count == 0)
            {
                throw new InvalidOperationException(
                    "The configured remote URL resolver returned no candidate URLs for the requested package file.");
            }

            return urls;
        }
    }

    /// <summary>
    /// Builds provider-owned YooAsset initialization options so product composition code does
    /// not reference YooAsset types directly.
    /// </summary>
    public sealed class YooAssetPackageOptionsBuilder
    {
        private enum PackageMode : byte
        {
            Editor = 0,
            Host = 1,
            Web = 2,
        }

        private const int MAX_BUNDLE_LOADING_CONCURRENCY = 64;

        private readonly PackageMode _mode;
        private readonly Func<string, IReadOnlyList<string>> _remoteUrlResolver;
        private readonly string _packageRoot;
        private readonly string _builtinUnpackRoot;
        private readonly bool _disableUnityWebCache;

        private bool _builtinOnly;
        private bool _remoteContentOnly;
        private int _bundleLoadingMaxConcurrency;
        private IManifestIntegrityVerifier _manifestVerifier;

        private YooAssetPackageOptionsBuilder(
            PackageMode mode,
            string packageRoot,
            string builtinUnpackRoot,
            Func<string, IReadOnlyList<string>> remoteUrlResolver,
            bool disableUnityWebCache)
        {
            _mode = mode;
            _packageRoot = packageRoot;
            _builtinUnpackRoot = builtinUnpackRoot;
            _remoteUrlResolver = remoteUrlResolver;
            _disableUnityWebCache = disableUnityWebCache;
        }

        public static YooAssetPackageOptionsBuilder CreateEditor(string packageRoot)
        {
            if (string.IsNullOrWhiteSpace(packageRoot))
            {
                throw new ArgumentException("Editor simulation package root is required.", nameof(packageRoot));
            }

            return new YooAssetPackageOptionsBuilder(
                PackageMode.Editor,
                packageRoot,
                builtinUnpackRoot: null,
                remoteUrlResolver: null,
                disableUnityWebCache: false);
        }

        public static YooAssetPackageOptionsBuilder CreateHost(
            string packageRoot,
            Func<string, IReadOnlyList<string>> remoteUrlResolver,
            string builtinUnpackRoot = null,
            bool disableUnityWebCache = false)
        {
            if (string.IsNullOrWhiteSpace(packageRoot))
            {
                throw new ArgumentException("Host cache package root is required.", nameof(packageRoot));
            }

            if (remoteUrlResolver == null)
            {
                throw new ArgumentNullException(nameof(remoteUrlResolver));
            }

            return new YooAssetPackageOptionsBuilder(
                PackageMode.Host,
                packageRoot,
                builtinUnpackRoot,
                remoteUrlResolver,
                disableUnityWebCache);
        }

        public static YooAssetPackageOptionsBuilder CreateWeb(
            Func<string, IReadOnlyList<string>> remoteUrlResolver,
            bool disableUnityWebCache = false)
        {
            if (remoteUrlResolver == null)
            {
                throw new ArgumentNullException(nameof(remoteUrlResolver));
            }

            return new YooAssetPackageOptionsBuilder(
                PackageMode.Web,
                packageRoot: null,
                builtinUnpackRoot: null,
                remoteUrlResolver,
                disableUnityWebCache);
        }

        public YooAssetPackageOptionsBuilder WithBuiltinOnly()
        {
            _builtinOnly = true;
            return this;
        }

        public YooAssetPackageOptionsBuilder WithRemoteContentOnly()
        {
            _remoteContentOnly = true;
            return this;
        }

        public YooAssetPackageOptionsBuilder WithManifestVerifier(IManifestIntegrityVerifier verifier)
        {
            _manifestVerifier = verifier ?? throw new ArgumentNullException(nameof(verifier));
            return this;
        }

        public YooAssetPackageOptionsBuilder WithBundleLoadingMaxConcurrency(int maxConcurrency)
        {
            if (maxConcurrency <= 0 || maxConcurrency > MAX_BUNDLE_LOADING_CONCURRENCY)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxConcurrency),
                    $"Bundle loading concurrency must be between 1 and {MAX_BUNDLE_LOADING_CONCURRENCY}.");
            }

            _bundleLoadingMaxConcurrency = maxConcurrency;
            return this;
        }

        private sealed class ObservedEditorOptions : global::YooAsset.EditorSimulateModeOptions, IYooAssetObservedOptions
        {
            private readonly YooAssetManifestObservation _observation;

            internal ObservedEditorOptions(YooAssetManifestObservation observation)
            {
                _observation = observation;
            }

            YooAssetManifestObservation IYooAssetObservedOptions.Observation => _observation;
        }

        private sealed class ObservedOfflineOptions : global::YooAsset.OfflinePlayModeOptions, IYooAssetObservedOptions
        {
            private readonly YooAssetManifestObservation _observation;

            internal ObservedOfflineOptions(YooAssetManifestObservation observation)
            {
                _observation = observation;
            }

            YooAssetManifestObservation IYooAssetObservedOptions.Observation => _observation;
        }

        private sealed class ObservedHostOptions : global::YooAsset.HostPlayModeOptions, IYooAssetObservedOptions
        {
            private readonly YooAssetManifestObservation _observation;

            internal ObservedHostOptions(YooAssetManifestObservation observation)
            {
                _observation = observation;
            }

            YooAssetManifestObservation IYooAssetObservedOptions.Observation => _observation;
        }

        private sealed class ObservedWebOptions : global::YooAsset.WebPlayModeOptions, IYooAssetObservedOptions
        {
            private readonly YooAssetManifestObservation _observation;

            internal ObservedWebOptions(YooAssetManifestObservation observation)
            {
                _observation = observation;
            }

            YooAssetManifestObservation IYooAssetObservedOptions.Observation => _observation;
        }

        public AssetPackageInitOptions Build()
        {
            if (_builtinOnly && _remoteContentOnly)
            {
                throw new InvalidOperationException(
                    "YooAsset package options cannot be both builtin-only and remote-content-only.");
            }

            var observation = new YooAssetManifestObservation();
            var decryptor = new YooAssetManifestVerifierBridge(_manifestVerifier, observation);
            global::YooAsset.InitializePackageOptions options = CreateProviderOptions(decryptor, observation);
            if (_bundleLoadingMaxConcurrency > 0)
            {
                options.BundleLoadingMaxConcurrency = _bundleLoadingMaxConcurrency;
            }

            return new AssetPackageInitOptions(providerOptions: options);
        }

        private global::YooAsset.InitializePackageOptions CreateProviderOptions(
            global::YooAsset.IManifestDecryptor decryptor,
            YooAssetManifestObservation observation)
        {
            switch (_mode)
            {
                case PackageMode.Editor:
                    return new ObservedEditorOptions(observation)
                    {
                        EditorFileSystemParameters =
                            global::YooAsset.FileSystemParameters.CreateDefaultEditorFileSystemParameters(_packageRoot),
                    };

                case PackageMode.Host:
                    return CreateHostOptions(decryptor, observation);

                case PackageMode.Web:
                    return CreateWebOptions(decryptor, observation);

                default:
                    throw new InvalidOperationException("Unsupported YooAsset package mode.");
            }
        }

        private global::YooAsset.InitializePackageOptions CreateHostOptions(
            global::YooAsset.IManifestDecryptor decryptor,
            YooAssetManifestObservation observation)
        {
            global::YooAsset.FileSystemParameters builtin = null;
            if (!_remoteContentOnly)
            {
                builtin = global::YooAsset.FileSystemParameters.CreateDefaultBuiltinFileSystemParameters();
                if (!string.IsNullOrWhiteSpace(_builtinUnpackRoot))
                {
                    builtin.AddParameter(
                        global::YooAsset.EFileSystemParameter.UnpackFileSystemRoot,
                        _builtinUnpackRoot);
                }

                AddDecryptor(builtin, decryptor);
            }

            if (_builtinOnly)
            {
                return new ObservedOfflineOptions(observation)
                {
                    BuiltinFileSystemParameters = builtin,
                };
            }

            global::YooAsset.FileSystemParameters cache =
                global::YooAsset.FileSystemParameters.CreateDefaultSandboxFileSystemParameters(
                    new YooAssetRemoteServiceBridge(_remoteUrlResolver),
                    _packageRoot);
            AddDecryptor(cache, decryptor);
            return new ObservedHostOptions(observation)
            {
                BuiltinFileSystemParameters = builtin,
                CacheFileSystemParameters = cache,
            };
        }

        private global::YooAsset.InitializePackageOptions CreateWebOptions(
            global::YooAsset.IManifestDecryptor decryptor,
            YooAssetManifestObservation observation)
        {
            global::YooAsset.FileSystemParameters webServer = null;
            if (!_remoteContentOnly)
            {
                webServer = global::YooAsset.FileSystemParameters.CreateDefaultWebServerFileSystemParameters(
                    _disableUnityWebCache);
                AddDecryptor(webServer, decryptor);
            }

            global::YooAsset.FileSystemParameters webNetwork = null;
            if (!_builtinOnly)
            {
                webNetwork = global::YooAsset.FileSystemParameters.CreateDefaultWebNetworkFileSystemParameters(
                    new YooAssetRemoteServiceBridge(_remoteUrlResolver),
                    _disableUnityWebCache);
                AddDecryptor(webNetwork, decryptor);
            }

            return new ObservedWebOptions(observation)
            {
                WebServerFileSystemParameters = webServer,
                WebNetworkFileSystemParameters = webNetwork,
            };
        }

        private static void AddDecryptor(
            global::YooAsset.FileSystemParameters parameters,
            global::YooAsset.IManifestDecryptor decryptor)
        {
            if (parameters != null && decryptor != null)
            {
                parameters.AddParameter(
                    global::YooAsset.EFileSystemParameter.ManifestDecryptor,
                    decryptor);
            }
        }
    }
}
#endif
