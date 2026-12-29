#if CYCLONEGAMES_HAS_VCONTAINER
using System;
using System.Threading;

using VContainer;
using VContainer.Unity;

namespace CycloneGames.SceneManagement.Integrations.VContainer
{
    /// <summary>
    /// Explicit child scope for one scene. The parent resolver and the installer are supplied by the caller, so
    /// nothing is located statically and nothing owns the lifetime implicitly: the owner releases the scope
    /// exactly once through <see cref="Release"/>.
    /// </summary>
    public sealed class SceneScope
    {
        private readonly IScopedObjectResolver scope;
        private readonly int ownerThreadID;

        private bool released;

        public SceneScope(IObjectResolver parentResolver, IInstaller installer)
        {
            if (parentResolver == null)
            {
                throw new ArgumentNullException(nameof(parentResolver));
            }

            if (installer == null)
            {
                throw new ArgumentNullException(nameof(installer));
            }

            ownerThreadID = Thread.CurrentThread.ManagedThreadId;
            scope = parentResolver.CreateScope(installer.Install);
        }

        public bool IsReleased => released;

        /// <summary>
        /// Resolver of the child scope. Access after <see cref="Release"/> fails closed instead of handing out
        /// a resolver whose registrations are already disposed.
        /// </summary>
        public IObjectResolver Resolver
        {
            get
            {
                if (released)
                {
                    throw new InvalidOperationException("The scene scope has already been released.");
                }

                return scope;
            }
        }

        public void Release()
        {
            if (Thread.CurrentThread.ManagedThreadId != ownerThreadID)
            {
                throw new InvalidOperationException(
                    "A scene scope must be released on the thread that created it.");
            }

            if (released)
            {
                // The scope is disposed exactly once; a repeated release must not dispose it again.
                return;
            }

            released = true;
            scope.Dispose();
        }
    }
}
#endif
