using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// Outcome of one validation run. A report without violations is the only outcome that allows a scene
    /// setup to be treated as correct; every other outcome names the broken invariant.
    /// </summary>
    public sealed class SceneFlowEditorValidationReport
    {
        private readonly ReadOnlyCollection<SceneFlowEditorViolation> violations;

        public SceneFlowEditorValidationReport(IReadOnlyList<SceneFlowEditorViolation> violations)
        {
            if (violations == null)
            {
                throw new ArgumentNullException(nameof(violations));
            }

            var copy = new SceneFlowEditorViolation[violations.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = violations[i];
            }

            this.violations = Array.AsReadOnly(copy);
        }

        public bool IsValid => violations.Count == 0;

        public IReadOnlyList<SceneFlowEditorViolation> Violations => violations;
    }
}
