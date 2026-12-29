using System;
using System.IO;
using System.Reflection;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;
using UnityEditor.PackageManager;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class SceneContractStaticBoundaryTests
    {
        private static readonly string[] ForbiddenAssemblyReferences =
        {
            "YooAsset",
            "CycloneGames.AssetManagement.Runtime",
            "CycloneGames.UIFramework.Runtime",
            "NEGame.AOT",
            "NEGame.HotUpdate",
            "NEGame.HotUpdate.Entry",
        };

        private static readonly string[] ForbiddenSourceTokens =
        {
            "using System.Linq",
            "System.Linq.",
            "using static",
            "async void",
            "Task.Run",
            "new Thread",
            "ThreadPool",
            "lock (",
            "Resources.Load",
            "Enum.IsDefined",
            "public const",
            "#pragma warning disable",
        };

        [Test]
        public void RuntimeAssembly_StaysProviderNeutral()
        {
            AssemblyName[] references = typeof(ISceneLease).Assembly.GetReferencedAssemblies();
            for (int i = 0; i < references.Length; i++)
            {
                string name = references[i].Name;
                for (int f = 0; f < ForbiddenAssemblyReferences.Length; f++)
                {
                    Assert.That(
                        name,
                        Is.Not.EqualTo(ForbiddenAssemblyReferences[f]),
                        "The scene flow runtime must not reference " + ForbiddenAssemblyReferences[f] + ".");
                }
            }
        }

        [Test]
        public void RuntimeAssembly_HasNoMutableStaticState()
        {
            Type[] types = typeof(ISceneLease).Assembly.GetTypes();
            for (int i = 0; i < types.Length; i++)
            {
                FieldInfo[] fields = types[i].GetFields(
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                for (int f = 0; f < fields.Length; f++)
                {
                    if (fields[f].IsLiteral)
                    {
                        continue;
                    }

                    Assert.That(
                        fields[f].IsInitOnly,
                        Is.True,
                        types[i].FullName + "." + fields[f].Name + " must stay immutable.");
                }
            }
        }

        [Test]
        public void ContractSources_AvoidForbiddenSyntax()
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(ISceneLease).Assembly);
            Assert.That(package, Is.Not.Null, "The scene management package must resolve as a package.");

            string[] roots =
            {
                Path.Combine(package.resolvedPath, "Runtime", "Contracts"),
                Path.Combine(package.resolvedPath, "Runtime", "Diagnostics"),
            };

            for (int r = 0; r < roots.Length; r++)
            {
                string[] files = Directory.GetFiles(roots[r], "*.cs", SearchOption.AllDirectories);
                Assert.That(files.Length, Is.GreaterThan(0), "No contract source found under " + roots[r] + ".");

                for (int i = 0; i < files.Length; i++)
                {
                    string text = File.ReadAllText(files[i]);
                    for (int t = 0; t < ForbiddenSourceTokens.Length; t++)
                    {
                        Assert.That(
                            text.Contains(ForbiddenSourceTokens[t]),
                            Is.False,
                            Path.GetFileName(files[i]) + " must not contain '" + ForbiddenSourceTokens[t] + "'.");
                    }
                }
            }
        }
    }
}
