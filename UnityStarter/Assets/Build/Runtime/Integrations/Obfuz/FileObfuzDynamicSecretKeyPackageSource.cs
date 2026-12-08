using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Build.Pipeline.Integrations.Obfuz.Runtime
{
    /// <summary>
    /// Reads a dynamic-key package from a local file. This adapter supports
    /// embedded packages and offline validation without changing the resolver.
    /// </summary>
    public sealed class FileObfuzDynamicSecretKeyPackageSource
        : IObfuzDynamicSecretKeyPackageSource
    {
        private readonly string packagePath;

        public FileObfuzDynamicSecretKeyPackageSource(string packagePath)
        {
            if (string.IsNullOrWhiteSpace(packagePath))
            {
                throw new ArgumentException(
                    "Dynamic-key package path is required.",
                    nameof(packagePath));
            }

            this.packagePath = Path.GetFullPath(packagePath);
        }

        public async Task<ArraySegment<byte>> ReadAsync(
            int maximumBytes,
            CancellationToken cancellationToken)
        {
            if (maximumBytes <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumBytes));
            }

            cancellationToken.ThrowIfCancellationRequested();
            var info = new FileInfo(packagePath);
            if (!info.Exists)
            {
                throw new FileNotFoundException(
                    "Dynamic-key package was not found.",
                    packagePath);
            }

            if (info.Length <= 0 || info.Length > maximumBytes)
            {
                throw new InvalidDataException(
                    $"Dynamic-key package length must be between 1 and " +
                    $"{maximumBytes} bytes.");
            }

            byte[] buffer = new byte[maximumBytes + 1];
            int total = 0;
            using (var stream = new FileStream(
                       packagePath,
                       FileMode.Open,
                       FileAccess.Read,
                       FileShare.Read,
                       16 * 1024,
                       FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                while (total < buffer.Length)
                {
                    int count = await stream.ReadAsync(
                            buffer,
                            total,
                            buffer.Length - total,
                            cancellationToken)
                        .ConfigureAwait(false);
                    if (count == 0)
                    {
                        break;
                    }

                    total += count;
                }
            }

            if (total <= 0 || total > maximumBytes)
            {
                Array.Clear(buffer, 0, buffer.Length);
                throw new InvalidDataException(
                    $"Dynamic-key package length must be between 1 and " +
                    $"{maximumBytes} bytes.");
            }

            return new ArraySegment<byte>(buffer, 0, total);
        }
    }
}
