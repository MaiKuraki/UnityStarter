using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Build.Pipeline.Integrations.Obfuz.Runtime
{
    /// <summary>
    /// Downloads one package through UnityWebRequest while retaining at most the
    /// resolver-provided byte budget.
    /// </summary>
    public sealed class UnityWebRequestObfuzDynamicSecretKeyPackageSource
        : IObfuzDynamicSecretKeyPackageSource
    {
        private readonly string packageUrl;
        private readonly int timeoutSeconds;

        public UnityWebRequestObfuzDynamicSecretKeyPackageSource(
            string packageUrl,
            int timeoutSeconds)
        {
            if (string.IsNullOrWhiteSpace(packageUrl))
            {
                throw new ArgumentException(
                    "Dynamic-key package URL is required.",
                    nameof(packageUrl));
            }

            if (!Uri.TryCreate(
                    packageUrl,
                    UriKind.Absolute,
                    out Uri parsedUrl)
                || (parsedUrl.Scheme != Uri.UriSchemeHttps
                    && parsedUrl.Scheme != Uri.UriSchemeHttp))
            {
                throw new ArgumentException(
                    "Dynamic-key package URL must be an absolute HTTP or HTTPS URL.",
                    nameof(packageUrl));
            }

            if (timeoutSeconds <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
            }

            this.packageUrl = packageUrl;
            this.timeoutSeconds = timeoutSeconds;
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
            var handler = new BoundedDownloadHandler(maximumBytes);
            using (var request = new UnityWebRequest(
                       packageUrl,
                       UnityWebRequest.kHttpVerbGET))
            {
                request.downloadHandler = handler;
                request.timeout = timeoutSeconds;
                request.disposeDownloadHandlerOnDispose = true;
                UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                await WaitForCompletionAsync(
                        operation,
                        request,
                        cancellationToken)
                    .ConfigureAwait(true);

                if (handler.ExceededLimit)
                {
                    throw new InvalidDataException(
                        $"Dynamic-key package exceeds the {maximumBytes}-byte limit.");
                }

                if (request.result != UnityWebRequest.Result.Success)
                {
                    throw new InvalidOperationException(
                        $"Dynamic-key package download failed: " +
                        $"{request.responseCode} {request.error}");
                }

                return handler.DetachBuffer();
            }
        }

        private static Task WaitForCompletionAsync(
            UnityWebRequestAsyncOperation operation,
            UnityWebRequest request,
            CancellationToken cancellationToken)
        {
            var completion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            Action<AsyncOperation> completed = _ =>
                completion.TrySetResult(true);
            operation.completed += completed;
            CancellationTokenRegistration registration =
                cancellationToken.Register(request.Abort);
            if (operation.isDone)
            {
                completion.TrySetResult(true);
            }

            return AwaitCompletionAsync(
                operation,
                request,
                cancellationToken,
                completed,
                registration,
                completion);
        }

        private static async Task AwaitCompletionAsync(
            UnityWebRequestAsyncOperation operation,
            UnityWebRequest request,
            CancellationToken cancellationToken,
            Action<AsyncOperation> completed,
            CancellationTokenRegistration registration,
            TaskCompletionSource<bool> completion)
        {
            try
            {
                await completion.Task.ConfigureAwait(true);
            }
            finally
            {
                operation.completed -= completed;
                registration.Dispose();
            }

            if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }
        }

        private sealed class BoundedDownloadHandler : DownloadHandlerScript
        {
            private byte[] buffer;
            private int length;

            internal BoundedDownloadHandler(int maximumBytes)
                : base(new byte[16 * 1024])
            {
                buffer = new byte[checked(maximumBytes + 1)];
            }

            internal bool ExceededLimit { get; private set; }

            protected override bool ReceiveData(
                byte[] data,
                int dataLength)
            {
                if (data == null || dataLength <= 0)
                {
                    return true;
                }

                if (dataLength > buffer.Length - length)
                {
                    ExceededLimit = true;
                    return false;
                }

                Buffer.BlockCopy(data, 0, buffer, length, dataLength);
                length += dataLength;
                return true;
            }

            internal ArraySegment<byte> DetachBuffer()
            {
                if (ExceededLimit)
                {
                    throw new InvalidDataException(
                        "Dynamic-key package exceeded its download budget.");
                }

                byte[] detached = buffer;
                int detachedLength = length;
                buffer = null;
                length = 0;
                return new ArraySegment<byte>(detached, 0, detachedLength);
            }

            public override void Dispose()
            {
                if (buffer != null)
                {
                    Array.Clear(buffer, 0, buffer.Length);
                    buffer = null;
                    length = 0;
                }

                base.Dispose();
            }
        }
    }
}
