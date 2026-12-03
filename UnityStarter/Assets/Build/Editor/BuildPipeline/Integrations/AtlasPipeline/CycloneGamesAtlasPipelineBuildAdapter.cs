using System;
using System.Collections.Generic;
using UnityEngine;

namespace Build.Pipeline.Editor.Integrations.AtlasPipeline
{
    [AtlasPipelineAdapterRegistration(
        CycloneGamesAtlasPipelineProviderIds.CycloneGames,
        typeof(CycloneGamesAtlasPipelineBuildConfiguration))]
    public sealed class CycloneGamesAtlasPipelineBuildAdapter :
        IAtlasPipelineBuildAdapter
    {
        private readonly IAtlasPipelineBuildApi api;

        public CycloneGamesAtlasPipelineBuildAdapter()
            : this(AtlasPipelineBuildApi.Instance)
        {
        }

        internal CycloneGamesAtlasPipelineBuildAdapter(
            IAtlasPipelineBuildApi api)
        {
            this.api = api ?? throw new ArgumentNullException(nameof(api));
        }

        public string ProviderId =>
            CycloneGamesAtlasPipelineProviderIds.CycloneGames;

        public Type ConfigurationType =>
            typeof(CycloneGamesAtlasPipelineBuildConfiguration);

        public BuildStepRequirements GetRequirements(
            AtlasPipelineBuildRequest request)
        {
            return BuildStepRequirements.None;
        }

        public IReadOnlyList<string> Validate(
            AtlasPipelineBuildRequest request)
        {
            CycloneGamesAtlasPipelineBuildConfiguration configuration =
                (CycloneGamesAtlasPipelineBuildConfiguration)request.Configuration;
            int activeInvocationCount = CountActiveInvocations(request);
            if (activeInvocationCount > 1)
            {
                return new[]
                {
                    "CycloneGames Atlas Pipeline supports one active invocation "
                    + $"per run, but {activeInvocationCount} are selected."
                };
            }

            var warnings = new List<string>();
            var errors = new List<string>(
                api.ValidateForBuild(includeNameScan: true, warnings));

            if (errors.Count == 0)
            {
                IReadOnlyList<string> drift = api.ValidateManifestDrift();
                for (int index = 0; index < drift.Count; index++)
                {
                    errors.Add("[atlas manifest] " + drift[index]);
                }
            }

            if (configuration.Mode == AtlasPipelineBuildMode.ValidateOnly)
            {
                for (int index = 0; index < warnings.Count; index++)
                {
                    Debug.LogWarning(
                        "[CycloneGames Atlas Pipeline] " + warnings[index]);
                }
            }

            return errors;
        }

        public void Execute(AtlasPipelineBuildRequest request)
        {
            api.RunForBuild(throwOnError: true);
        }

        private static int CountActiveInvocations(
            AtlasPipelineBuildRequest request)
        {
            int count = 0;
            IReadOnlyList<BuildStepInvocation> invocations =
                request.Context.Request.Steps;
            for (int index = 0; index < invocations.Count; index++)
            {
                BuildStepInvocation invocation = invocations[index];
                if (invocation.Configuration
                        is CycloneGamesAtlasPipelineBuildConfiguration configuration
                    && configuration.Mode != AtlasPipelineBuildMode.Disabled
                    && string.Equals(
                        invocation.StepTypeId,
                        BuildStepTypeIds.AtlasPipeline,
                        StringComparison.OrdinalIgnoreCase))
                {
                    count++;
                }
            }

            return count;
        }
    }
}
