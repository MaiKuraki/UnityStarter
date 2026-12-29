using System;
using System.Text;

namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// Thrown when a scene setup violates a flow invariant. The editor menu uses it so a violated setup never
    /// ends in a silent success, and a batch mode caller can turn it into a failed build step.
    /// </summary>
    public sealed class SceneFlowEditorValidationException : InvalidOperationException
    {
        public SceneFlowEditorValidationException(SceneFlowEditorValidationReport report)
            : base(BuildMessage(report))
        {
            Report = report ?? throw new ArgumentNullException(nameof(report));
        }

        public SceneFlowEditorValidationReport Report { get; }

        private static string BuildMessage(SceneFlowEditorValidationReport report)
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            var builder = new StringBuilder();
            builder.Append("The editor scene setup violates the scene flow contract.");
            for (int i = 0; i < report.Violations.Count; i++)
            {
                SceneFlowEditorViolation violation = report.Violations[i];
                builder.Append(' ').Append('[').Append(violation.Code).Append("] ").Append(violation.Message);
            }

            return builder.ToString();
        }
    }
}
