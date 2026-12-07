using System;
using System.Collections.Generic;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Prepares run-scoped vendor state before the first build invocation executes.
    /// Implementations must write only reversible, build-owned state.
    /// </summary>
    public interface IBuildPreflightProvisioner
    {
        string ProvisionerId { get; }

        IReadOnlyList<string> Validate(BuildExecutionContext context);

        /// <summary>
        /// Applies run-scoped state. Return null when the current plan does not
        /// select this provisioner.
        /// </summary>
        IDisposable Begin(BuildExecutionContext context);
    }
}
