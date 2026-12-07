using System;
using System.Threading;
using System.Threading.Tasks;

namespace Build.Pipeline.Integrations.Obfuz.Runtime
{
    /// <summary>
    /// Supplies one encoded dynamic-key package. The returned buffer is owned by
    /// the caller and is cleared after validation or failure.
    /// </summary>
    public interface IObfuzDynamicSecretKeyPackageSource
    {
        Task<ArraySegment<byte>> ReadAsync(
            int maximumBytes,
            CancellationToken cancellationToken);
    }
}
