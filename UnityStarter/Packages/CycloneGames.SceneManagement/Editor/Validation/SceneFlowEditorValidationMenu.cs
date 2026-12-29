using CycloneGames.Logging;
using UnityEditor;

namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// Menu entry and programmatic entry point of the editor scene setup validation. A setup that violates an
    /// invariant is reported as an error and raises <see cref="SceneFlowEditorValidationException"/>, so a batch
    /// mode caller fails instead of continuing with a broken setup.
    /// </summary>
    public static class SceneFlowEditorValidationMenu
    {
        private static readonly LogChannel Log = SceneManagementEditorLog.Channel;

        private const string MenuPath = "Tools/CycloneGames/SceneManagement/Validate Open Scene Setup";

        [MenuItem(MenuPath)]
        public static void ValidateOpenSceneSetupMenu()
        {
            SceneFlowEditorValidationReport report = ValidateOpenSceneSetup();
            if (report.IsValid)
            {
                Log.Info("The open scene setup satisfies the scene flow contract.");
                return;
            }

            for (int i = 0; i < report.Violations.Count; i++)
            {
                SceneFlowEditorViolation violation = report.Violations[i];
                Log.Error(violation.Code + ": " + violation.Message);
            }

            throw new SceneFlowEditorValidationException(report);
        }

        public static SceneFlowEditorValidationReport ValidateOpenSceneSetup()
        {
            string[] profileGuids = AssetDatabase.FindAssets("t:SceneFlowEditorValidationProfile");
            if (profileGuids.Length != 1)
            {
                return new SceneFlowEditorValidationReport(new[]
                {
                    new SceneFlowEditorViolation(
                        SceneFlowEditorViolationCode.ProfileUnavailable,
                        string.Empty,
                        "Exactly one scene flow editor validation profile must exist, but " +
                        profileGuids.Length + " were found."),
                });
            }

            string profilePath = AssetDatabase.GUIDToAssetPath(profileGuids[0]);
            SceneFlowEditorValidationProfile profile =
                AssetDatabase.LoadAssetAtPath<SceneFlowEditorValidationProfile>(profilePath);
            if (profile == null)
            {
                return new SceneFlowEditorValidationReport(new[]
                {
                    new SceneFlowEditorViolation(
                        SceneFlowEditorViolationCode.ProfileUnavailable,
                        profilePath,
                        "The scene flow editor validation profile could not be loaded."),
                });
            }

            return SceneFlowEditorValidator.Validate(SceneFlowEditorSetupCollector.Collect(profile));
        }
    }
}
