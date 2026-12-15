using UnityEditor;

namespace Build.Pipeline.Editor
{
    internal interface IHybridCLRHotUpdateProcessor
    {
        void ConfigureGenerationPlan(
            HybridCLRGenerationPlan plan,
            string projectRoot,
            BuildTarget target,
            bool fullGeneration);

        string ProcessCleanGeneration(
            BuildRequest request,
            BuildTarget target);

        string ProcessIncrementalGeneration(
            BuildRequest request,
            BuildTarget target,
            HybridCLRReleaseBaseline baseline,
            HybridCLRIncrementalExecutionTrace trace);

        string GetReleaseBaselineSymbolMappingPath(string projectRoot);
    }

    internal sealed class HybridCLRStandardHotUpdateProcessor :
        IHybridCLRHotUpdateProcessor
    {
        public void ConfigureGenerationPlan(
            HybridCLRGenerationPlan plan,
            string projectRoot,
            BuildTarget target,
            bool fullGeneration)
        {
        }

        public string ProcessCleanGeneration(
            BuildRequest request,
            BuildTarget target)
        {
            return HybridCLRBuilder.GetHybridCLROutputDir(target);
        }

        public string ProcessIncrementalGeneration(
            BuildRequest request,
            BuildTarget target,
            HybridCLRReleaseBaseline baseline,
            HybridCLRIncrementalExecutionTrace trace)
        {
            HybridCLRBuilder.CompileDllOnly(target);
            trace.Add("CompileDll");
            return HybridCLRBuilder.GetHybridCLROutputDir(target);
        }

        public string GetReleaseBaselineSymbolMappingPath(string projectRoot)
        {
            return null;
        }
    }
}
