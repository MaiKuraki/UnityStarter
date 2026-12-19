using System;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    internal enum HybridCLRObfuzHotUpdateStrategyKind
    {
        Clean,
        Baseline
    }

    internal interface IHybridCLRObfuzHotUpdateStrategy
    {
        HybridCLRObfuzHotUpdateStrategyKind Kind { get; }

        HybridCLRObfuzBuildOutcome Execute(
            HotUpdateBuildRequest request,
            HybridCLRObfuzBuildConfiguration configuration,
            HybridCLRObfuzReleaseBaselineEvidenceSource baselineEvidenceSource);
    }

    internal sealed class HybridCLRObfuzBuildOutcome
    {
        internal HybridCLRObfuzBuildOutcome(
            IBuildDownstreamInputPublication publication,
            IBuildDeferredPublication baselinePublication)
        {
            Publication = publication
                ?? throw new ArgumentNullException(nameof(publication));
            BaselinePublication = baselinePublication;
        }

        internal IBuildDownstreamInputPublication Publication { get; }
        internal IBuildDeferredPublication BaselinePublication { get; }
    }

    internal sealed class CleanObfuzHotUpdateStrategy :
        IHybridCLRObfuzHotUpdateStrategy
    {
        public HybridCLRObfuzHotUpdateStrategyKind Kind =>
            HybridCLRObfuzHotUpdateStrategyKind.Clean;

        public HybridCLRObfuzBuildOutcome Execute(
            HotUpdateBuildRequest request,
            HybridCLRObfuzBuildConfiguration configuration,
            HybridCLRObfuzReleaseBaselineEvidenceSource baselineEvidenceSource)
        {
            HybridCLRReleaseBaselineExpectation expectation = null;
            string playerInvocationId = null;
            if (HybridCLRReleaseBaselineEligibility
                .TryGetExplicitReleasePlayerConsumer(
                    request.Context,
                    request.Invocation,
                    out string consumerInvocationId,
                    out string ineligibleReason))
            {
                expectation =
                    HybridCLRReleaseBaselineStore.CreateExpectation(
                        request.Context,
                        request.Invocation,
                        configuration);
                playerInvocationId = consumerInvocationId;
            }
            else
            {
                Debug.Log(
                    $"[BuildPipeline] Clean HybridCLR + Obfuz invocation " +
                    $"'{request.Invocation.InvocationId}' will not publish a " +
                    $"release baseline. {ineligibleReason}");
            }

            ObfuzHotUpdateAssemblyScope hotUpdateScope =
                ObfuzHotUpdateAssemblyScopeResolver.Resolve(
                    configuration,
                    request.Context.Request);
            IBuildDownstreamInputPublication publication =
                HybridCLRBuilder.GenerateAllAndCopy(
                    request.Context.Request,
                    request.Context.Request.Target,
                    configuration,
                    new HybridCLRObfuzHotUpdateProcessor(
                        configuration.ObfuzPolicy.PassPreset,
                        hotUpdateScope),
                    expectation,
                    baselineEvidenceSource,
                    playerInvocationId,
                    request.Context.Version,
                    out IBuildDeferredPublication baselinePublication);
            return new HybridCLRObfuzBuildOutcome(
                publication,
                baselinePublication);
        }
    }

    internal sealed class BaselineObfuzHotUpdateStrategy :
        IHybridCLRObfuzHotUpdateStrategy
    {
        public HybridCLRObfuzHotUpdateStrategyKind Kind =>
            HybridCLRObfuzHotUpdateStrategyKind.Baseline;

        public HybridCLRObfuzBuildOutcome Execute(
            HotUpdateBuildRequest request,
            HybridCLRObfuzBuildConfiguration configuration,
            HybridCLRObfuzReleaseBaselineEvidenceSource baselineEvidenceSource)
        {
            if (request.Invocation.Incrementality
                != BuildIncrementality.Incremental)
            {
                throw new InvalidOperationException(
                    "The baseline Obfuz strategy requires Incremental invocation metadata.");
            }

            HybridCLRReleaseBaseline baseline =
                HybridCLRObfuzReleaseBaselinePreflight.Resolve(
                    request,
                    configuration,
                    baselineEvidenceSource);
            ObfuzHotUpdateAssemblyScope hotUpdateScope =
                ObfuzHotUpdateAssemblyScopeResolver.Resolve(
                    configuration,
                    request.Context.Request);
            IBuildDownstreamInputPublication publication =
                HybridCLRBuilder.CompileDllWithBaselineAndCopy(
                    request.Context.Request,
                    request.Context.Request.Target,
                    configuration,
                    baseline,
                    new HybridCLRObfuzHotUpdateProcessor(
                        configuration.ObfuzPolicy.PassPreset,
                        hotUpdateScope));
            return new HybridCLRObfuzBuildOutcome(
                publication,
                baselinePublication: null);
        }
    }

    internal static class HybridCLRObfuzReleaseBaselinePreflight
    {
        internal static HybridCLRReleaseBaseline Resolve(
            HotUpdateBuildRequest request,
            HybridCLRObfuzBuildConfiguration configuration,
            HybridCLRObfuzReleaseBaselineEvidenceSource baselineEvidenceSource)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (configuration == null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            if (baselineEvidenceSource == null)
            {
                throw new ArgumentNullException(
                    nameof(baselineEvidenceSource));
            }

            HybridCLRReleaseBaselineExpectation expectation =
                HybridCLRReleaseBaselineStore.CreateExpectation(
                    request.Context,
                    request.Invocation,
                    configuration);
            HybridCLRReleaseBaseline baseline =
                HybridCLRReleaseBaselineStore.ValidateAndResolve(
                    expectation,
                    requireProviderEvidenceMatch: false);
            ObfuzReleaseBaselineEvidence.ValidateIncrementalInputs(
                baseline.ProviderEvidence,
                baselineEvidenceSource.CreateInput());
            return baseline;
        }
    }

    internal static class HybridCLRObfuzHotUpdateStrategyFactory
    {
        internal static IHybridCLRObfuzHotUpdateStrategy Create(
            HotUpdateBuildRequest request,
            HybridCLRObfuzIncrementalCapability capability)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            HybridCLRObfuzHotUpdateStrategyKind kind = SelectKind(
                request.Invocation.Incrementality,
                capability);
            if (kind == HybridCLRObfuzHotUpdateStrategyKind.Baseline)
            {
                return new BaselineObfuzHotUpdateStrategy();
            }

            return new CleanObfuzHotUpdateStrategy();
        }

        internal static HybridCLRObfuzHotUpdateStrategyKind SelectKind(
            BuildIncrementality incrementality,
            HybridCLRObfuzIncrementalCapability capability)
        {
            if (incrementality == BuildIncrementality.Clean)
            {
                return HybridCLRObfuzHotUpdateStrategyKind.Clean;
            }

            if (capability == null)
            {
                throw new ArgumentNullException(nameof(capability));
            }

            if (capability.IsSupported)
            {
                return HybridCLRObfuzHotUpdateStrategyKind.Baseline;
            }

            return HybridCLRObfuzHotUpdateStrategyKind.Clean;
        }
    }
}
