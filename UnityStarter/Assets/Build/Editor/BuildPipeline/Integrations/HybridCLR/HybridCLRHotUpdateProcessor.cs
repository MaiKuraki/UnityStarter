using UnityEditor;

namespace Build.Pipeline.Editor
{
    internal interface IHybridCLRHotUpdateProcessor
    {
        bool IncludeVendorOutputPaths { get; }

        bool IncludeVendorAotBinding { get; }

        void ConfigureGenerationPlan(
            HybridCLRGenerationPlan plan,
            string projectRoot,
            BuildTarget target,
            bool fullGeneration);

        string ResolveHotUpdateAssemblySourceDirectory(BuildTarget target);

        void ProcessCleanGeneration(
            BuildRequest request,
            BuildTarget target);

        void ProcessIncrementalGeneration(
            BuildRequest request,
            BuildTarget target,
            HybridCLRReleaseBaseline baseline,
            HybridCLRIncrementalExecutionTrace trace);
    }
}
