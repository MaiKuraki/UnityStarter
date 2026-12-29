using System;
using System.Collections.Generic;
using CycloneGames.SceneManagement.Editor;
using NUnit.Framework;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Editor.Tests
{
    public sealed class SceneFlowEditorValidatorTests
    {
        private const string PersistentPath = "Assets/Scenes/Persistent.unity";
        private const string TitlePath = "Assets/Scenes/Title.unity";
        private const string GameplayPath = "Assets/Scenes/Gameplay.unity";
        private const string UnknownPath = "Assets/Scenes/Unknown.unity";

        [Test]
        public void CompliantSetup_ReportsNoViolation()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new[] { Streaming(TitlePath) },
                new[]
                {
                    State(PersistentPath, isLoaded: true, isActive: false),
                    State(TitlePath, isLoaded: true, isActive: true),
                },
                NeutralLighting()));

            Assert.That(report.IsValid, Is.True);
            Assert.That(report.Violations, Is.Empty);
        }

        [Test]
        public void CompliantSetup_WithoutStreamingScene_ReportsNoViolation()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new[] { State(PersistentPath, isLoaded: true, isActive: true) },
                NeutralLighting()));

            Assert.That(report.IsValid, Is.True);
        }

        [Test]
        public void PersistentSceneNotOpen_ReportsPersistentSceneMissing()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new[] { State(TitlePath, isLoaded: true, isActive: true) },
                NeutralLighting()));

            Assert.That(HasViolation(report, SceneFlowEditorViolationCode.PersistentSceneMissing), Is.True);
        }

        [Test]
        public void PersistentSceneOpenButNotLoaded_ReportsPersistentSceneMissing()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new[] { State(PersistentPath, isLoaded: false, isActive: true) },
                NeutralLighting()));

            Assert.That(HasViolation(report, SceneFlowEditorViolationCode.PersistentSceneMissing), Is.True);
        }

        [Test]
        public void TwoStreamingScenesOpen_ReportMultipleStreamingScenes()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new[] { Streaming(TitlePath), Streaming(GameplayPath) },
                new[]
                {
                    State(PersistentPath, isLoaded: true, isActive: false),
                    State(TitlePath, isLoaded: true, isActive: true),
                    State(GameplayPath, isLoaded: true, isActive: false),
                },
                NeutralLighting()));

            Assert.That(HasViolation(report, SceneFlowEditorViolationCode.MultipleStreamingScenes), Is.True);
        }

        [Test]
        public void StreamingSceneDeclaredSingle_ReportsStreamingSceneNotAdditive()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new[] { Streaming(TitlePath, LoadSceneMode.Single) },
                new[]
                {
                    State(PersistentPath, isLoaded: true, isActive: false),
                    State(TitlePath, isLoaded: true, isActive: true),
                },
                NeutralLighting()));

            Assert.That(HasViolation(report, SceneFlowEditorViolationCode.StreamingSceneNotAdditive), Is.True);
        }

        [Test]
        public void UndeclaredOpenScene_ReportsUndeclaredSceneOpen()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new[] { Streaming(TitlePath) },
                new[]
                {
                    State(PersistentPath, isLoaded: true, isActive: false),
                    State(UnknownPath, isLoaded: true, isActive: true),
                },
                NeutralLighting()));

            Assert.That(HasViolation(report, SceneFlowEditorViolationCode.UndeclaredSceneOpen), Is.True);
            Assert.That(HasViolation(report, SceneFlowEditorViolationCode.ActiveSceneNotOwned), Is.True);
        }

        [Test]
        public void UnsavedOpenScene_ReportsUndeclaredSceneOpen()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new[]
                {
                    State(PersistentPath, isLoaded: true, isActive: true),
                    State(string.Empty, isLoaded: true, isActive: false),
                },
                NeutralLighting()));

            Assert.That(HasViolation(report, SceneFlowEditorViolationCode.UndeclaredSceneOpen), Is.True);
        }

        [Test]
        public void NoActiveScene_ReportsActiveSceneNotOwned()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new[] { State(PersistentPath, isLoaded: true, isActive: false) },
                NeutralLighting()));

            Assert.That(HasViolation(report, SceneFlowEditorViolationCode.ActiveSceneNotOwned), Is.True);
        }

        [Test]
        public void ActiveSceneOnThePersistentScene_WhileOneStreamingSceneIsOpen_ReportsNoActiveSceneViolation()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new[] { Streaming(TitlePath) },
                new[]
                {
                    State(PersistentPath, isLoaded: true, isActive: true),
                    State(TitlePath, isLoaded: true, isActive: false),
                },
                NeutralLighting()));

            Assert.That(report.IsValid, Is.True);
        }

        [Test]
        public void NoOpenSceneAtAll_ReportsPersistentSceneMissingAndNoActiveScene()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new SceneFlowEditorSceneState[0],
                NeutralLighting()));

            Assert.That(HasViolation(report, SceneFlowEditorViolationCode.PersistentSceneMissing), Is.True);
            Assert.That(HasViolation(report, SceneFlowEditorViolationCode.ActiveSceneNotOwned), Is.True);
        }

        [Test]
        public void PersistentSceneWithLightingContent_ReportsLightingViolation()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new[] { State(PersistentPath, isLoaded: true, isActive: true) },
                new SceneFlowEditorSceneLighting(
                    lightCount: 1,
                    lightProbeGroupCount: 0,
                    reflectionProbeCount: 0,
                    rendererCount: 0,
                    hasSkybox: false,
                    hasBakedLightingData: false,
                    sceneLevelSettingsVerified: true)));

            Assert.That(
                HasViolation(report, SceneFlowEditorViolationCode.PersistentSceneNotLightingNeutral),
                Is.True);
        }

        [Test]
        public void PersistentSceneWithSkybox_ReportsLightingViolation()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new[] { State(PersistentPath, isLoaded: true, isActive: true) },
                new SceneFlowEditorSceneLighting(0, 0, 0, 0, true, false, true)));

            Assert.That(
                HasViolation(report, SceneFlowEditorViolationCode.PersistentSceneNotLightingNeutral),
                Is.True);
        }

        [Test]
        public void UnverifiedSceneLevelLighting_ReportsLightingViolation()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new[] { State(PersistentPath, isLoaded: true, isActive: true) },
                new SceneFlowEditorSceneLighting(0, 0, 0, 0, false, false, false)));

            Assert.That(
                HasViolation(report, SceneFlowEditorViolationCode.PersistentSceneNotLightingNeutral),
                Is.True);
        }

        [Test]
        public void MissingPersistentDeclaration_ReportsInvalidSceneDeclaration()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new[] { State(PersistentPath, isLoaded: true, isActive: true) },
                NeutralLighting(),
                persistentScenePath: string.Empty));

            Assert.That(HasViolation(report, SceneFlowEditorViolationCode.InvalidSceneDeclaration), Is.True);
        }

        [Test]
        public void StreamingEntryWithoutScene_ReportsInvalidSceneDeclaration()
        {
            SceneFlowEditorValidationReport report = SceneFlowEditorValidator.Validate(BuildSnapshot(
                new[] { Streaming(string.Empty) },
                new[] { State(PersistentPath, isLoaded: true, isActive: true) },
                NeutralLighting()));

            Assert.That(HasViolation(report, SceneFlowEditorViolationCode.InvalidSceneDeclaration), Is.True);
        }

        [Test]
        public void NullSnapshot_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => SceneFlowEditorValidator.Validate(null));
        }

        [Test]
        public void ValidateOrThrow_ThrowsOnViolationAndStaysSilentOnAValidSetup()
        {
            SceneFlowEditorSetupSnapshot invalid = BuildSnapshot(
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new[] { State(TitlePath, isLoaded: true, isActive: true) },
                NeutralLighting());

            SceneFlowEditorValidationException exception =
                Assert.Throws<SceneFlowEditorValidationException>(
                    () => SceneFlowEditorValidator.ValidateOrThrow(invalid));
            Assert.That(exception.Report.IsValid, Is.False);

            SceneFlowEditorSetupSnapshot valid = BuildSnapshot(
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new[] { State(PersistentPath, isLoaded: true, isActive: true) },
                NeutralLighting());

            Assert.DoesNotThrow(() => SceneFlowEditorValidator.ValidateOrThrow(valid));
        }

        [Test]
        public void Report_DoesNotObserveLaterChangesOfTheSourceList()
        {
            var source = new List<SceneFlowEditorViolation>
            {
                new SceneFlowEditorViolation(
                    SceneFlowEditorViolationCode.PersistentSceneMissing,
                    PersistentPath,
                    "missing"),
            };

            var report = new SceneFlowEditorValidationReport(source);
            source.Clear();

            Assert.That(report.IsValid, Is.False);
            Assert.That(report.Violations.Count, Is.EqualTo(1));
        }

        [Test]
        public void LightingFacts_RejectNegativeCounts()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneFlowEditorSceneLighting(-1, 0, 0, 0, false, false, true));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneFlowEditorSceneLighting(0, -1, 0, 0, false, false, true));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneFlowEditorSceneLighting(0, 0, -1, 0, false, false, true));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SceneFlowEditorSceneLighting(0, 0, 0, -1, false, false, true));
        }

        [Test]
        public void Snapshot_RejectsNullCollections()
        {
            Assert.Throws<ArgumentNullException>(() => new SceneFlowEditorSetupSnapshot(
                null,
                new SceneFlowEditorStreamingSceneDeclaration[0],
                new SceneFlowEditorSceneState[0],
                NeutralLighting()));

            Assert.Throws<ArgumentNullException>(() => new SceneFlowEditorSetupSnapshot(
                PersistentPath,
                null,
                new SceneFlowEditorSceneState[0],
                NeutralLighting()));

            Assert.Throws<ArgumentNullException>(() => new SceneFlowEditorSetupSnapshot(
                PersistentPath,
                new SceneFlowEditorStreamingSceneDeclaration[0],
                null,
                NeutralLighting()));
        }

        [Test]
        public void Declaration_NormalizesANullScenePathToEmpty()
        {
            var declaration = new SceneFlowEditorStreamingSceneDeclaration(null, LoadSceneMode.Additive);

            Assert.That(declaration.ScenePath, Is.EqualTo(string.Empty));
            Assert.That(declaration.LoadMode, Is.EqualTo(LoadSceneMode.Additive));
        }

        private static SceneFlowEditorSetupSnapshot BuildSnapshot(
            SceneFlowEditorStreamingSceneDeclaration[] streamingScenes,
            SceneFlowEditorSceneState[] openScenes,
            SceneFlowEditorSceneLighting lighting,
            string persistentScenePath = PersistentPath)
        {
            return new SceneFlowEditorSetupSnapshot(
                persistentScenePath,
                streamingScenes,
                openScenes,
                lighting);
        }

        private static SceneFlowEditorStreamingSceneDeclaration Streaming(
            string scenePath,
            LoadSceneMode loadMode = LoadSceneMode.Additive)
        {
            return new SceneFlowEditorStreamingSceneDeclaration(scenePath, loadMode);
        }

        private static SceneFlowEditorSceneState State(string scenePath, bool isLoaded, bool isActive)
        {
            return new SceneFlowEditorSceneState(scenePath, isLoaded, isActive);
        }

        private static SceneFlowEditorSceneLighting NeutralLighting()
        {
            return new SceneFlowEditorSceneLighting(0, 0, 0, 0, false, false, true);
        }

        private static bool HasViolation(
            SceneFlowEditorValidationReport report,
            SceneFlowEditorViolationCode code)
        {
            for (int i = 0; i < report.Violations.Count; i++)
            {
                if (report.Violations[i].Code == code)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
