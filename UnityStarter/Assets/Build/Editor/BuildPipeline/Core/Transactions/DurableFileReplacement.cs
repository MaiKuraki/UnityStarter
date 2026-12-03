using System;
using System.IO;
using System.Threading;

namespace Build.Pipeline.Editor
{
    internal static class DurableFileReplacement
    {
        private const int MaximumAttempts = 8;
        private const int InitialRetryDelayMilliseconds = 50;
        private const int MaximumRetryDelayMilliseconds = 2000;
        private const int ErrorAccessDenied = 5;
        private const int ErrorSharingViolation = 32;
        private const int ErrorLockViolation = 33;
        private const int ErrorUnableToRemoveReplaced = 1175;

        internal static void Replace(
            string sourcePath,
            string destinationPath,
            string description)
        {
            if (string.IsNullOrWhiteSpace(description))
            {
                throw new ArgumentException("Replacement description is required.", nameof(description));
            }

            int retryDelayMilliseconds = InitialRetryDelayMilliseconds;
            for (int attempt = 1; attempt <= MaximumAttempts; attempt++)
            {
                try
                {
                    File.Replace(sourcePath, destinationPath, null);
                    return;
                }
                catch (Exception exception) when (
                    IsTransientWindowsReplacementFailure(exception))
                {
                    if (attempt == MaximumAttempts)
                    {
                        int nativeError = exception.HResult & 0xFFFF;
                        throw new IOException(
                            $"Failed to replace {description} after {MaximumAttempts} attempts "
                            + $"because Windows kept the destination locked. "
                            + $"NativeError={nativeError}, Destination='{destinationPath}'. "
                            + "Close processes using the build workspace and exclude the build "
                            + "root from antivirus or indexing scans.",
                            exception);
                    }

                    // Windows ReplaceFile can fail while an external scanner briefly holds the target.
                    Thread.Sleep(retryDelayMilliseconds);
                    retryDelayMilliseconds = Math.Min(
                        retryDelayMilliseconds * 2,
                        MaximumRetryDelayMilliseconds);
                }
            }
        }

        private static bool IsTransientWindowsReplacementFailure(Exception exception)
        {
            if (Path.DirectorySeparatorChar != '\\'
                || (!(exception is IOException)
                    && !(exception is UnauthorizedAccessException)))
            {
                return false;
            }

            int nativeError = exception.HResult & 0xFFFF;
            return nativeError == ErrorAccessDenied
                   || nativeError == ErrorSharingViolation
                   || nativeError == ErrorLockViolation
                   || nativeError == ErrorUnableToRemoveReplaced;
        }
    }
}
