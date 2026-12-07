using System;
using System.Collections.Generic;

namespace Build.Pipeline.Editor
{
    [HotUpdateAdapterRegistration(
        HybridCLRHotUpdateProviderIds.Obfuz,
        typeof(HybridCLRObfuzBuildConfiguration))]
    public sealed class HybridCLRObfuzBuildAdapter : HybridCLRBuildAdapter
    {
        public override string ProviderId =>
            HybridCLRHotUpdateProviderIds.Obfuz;

        public override Type ConfigurationType =>
            typeof(HybridCLRObfuzBuildConfiguration);

        protected override void ValidateProvider(
            HotUpdateBuildRequest request,
            HybridCLRBuildConfiguration configuration,
            ICollection<string> errors)
        {
            base.ValidateProvider(request, configuration, errors);

            if (!ObfuzIntegrator.IsBaseObfuzAvailable()
                || !ObfuzIntegrator.IsHybridCLRObfuzAvailable())
            {
                errors.Add(
                    "The HybridCLR + Obfuz provider requires compatible HybridCLR, Obfuz, and Obfuz4HybridCLR packages.");
            }
            else if (!ObfuzIntegrator.VerifyEncryptionVMCompiled())
            {
                errors.Add(
                    "Obfuz Encryption VM is not compiled. Run provisioning before the build.");
            }
            else
            {
                try
                {
                    IReadOnlyList<string> missing =
                        ObfuzIntegrator.GetMissingObfuscationAssemblies(
                            configuration.GetActiveAssemblyNames(
                                request.Context.Request));
                    if (missing.Count > 0)
                    {
                        errors.Add(
                            "ObfuzSettings.AssemblySettings.assembliesToObfuscate is missing "
                            + $"configured hot-update assemblies: [{string.Join(", ", missing)}].");
                    }
                }
                catch (Exception exception)
                {
                    errors.Add(
                        "Failed to validate Obfuz assembly settings: "
                        + exception.Message);
                }
            }

            if (request.Invocation.Incrementality ==
                BuildIncrementality.Incremental)
            {
                errors.Add(
                    "Incremental HybridCLR + Obfuz is unavailable because the installed Obfuz4HybridCLR API reads the implicit stripped-AOT directory. " +
                    "Use Clean, or install an integration that accepts the validated release-baseline AOT directory explicitly.");
            }
        }
    }
}
