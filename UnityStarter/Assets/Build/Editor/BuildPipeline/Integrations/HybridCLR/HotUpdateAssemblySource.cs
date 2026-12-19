using System.Collections.Generic;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Project-owned provider of hot-update assembly definition paths for one
    /// output group. Paths must reference persistent .asmdef assets below
    /// Assets/ or Packages/; resolution and validation are performed by
    /// <see cref="HotUpdateAssemblyResolver"/>.
    /// </summary>
    public abstract class HotUpdateAssemblySource : ScriptableObject
    {
        /// <summary>
        /// Returns candidate .asmdef asset paths for the requested output group.
        /// Implementations fail closed by throwing when their authored data
        /// cannot be resolved.
        /// </summary>
        public abstract IReadOnlyList<string> GetAssemblyDefinitionPaths(
            string deploymentGroupId);
    }
}
