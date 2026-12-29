#if CYCLONEGAMES_HAS_VCONTAINER
using System;
using System.Threading;

using NUnit.Framework;

using VContainer;
using VContainer.Unity;

namespace CycloneGames.SceneManagement.Integrations.VContainer.Tests.Editor
{
    public sealed class SceneScopeTests
    {
        [Test]
        public void Constructor_RejectsAMissingParentResolver()
        {
            Assert.Throws<ArgumentNullException>(() => new SceneScope(null, new ChildInstaller()));
        }

        [Test]
        public void Constructor_RejectsAMissingInstaller()
        {
            using IObjectResolver root = new ContainerBuilder().Build();

            Assert.Throws<ArgumentNullException>(() => new SceneScope(root, null));
        }

        [Test]
        public void Scope_ResolvesParentAndChildRegistrationsWithoutAStaticLocator()
        {
            ContainerBuilder rootBuilder = new ContainerBuilder();
            rootBuilder.Register<RootService>(Lifetime.Singleton);
            using IObjectResolver root = rootBuilder.Build();

            SceneScope scope = new SceneScope(root, new ChildInstaller());
            ScopedProbe probe = scope.Resolver.Resolve<ScopedProbe>();

            Assert.That(scope.IsReleased, Is.False);
            Assert.That(probe, Is.Not.Null);
            Assert.That(scope.Resolver.Resolve<RootService>(), Is.SameAs(root.Resolve<RootService>()));

            scope.Release();
        }

        [Test]
        public void Release_DisposesTheChildScopeExactlyOnce()
        {
            using IObjectResolver root = new ContainerBuilder().Build();
            SceneScope scope = new SceneScope(root, new ChildInstaller());
            ScopedProbe probe = scope.Resolver.Resolve<ScopedProbe>();

            scope.Release();
            scope.Release();

            Assert.That(scope.IsReleased, Is.True);
            Assert.That(probe.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void Resolver_AfterReleaseFailsClosed()
        {
            using IObjectResolver root = new ContainerBuilder().Build();
            SceneScope scope = new SceneScope(root, new ChildInstaller());

            scope.Release();

            Assert.Throws<InvalidOperationException>(() => { _ = scope.Resolver; });
        }

        [Test]
        public void Release_FromAnotherThreadIsRejectedAndLeavesTheScopeUsable()
        {
            using IObjectResolver root = new ContainerBuilder().Build();
            SceneScope scope = new SceneScope(root, new ChildInstaller());
            ScopedProbe probe = scope.Resolver.Resolve<ScopedProbe>();
            Exception captured = null;

            Thread worker = new Thread(() =>
            {
                try
                {
                    scope.Release();
                }
                catch (Exception exception)
                {
                    captured = exception;
                }
            });

            worker.Start();
            worker.Join();

            Assert.That(captured, Is.TypeOf<InvalidOperationException>());
            Assert.That(scope.IsReleased, Is.False);
            Assert.That(probe.DisposeCount, Is.Zero);

            scope.Release();
            Assert.That(probe.DisposeCount, Is.EqualTo(1));
        }

        private sealed class ChildInstaller : IInstaller
        {
            public void Install(IContainerBuilder builder)
            {
                builder.Register<ScopedProbe>(Lifetime.Scoped);
            }
        }

        private sealed class RootService
        {
        }

        private sealed class ScopedProbe : IDisposable
        {
            internal int DisposeCount { get; private set; }

            public void Dispose()
            {
                DisposeCount++;
            }
        }
    }
}
#endif
