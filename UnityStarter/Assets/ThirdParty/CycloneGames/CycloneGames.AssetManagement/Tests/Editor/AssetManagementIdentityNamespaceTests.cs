using System.IO;
using NUnit.Framework;

namespace CycloneGames.AssetManagement.Tests.Editor
{
    public sealed class AssetManagementIdentityNamespaceTests
    {
        [Test]
        public void UnityObjectIdentityShim_UsesRuntimeIdentityNamespace()
        {
            string shimPath = Path.Combine(
                Directory.GetCurrentDirectory(),
                "Assets",
                "ThirdParty",
                "CycloneGames",
                "CycloneGames.AssetManagement",
                "Tests",
                "Editor",
                "UnityEngineIdentityShim.cs");

            Assert.That(File.Exists(shimPath), Is.True, shimPath);
            string source = File.ReadAllText(shimPath);
            Assert.That(source, Does.Contain("namespace CycloneGames.UnityObjectIdentity"), shimPath);
            Assert.That(source, Does.Not.Contain("namespace CycloneGames." + "Compat"), shimPath);
        }
    }
}
