using System;
using System.Collections.Generic;
using System.Reflection;

namespace CycloneGames.UIFramework.Editor
{
    public static class UITextBackendRegistry
    {
        private static readonly object Gate = new object();
        private static readonly List<UITextBackend> Ordered = new List<UITextBackend>(4);
        private static readonly Dictionary<Type, UITextBackend> MatchCache = new Dictionary<Type, UITextBackend>(32);
        private static readonly Dictionary<string, Type> ResolvedTypes = new Dictionary<string, Type>(4);
        private static UITextBackend[] _snapshot = Array.Empty<UITextBackend>();
        private static long _version;

        public const int DefaultPriority = 0;

        public static UITextBackend TextMeshPro { get; } = new UITextBackend(
            id: "TextMeshPro",
            displayName: "TextMeshPro",
            baseTypeName: "TMPro.TMP_Text",
            textFieldName: "m_text",
            priority: DefaultPriority,
            titleObjectNames: "Text (TMP)");

        static UITextBackendRegistry()
        {
            Ordered.Add(TextMeshPro);
            _snapshot = Ordered.ToArray();
        }

        public static IReadOnlyList<UITextBackend> Backends
        {
            get
            {
                lock (Gate)
                {
                    return _snapshot;
                }
            }
        }

        // Monotonic change counter: snapshot holders compare Version to detect later registrations without locking.
        public static long Version
        {
            get
            {
                lock (Gate)
                {
                    return _version;
                }
            }
        }

        public static void Register(UITextBackend backend)
        {
            if (backend == null)
            {
                throw new ArgumentNullException(nameof(backend));
            }

            lock (Gate)
            {
                // Remove first so the priority slot is recomputed for the replacement.
                for (int i = 0; i < Ordered.Count; i++)
                {
                    if (string.Equals(Ordered[i].Id, backend.Id, StringComparison.Ordinal))
                    {
                        Ordered.RemoveAt(i);
                        break;
                    }
                }

                int insertIndex = Ordered.Count;
                for (int i = 0; i < Ordered.Count; i++)
                {
                    if (Ordered[i].Priority < backend.Priority)
                    {
                        insertIndex = i;
                        break;
                    }
                }

                Ordered.Insert(insertIndex, backend);
                Invalidate();
            }
        }

        public static bool Unregister(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            lock (Gate)
            {
                for (int i = 0; i < Ordered.Count; i++)
                {
                    if (string.Equals(Ordered[i].Id, id, StringComparison.Ordinal))
                    {
                        Ordered.RemoveAt(i);
                        Invalidate();
                        return true;
                    }
                }

                return false;
            }
        }

        public static bool TryMatch(Type componentType, out UITextBackend backend)
        {
            if (componentType == null)
            {
                backend = null;
                return false;
            }

            lock (Gate)
            {
                if (MatchCache.TryGetValue(componentType, out backend))
                {
                    return backend != null;
                }

                for (int i = 0; i < Ordered.Count; i++)
                {
                    if (Ordered[i].Matches(componentType))
                    {
                        backend = Ordered[i];
                        MatchCache[componentType] = backend;
                        return true;
                    }
                }

                // Cache the miss too; template inspection asks about the same types repeatedly.
                MatchCache[componentType] = null;
                backend = null;
                return false;
            }
        }

        public static bool TryResolveBackendType(UITextBackend backend, out Type type)
        {
            if (backend == null)
            {
                throw new ArgumentNullException(nameof(backend));
            }

            lock (Gate)
            {
                if (ResolvedTypes.TryGetValue(backend.BaseTypeName, out type))
                {
                    return type != null;
                }

                type = FindLoadedType(backend.BaseTypeName);
                ResolvedTypes[backend.BaseTypeName] = type;
                return type != null;
            }
        }

        private static Type FindLoadedType(string fullName)
        {
#if UNITY_6000_7_OR_NEWER
            System.Collections.Generic.IReadOnlyList<System.Reflection.Assembly> assemblies =
                UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies();
#else
            System.Collections.Generic.IReadOnlyList<System.Reflection.Assembly> assemblies =
                AppDomain.CurrentDomain.GetAssemblies();
#endif
            for (int i = 0; i < assemblies.Count; i++)
            {
                Type candidate = assemblies[i].GetType(fullName, throwOnError: false, ignoreCase: false);
                if (candidate != null)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static void Invalidate()
        {
            MatchCache.Clear();
            ResolvedTypes.Clear();
            _snapshot = Ordered.ToArray();
            _version++;
        }
    }
}
