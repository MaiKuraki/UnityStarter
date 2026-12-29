using System;
using System.IO;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;
using UnityEditor.PackageManager;
using UnityEngine;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    /// <summary>
    /// Keeps the test tree portable. Two ways break portability: a version sensitive engine API used directly,
    /// and a hard reference to an optional package. Version differences must be confined to a single test side
    /// shim file, and every reference to an assembly outside this package must be gated by a
    /// CYCLONEGAMES_HAS_&lt;X&gt; define constraint paired with a version define, with the sources wrapped in the
    /// same macro.
    /// </summary>
    public sealed class SceneTestSourceBoundaryTests
    {
        private static readonly string[] ForbiddenVersionSensitiveTokens =
        {
            "Awaitable",
            ".handle",
        };

        private static readonly string[] AllowedSeriesMacros =
        {
            "CYCLONEGAMES_HAS_",
            "UNITY_EDITOR",
            "UNITY_INCLUDE_TESTS",
        };

        private static readonly string[] ForbiddenDirectLoggingTokens =
        {
            "Debug.Log(",
            "Debug.LogWarning(",
            "Debug.LogError(",
            "Debug.LogException(",
        };

        private static readonly string[] PackageSourceRoots =
        {
            "Runtime",
            "Editor",
            "Tests",
        };

        [Test]
        public void TestSources_ConfineVersionMacrosToASingleShim()
        {
            string[] files = GetTestSources();
            Assert.That(files.Length, Is.GreaterThan(0), "No test source found.");

            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                bool isShim = name.EndsWith("UnityApiCompat.cs", StringComparison.Ordinal);
                string[] lines = File.ReadAllLines(files[i]);

                for (int l = 0; l < lines.Length; l++)
                {
                    string line = lines[l].TrimStart();
                    if (!line.StartsWith("#if", StringComparison.Ordinal) &&
                        !line.StartsWith("#elif", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!isShim && ContainsVersionMacro(line))
                    {
                        Assert.Fail(
                            name + " must not branch on a Unity version macro; version differences belong in a " +
                            "*UnityApiCompat.cs shim.");
                    }

                    if (isShim)
                    {
                        continue;
                    }

                    bool allowed = false;
                    for (int m = 0; m < AllowedSeriesMacros.Length; m++)
                    {
                        if (line.Contains(AllowedSeriesMacros[m]))
                        {
                            allowed = true;
                            break;
                        }
                    }

                    Assert.That(
                        allowed,
                        Is.True,
                        name + " must gate conditional compilation with a CYCLONEGAMES_HAS_<X> macro or a series " +
                        "macro instead of '" + line + "'.");
                }
            }
        }

        [Test]
        public void TestSources_AvoidVersionSensitiveEngineApis()
        {
            string[] files = GetTestSources();
            Assert.That(files.Length, Is.GreaterThan(0), "No test source found.");

            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);

                // Boundary tests quote the forbidden tokens on purpose, so they are not scanned for them.
                if (name.EndsWith("BoundaryTests.cs", StringComparison.Ordinal))
                {
                    continue;
                }

                string text = File.ReadAllText(files[i]);
                for (int t = 0; t < ForbiddenVersionSensitiveTokens.Length; t++)
                {
                    Assert.That(
                        text.Contains(ForbiddenVersionSensitiveTokens[t]),
                        Is.False,
                        name + " must not depend on '" + ForbiddenVersionSensitiveTokens[t] +
                        "'; route the engine surface through the compatibility shim.");
                }
            }
        }

        [Test]
        public void PackageSources_WriteThroughTheLoggingFacade()
        {
            string packageRoot = GetPackageRoot();
            int scanned = 0;

            for (int r = 0; r < PackageSourceRoots.Length; r++)
            {
                string root = Path.Combine(packageRoot, PackageSourceRoots[r]);
                Assert.That(Directory.Exists(root), Is.True, "Missing package directory " + PackageSourceRoots[r] + ".");

                string[] files = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    string name = Path.GetFileName(files[i]);

                    // Boundary tests quote the forbidden tokens on purpose, so they are not scanned for them.
                    if (name.EndsWith("BoundaryTests.cs", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    scanned++;
                    string text = File.ReadAllText(files[i]);
                    for (int t = 0; t < ForbiddenDirectLoggingTokens.Length; t++)
                    {
                        Assert.That(
                            text.Contains(ForbiddenDirectLoggingTokens[t]),
                            Is.False,
                            name + " must write through the CycloneGames.Logging facade instead of '" +
                            ForbiddenDirectLoggingTokens[t] + "'.");
                    }
                }
            }

            Assert.That(scanned, Is.GreaterThan(0), "No package source found.");
        }

        [Test]
        public void OptionalPackageReferences_AreGatedByDefineConstraintsAndSourceMacros()
        {
            string root = GetTestsRoot();
            string[] assemblyDefinitions = Directory.GetFiles(root, "*.asmdef", SearchOption.AllDirectories);
            Assert.That(assemblyDefinitions.Length, Is.GreaterThan(0), "No test assembly definition found.");

            for (int i = 0; i < assemblyDefinitions.Length; i++)
            {
                string path = assemblyDefinitions[i];
                string name = Path.GetFileName(path);
                AssemblyDefinition definition = JsonUtility.FromJson<AssemblyDefinition>(File.ReadAllText(path));
                Assert.That(definition, Is.Not.Null, name + " must be readable JSON.");

                if (!ReferencesAnExternalAssembly(definition))
                {
                    continue;
                }

                Assert.That(
                    HasMacro(definition.defineConstraints),
                    Is.True,
                    name + " references an assembly outside this package and must declare a CYCLONEGAMES_HAS_<X> " +
                    "define constraint.");

                Assert.That(
                    definition.versionDefines != null && definition.versionDefines.Length > 0,
                    Is.True,
                    name + " must pair its define constraint with a version define.");

                string[] sources = Directory.GetFiles(
                    Path.GetDirectoryName(path),
                    "*.cs",
                    SearchOption.AllDirectories);

                for (int s = 0; s < sources.Length; s++)
                {
                    if (!string.Equals(
                            FindOwningAssemblyDefinition(sources[s], root),
                            path,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    Assert.That(
                        File.ReadAllText(sources[s]).Contains("#if CYCLONEGAMES_HAS_"),
                        Is.True,
                        Path.GetFileName(sources[s]) + " must be wrapped in the same macro as " + name + ".");
                }
            }
        }

        private static string GetPackageRoot()
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(ISceneLease).Assembly);
            Assert.That(package, Is.Not.Null, "The scene management package must resolve as a package.");
            return package.resolvedPath;
        }

        private static string GetTestsRoot()
        {
            return Path.Combine(GetPackageRoot(), "Tests");
        }

        private static string[] GetTestSources()
        {
            return Directory.GetFiles(GetTestsRoot(), "*.cs", SearchOption.AllDirectories);
        }

        private static bool ContainsVersionMacro(string line)
        {
            const string Prefix = "UNITY_";
            int index = line.IndexOf(Prefix, StringComparison.Ordinal);
            while (index >= 0)
            {
                int digitIndex = index + Prefix.Length;
                if (digitIndex < line.Length && line[digitIndex] >= '0' && line[digitIndex] <= '9')
                {
                    return true;
                }

                index = line.IndexOf(Prefix, index + Prefix.Length, StringComparison.Ordinal);
            }

            return false;
        }

        private static bool ReferencesAnExternalAssembly(AssemblyDefinition definition)
        {
            if (definition.references == null)
            {
                return false;
            }

            for (int i = 0; i < definition.references.Length; i++)
            {
                string reference = definition.references[i];
                if (string.IsNullOrEmpty(reference))
                {
                    continue;
                }

                if (reference.StartsWith("CycloneGames.SceneManagement", StringComparison.Ordinal) ||
                    string.Equals(reference, "UniTask", StringComparison.Ordinal))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private static bool HasMacro(string[] constraints)
        {
            if (constraints == null)
            {
                return false;
            }

            for (int i = 0; i < constraints.Length; i++)
            {
                if (constraints[i] != null && constraints[i].StartsWith("CYCLONEGAMES_HAS_", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string FindOwningAssemblyDefinition(string sourcePath, string root)
        {
            string fullRoot = Path.GetFullPath(root);
            var directory = new DirectoryInfo(Path.GetDirectoryName(sourcePath));
            while (directory != null &&
                   directory.FullName.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
            {
                FileInfo[] candidates = directory.GetFiles("*.asmdef", SearchOption.TopDirectoryOnly);
                if (candidates.Length > 0)
                {
                    return candidates[0].FullName;
                }

                directory = directory.Parent;
            }

            return null;
        }

        [Serializable]
        private sealed class AssemblyDefinition
        {
            public string name;
            public string[] references;
            public string[] defineConstraints;
            public VersionDefine[] versionDefines;
        }

        [Serializable]
        private sealed class VersionDefine
        {
            public string name;
            public string expression;
            public string define;
        }
    }
}
