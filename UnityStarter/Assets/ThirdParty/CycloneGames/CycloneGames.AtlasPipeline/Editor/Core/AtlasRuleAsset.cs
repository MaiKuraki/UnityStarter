using UnityEngine;

namespace CycloneGames.AtlasPipeline
{
    /// <summary>
    /// One import rule stored as its own asset. Feature owners can edit separate rule assets without
    /// conflicting on the project settings asset.
    /// The serialized rule data is an <see cref="AtlasImportRule"/> with no Unity lifecycle.
    /// </summary>
    public sealed class AtlasRuleAsset : ScriptableObject
    {
        [SerializeField] private AtlasImportRule rule = new AtlasImportRule();

        /// <summary>
        /// The rule data. Never null after Unity deserialization, because the field is initialized;
        /// null only for an asset created by hand with no data, which validation reports.
        /// </summary>
        public AtlasImportRule Rule => rule;

        /// <summary>Human-readable name for list rows and asset labels.</summary>
        public string DisplayName => rule != null ? rule.Name : name;

        /// <summary>
        /// Takes ownership of a rule object. Used once, by the migration from the inline rule list:
        /// the source list is cleared right after, so the instance is never shared.
        /// </summary>
        internal void Initialize(AtlasImportRule source)
        {
            rule = source;
            name = source != null ? source.Name : "AtlasRule";
        }

        private void Reset()
        {
            // Reset runs when the asset is created via the Create menu; the pipeline's own window is
            // the intended authoring surface, but a sensible default keeps a hand-made asset usable.
            name = "AtlasRule";
        }
    }
}
