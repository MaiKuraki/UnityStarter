using System;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    internal static class BuildTestAssetPaths
    {
        internal static string GetSourceDirectory(
            [CallerFilePath] string sourceFilePath = "")
        {
            if (string.IsNullOrWhiteSpace(sourceFilePath))
            {
                throw new ArgumentException(
                    "The test source path is unavailable.",
                    nameof(sourceFilePath));
            }

            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            string sourceDirectory = Path.GetDirectoryName(
                Path.GetFullPath(sourceFilePath));
            string relative = Path.GetRelativePath(
                projectRoot,
                sourceDirectory).Replace('\\', '/');
            if (!relative.StartsWith("Assets/", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"The test source directory is outside Assets: '{sourceFilePath}'.");
            }

            return relative.TrimEnd('/');
        }
    }
}
