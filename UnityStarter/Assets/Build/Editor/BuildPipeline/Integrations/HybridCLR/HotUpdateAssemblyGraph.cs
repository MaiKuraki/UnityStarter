using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Validated hot-update assembly set in dependency-first topological order.
    /// </summary>
    public sealed class HotUpdateAssemblyGraph
    {
        internal HotUpdateAssemblyGraph(
            IReadOnlyList<ResolvedHotUpdateAssembly> orderedAssemblies)
        {
            if (orderedAssemblies == null)
            {
                throw new ArgumentNullException(nameof(orderedAssemblies));
            }

            var ordered =
                new ResolvedHotUpdateAssembly[orderedAssemblies.Count];
            var names = new string[orderedAssemblies.Count];
            for (int index = 0; index < orderedAssemblies.Count; index++)
            {
                ResolvedHotUpdateAssembly assembly = orderedAssemblies[index]
                    ?? throw new ArgumentException(
                        "Ordered hot-update assemblies may not contain null entries.",
                        nameof(orderedAssemblies));
                ordered[index] = assembly;
                names[index] = assembly.Name;
            }

            OrderedAssemblies =
                new ReadOnlyCollection<ResolvedHotUpdateAssembly>(ordered);
            AssemblyNames = new ReadOnlyCollection<string>(names);
        }

        /// <summary>
        /// Member assemblies with every in-set dependency before its dependents.
        /// </summary>
        public IReadOnlyList<ResolvedHotUpdateAssembly> OrderedAssemblies { get; }

        /// <summary>Assembly names in <see cref="OrderedAssemblies"/> order.</summary>
        public IReadOnlyList<string> AssemblyNames { get; }
    }
}
