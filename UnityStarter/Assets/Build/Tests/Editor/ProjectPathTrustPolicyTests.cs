using System;
using System.Diagnostics;
using System.IO;
using Build.Pipeline.Editor;
using NUnit.Framework;

namespace Build.Pipeline.Tests.Editor
{
    /// <summary>
    /// Locks the reparse-point rejection shared by every trusted-root check.
    /// A junction below an anchor must be found before a caller resolves it.
    /// </summary>
    public sealed class ProjectPathTrustPolicyTests
    {
        private string sandbox;
        private string junctionPath;

        [SetUp]
        public void SetUp()
        {
            sandbox = Path.Combine(
                Path.GetTempPath(),
                "build-path-trust-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(sandbox);
        }

        [TearDown]
        public void TearDown()
        {
            DeleteJunction();
            if (sandbox != null && Directory.Exists(sandbox))
            {
                Directory.Delete(sandbox, true);
            }

            sandbox = null;
        }

        [Test]
        public void FindReparsePoint_RealDirectoryChain_ReturnsNull()
        {
            string anchor = Path.Combine(sandbox, "project");
            string target = Path.Combine(anchor, "Assets", "Generated");
            Directory.CreateDirectory(target);

            Assert.That(
                ProjectPathTrustPolicy.FindReparsePoint(
                    anchor,
                    target,
                    includeAnchor: true),
                Is.Null);
        }

        [Test]
        public void FindReparsePoint_JunctionBelowAnchor_ReturnsTheJunction()
        {
            string anchor = CreateAnchorWithJunction("Assets");

            string found = ProjectPathTrustPolicy.FindReparsePoint(
                anchor,
                Path.Combine(junctionPath, "NotCreatedYet"),
                includeAnchor: false);

            Assert.That(found, Is.EqualTo(junctionPath));
        }

        [Test]
        public void RejectReparsePoint_Junction_ThrowsWithTheOffendingPath()
        {
            CreateAnchorWithJunction(string.Empty);

            var exception = Assert.Throws<InvalidOperationException>(
                () => ProjectPathTrustPolicy.RejectReparsePoint(
                    junctionPath,
                    "Test directory"));

            StringAssert.Contains(
                "symbolic link or reparse point",
                exception.Message);
        }

        private string CreateAnchorWithJunction(string relativeParent)
        {
            string anchor = Path.Combine(sandbox, "project");
            string outside = Path.Combine(sandbox, "outside");
            Directory.CreateDirectory(outside);
            Directory.CreateDirectory(anchor);
            string parent = string.IsNullOrEmpty(relativeParent)
                ? anchor
                : Path.Combine(anchor, relativeParent);
            Directory.CreateDirectory(parent);
            junctionPath = Path.Combine(parent, "linked");
            CreateDirectoryLink(junctionPath, outside);
            return anchor;
        }

        private void DeleteJunction()
        {
            if (string.IsNullOrEmpty(junctionPath)
                || (!Directory.Exists(junctionPath)
                    && !File.Exists(junctionPath)))
            {
                return;
            }

            try
            {
                Directory.Delete(junctionPath, false);
            }
            catch (IOException)
            {
                File.Delete(junctionPath);
            }

            junctionPath = null;
        }

        private static void CreateDirectoryLink(string linkPath, string targetPath)
        {
            bool windows = Path.DirectorySeparatorChar == '\\';
            var startInfo = new ProcessStartInfo
            {
                FileName = windows
                    ? Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe"
                    : "/bin/ln",
                Arguments = windows
                    ? $"/d /c mklink /J \"{linkPath}\" \"{targetPath}\""
                    : $"-s \"{targetPath}\" \"{linkPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using (Process process = Process.Start(startInfo))
            {
                string standardOutput = process.StandardOutput.ReadToEnd();
                string standardError = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.That(
                    process.ExitCode,
                    Is.Zero,
                    $"Failed to create a test reparse point. Output: {standardOutput} Error: {standardError}");
            }
        }
    }
}
