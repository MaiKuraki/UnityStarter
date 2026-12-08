using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Build.Pipeline.Integrations.Obfuz.Runtime
{
    /// <summary>
    /// Resolves, validates, and installs one dynamic Obfuz secret. Instances own
    /// their initialization state and never store or return secret key bytes.
    /// </summary>
    public sealed class ObfuzDynamicSecretKeyResolver
    {
        private const int DefaultMaximumPackageBytes = 64 * 1024;

        private readonly IObfuzDynamicSecretKeyPackageSource packageSource;
        private readonly Action<byte[]> installSecretKey;
        private readonly string expectedKeyId;
        private readonly string expectedTarget;
        private readonly string expectedScriptingBackend;
        private readonly string[] expectedAssemblyScope;
        private readonly int maximumPackageBytes;
        private Task<ObfuzDynamicSecretKeyInitialization> initializationTask;
        private int initialized;

        public ObfuzDynamicSecretKeyResolver(
            IObfuzDynamicSecretKeyPackageSource packageSource,
            string expectedKeyId,
            string expectedTarget,
            string expectedScriptingBackend,
            IReadOnlyList<string> expectedAssemblyScope,
            Action<byte[]> installSecretKey,
            int maximumPackageBytes = DefaultMaximumPackageBytes)
        {
            this.packageSource = packageSource
                ?? throw new ArgumentNullException(nameof(packageSource));
            this.installSecretKey = installSecretKey
                ?? throw new ArgumentNullException(nameof(installSecretKey));
            this.expectedKeyId = RequireIdentity(
                expectedKeyId,
                nameof(expectedKeyId),
                "expected dynamic-key ID");
            this.expectedTarget = RequireIdentity(
                expectedTarget,
                nameof(expectedTarget),
                "expected dynamic-key target");
            this.expectedScriptingBackend = RequireIdentity(
                expectedScriptingBackend,
                nameof(expectedScriptingBackend),
                "expected dynamic-key scripting backend");
            this.expectedAssemblyScope = NormalizeScope(
                expectedAssemblyScope);
            if (maximumPackageBytes <= 0
                || maximumPackageBytes > DefaultMaximumPackageBytes)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumPackageBytes));
            }

            this.maximumPackageBytes = maximumPackageBytes;
        }

        public bool IsInitialized => Volatile.Read(ref initialized) != 0;

        public Task<ObfuzDynamicSecretKeyInitialization> InitializeAsync(
            CancellationToken cancellationToken)
        {
            Task<ObfuzDynamicSecretKeyInitialization> current =
                Volatile.Read(ref initializationTask);
            if (current != null)
            {
                return current;
            }

            var completion =
                new TaskCompletionSource<ObfuzDynamicSecretKeyInitialization>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            Task<ObfuzDynamicSecretKeyInitialization> candidate =
                completion.Task;
            Task<ObfuzDynamicSecretKeyInitialization> winner =
                Interlocked.CompareExchange(
                    ref initializationTask,
                    candidate,
                    null);
            if (winner != null)
            {
                return winner;
            }

            _ = RunInitializationAsync(completion, cancellationToken);
            return candidate;
        }

        public async Task<T> InitializeAndLoadAsync<T>(
            Func<T> loadProtectedAssembly,
            CancellationToken cancellationToken)
        {
            if (loadProtectedAssembly == null)
            {
                throw new ArgumentNullException(nameof(loadProtectedAssembly));
            }

            await InitializeAsync(cancellationToken).ConfigureAwait(true);
            return loadProtectedAssembly();
        }

        private async Task RunInitializationAsync(
            TaskCompletionSource<ObfuzDynamicSecretKeyInitialization> completion,
            CancellationToken cancellationToken)
        {
            ArraySegment<byte> package = default;
            byte[] secretKey = null;
            try
            {
                package = await packageSource.ReadAsync(
                        maximumPackageBytes,
                        cancellationToken)
                    .ConfigureAwait(true);
                if (package.Array == null
                    || package.Count <= 0
                    || package.Count > maximumPackageBytes)
                {
                    throw new InvalidDataException(
                        $"Dynamic-key package length must be between 1 and " +
                        $"{maximumPackageBytes} bytes.");
                }

                if (!ObfuzDynamicSecretKeyPackage.TryRead(
                        package,
                        expectedKeyId,
                        expectedTarget,
                        expectedScriptingBackend,
                        expectedAssemblyScope,
                        out secretKey,
                        out ObfuzDynamicSecretKeyPackageMetadata metadata,
                        out string error))
                {
                    throw new InvalidDataException(error);
                }

                try
                {
                    installSecretKey(secretKey);
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        "Obfuz dynamic secret installation failed before " +
                        "protected assembly loading.",
                        exception);
                }

                secretKey = null;
                Volatile.Write(ref initialized, 1);
                completion.TrySetResult(
                    new ObfuzDynamicSecretKeyInitialization(metadata));
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                completion.TrySetCanceled(cancellationToken);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
            finally
            {
                Clear(secretKey);
                Clear(package.Array);
            }
        }

        private static void Clear(byte[] bytes)
        {
            if (bytes == null)
            {
                return;
            }

            Array.Clear(bytes, 0, bytes.Length);
        }

        private static string RequireIdentity(
            string value,
            string parameterName,
            string displayName)
        {
            string normalized = value?.Trim();
            if (string.IsNullOrEmpty(normalized))
            {
                throw new ArgumentException(
                    $"{displayName} is required.",
                    parameterName);
            }

            return normalized;
        }

        private static string[] NormalizeScope(
            IReadOnlyList<string> assemblyScope)
        {
            if (assemblyScope == null || assemblyScope.Count <= 0)
            {
                throw new ArgumentException(
                    "Expected dynamic assembly scope is required.",
                    nameof(assemblyScope));
            }

            var normalized = new string[assemblyScope.Count];
            for (int index = 0; index < assemblyScope.Count; index++)
            {
                normalized[index] = RequireIdentity(
                    assemblyScope[index],
                    nameof(assemblyScope),
                    "expected dynamic assembly");
            }

            Array.Sort(normalized, StringComparer.Ordinal);
            for (int index = 1; index < normalized.Length; index++)
            {
                if (string.Equals(
                        normalized[index - 1],
                        normalized[index],
                        StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        $"Expected dynamic assembly scope contains duplicate " +
                        $"'{normalized[index]}'.",
                        nameof(assemblyScope));
                }
            }

            return normalized;
        }
    }

    public sealed class ObfuzDynamicSecretKeyInitialization
    {
        internal ObfuzDynamicSecretKeyInitialization(
            ObfuzDynamicSecretKeyPackageMetadata metadata)
        {
            if (metadata == null)
            {
                throw new ArgumentNullException(nameof(metadata));
            }

            KeyId = metadata.KeyId;
            Target = metadata.Target;
            ScriptingBackend = metadata.ScriptingBackend;
            AssemblyScope = metadata.AssemblyScope;
        }

        public string KeyId { get; }
        public string Target { get; }
        public string ScriptingBackend { get; }
        public IReadOnlyList<string> AssemblyScope { get; }
    }
}
