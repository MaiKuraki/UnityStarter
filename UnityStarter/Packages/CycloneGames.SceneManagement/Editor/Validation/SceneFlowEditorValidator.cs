using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Editor
{
    /// <summary>
    /// Validates an editor scene setup against the invariants the flow relies on at runtime: a persistent scene
    /// is present, at most one streaming scene is open, the active scene belongs to the flow, the persistent
    /// scene stays lighting neutral and every streaming scene is loaded additively. Every rule fails closed:
    /// a fact that cannot be established counts as a violation instead of a pass.
    /// </summary>
    public static class SceneFlowEditorValidator
    {
        public static SceneFlowEditorValidationReport Validate(SceneFlowEditorSetupSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            var violations = new List<SceneFlowEditorViolation>();
            string persistentPath = snapshot.PersistentScenePath;

            if (string.IsNullOrWhiteSpace(persistentPath))
            {
                violations.Add(new SceneFlowEditorViolation(
                    SceneFlowEditorViolationCode.InvalidSceneDeclaration,
                    string.Empty,
                    "The validation profile declares no persistent scene path."));
            }

            for (int i = 0; i < snapshot.StreamingScenes.Count; i++)
            {
                SceneFlowEditorStreamingSceneDeclaration entry = snapshot.StreamingScenes[i];
                if (string.IsNullOrWhiteSpace(entry.ScenePath))
                {
                    violations.Add(new SceneFlowEditorViolation(
                        SceneFlowEditorViolationCode.InvalidSceneDeclaration,
                        string.Empty,
                        "Streaming scene entry " + i + " declares no scene."));
                    continue;
                }

                if (entry.LoadMode != LoadSceneMode.Additive)
                {
                    violations.Add(new SceneFlowEditorViolation(
                        SceneFlowEditorViolationCode.StreamingSceneNotAdditive,
                        entry.ScenePath,
                        "Streaming scene '" + entry.ScenePath + "' is declared with load mode " +
                        entry.LoadMode + "; a streaming scene must be loaded additively."));
                }
            }

            int openStreamingCount = 0;
            int activeCount = 0;
            string activePath = string.Empty;
            bool persistentOpen = false;
            bool persistentLoaded = false;

            for (int i = 0; i < snapshot.OpenScenes.Count; i++)
            {
                SceneFlowEditorSceneState state = snapshot.OpenScenes[i];
                if (state.IsActive)
                {
                    activeCount++;
                    activePath = state.ScenePath;
                }

                if (string.IsNullOrEmpty(state.ScenePath))
                {
                    violations.Add(new SceneFlowEditorViolation(
                        SceneFlowEditorViolationCode.UndeclaredSceneOpen,
                        string.Empty,
                        "An open scene was never saved, so it cannot be assigned a role."));
                    continue;
                }

                if (string.Equals(state.ScenePath, persistentPath, StringComparison.Ordinal))
                {
                    persistentOpen = true;
                    persistentLoaded = state.IsLoaded;
                    continue;
                }

                if (IsDeclaredStreaming(snapshot.StreamingScenes, state.ScenePath))
                {
                    openStreamingCount++;
                    continue;
                }

                violations.Add(new SceneFlowEditorViolation(
                    SceneFlowEditorViolationCode.UndeclaredSceneOpen,
                    state.ScenePath,
                    "Open scene '" + state.ScenePath +
                    "' is neither the persistent scene nor a declared streaming scene."));
            }

            if (!persistentOpen || !persistentLoaded)
            {
                violations.Add(new SceneFlowEditorViolation(
                    SceneFlowEditorViolationCode.PersistentSceneMissing,
                    persistentPath,
                    "The declared persistent scene '" + persistentPath +
                    "' is not open and loaded in the editor scene setup."));
            }

            if (openStreamingCount > 1)
            {
                violations.Add(new SceneFlowEditorViolation(
                    SceneFlowEditorViolationCode.MultipleStreamingScenes,
                    string.Empty,
                    openStreamingCount + " declared streaming scenes are open at the same time; " +
                    "at most one streaming scene may be active."));
            }

            if (activeCount != 1)
            {
                violations.Add(new SceneFlowEditorViolation(
                    SceneFlowEditorViolationCode.ActiveSceneNotOwned,
                    string.Empty,
                    "The editor scene setup must have exactly one active scene but has " + activeCount + "."));
            }
            else if (!string.Equals(activePath, persistentPath, StringComparison.Ordinal) &&
                     !(openStreamingCount == 1 && IsDeclaredStreaming(snapshot.StreamingScenes, activePath)))
            {
                violations.Add(new SceneFlowEditorViolation(
                    SceneFlowEditorViolationCode.ActiveSceneNotOwned,
                    activePath,
                    "Active scene '" + activePath +
                    "' is neither the persistent scene nor the single open streaming scene."));
            }

            if (persistentOpen && persistentLoaded)
            {
                string lightingViolation = DescribeLightingViolation(snapshot.PersistentSceneLighting);
                if (lightingViolation.Length > 0)
                {
                    violations.Add(new SceneFlowEditorViolation(
                        SceneFlowEditorViolationCode.PersistentSceneNotLightingNeutral,
                        persistentPath,
                        "The persistent scene is not lighting neutral: " + lightingViolation));
                }
            }

            return new SceneFlowEditorValidationReport(violations);
        }

        public static void ValidateOrThrow(SceneFlowEditorSetupSnapshot snapshot)
        {
            SceneFlowEditorValidationReport report = Validate(snapshot);
            if (!report.IsValid)
            {
                throw new SceneFlowEditorValidationException(report);
            }
        }

        private static bool IsDeclaredStreaming(
            IReadOnlyList<SceneFlowEditorStreamingSceneDeclaration> entries,
            string scenePath)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (string.Equals(entries[i].ScenePath, scenePath, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string DescribeLightingViolation(SceneFlowEditorSceneLighting lighting)
        {
            var builder = new StringBuilder();

            if (!lighting.SceneLevelSettingsVerified)
            {
                builder.Append("the scene level render settings could not be read; ");
            }

            if (lighting.LightCount > 0)
            {
                builder.Append(lighting.LightCount).Append(" light component(s); ");
            }

            if (lighting.LightProbeGroupCount > 0)
            {
                builder.Append(lighting.LightProbeGroupCount).Append(" light probe group(s); ");
            }

            if (lighting.ReflectionProbeCount > 0)
            {
                builder.Append(lighting.ReflectionProbeCount).Append(" reflection probe(s); ");
            }

            if (lighting.RendererCount > 0)
            {
                builder.Append(lighting.RendererCount).Append(" light receiving renderer(s); ");
            }

            if (lighting.HasSkybox)
            {
                builder.Append("a skybox material is assigned; ");
            }

            if (lighting.HasBakedLightingData)
            {
                builder.Append("baked lighting data is assigned; ");
            }

            return builder.ToString();
        }
    }
}
