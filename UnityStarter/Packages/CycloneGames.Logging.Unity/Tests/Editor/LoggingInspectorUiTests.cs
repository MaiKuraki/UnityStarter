using System.Reflection;
using CycloneGames.Logging;
using CycloneGames.Logging.Pipeline;
using CycloneGames.Logging.Unity.Editor;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.Logging.Unity.Tests.Editor
{
    public sealed class LoggingInspectorUiTests
    {
        [Test]
        public void EditorFactory_SelectsLoggingSettingsEditor()
        {
            LoggingSettings settings = ScriptableObject.CreateInstance<LoggingSettings>();
            UnityEditor.Editor editor = null;
            try
            {
                editor = UnityEditor.Editor.CreateEditor(settings);
                Assert.That(editor, Is.TypeOf<LoggingSettingsEditor>());
            }
            finally
            {
                if (editor != null)
                {
                    Object.DestroyImmediate(editor);
                }

                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void EveryPublicSerializedField_HasAuthoringTooltip()
        {
            FieldInfo[] fields = typeof(LoggingSettings).GetFields(
                BindingFlags.Public | BindingFlags.Instance);
            Assert.That(fields, Is.Not.Empty);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo field = fields[i];
                Assert.That(
                    field.IsDefined(typeof(TooltipAttribute), false),
                    Is.True,
                    $"{field.Name} must document its authoring contract with [Tooltip].");
            }
        }

        [Test]
        public void PublicSerializedFields_DoNotDeclareHeaderAttributes()
        {
            FieldInfo[] fields = typeof(LoggingSettings).GetFields(
                BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                Assert.That(
                    fields[i].IsDefined(typeof(HeaderAttribute), false),
                    Is.False,
                    $"{fields[i].Name} must not declare [Header]; sections are owned by LoggingSettingsEditor and duplicate headers add dead whitespace.");
            }
        }

        [Test]
        public void DefaultSettings_PassValidationAndUseRecommendedBaseline()
        {
            LoggingSettings settings = ScriptableObject.CreateInstance<LoggingSettings>();
            try
            {
                LoggingSettingsBuildProcessor.ValidateSettings(settings);
                Assert.That(settings.durableFlushOnFatal, Is.True);
                Assert.That(settings.minimumSeverity, Is.EqualTo(LogSeverity.Info));
                Assert.That(settings.criticalSeverity, Is.EqualTo(LogSeverity.Error));
                Assert.That(settings.overflowPolicy, Is.EqualTo(LogQueueOverflowPolicy.DropNewest));
                Assert.That(settings.unityConsoleOverflowPolicy, Is.EqualTo(LogQueueOverflowPolicy.DropNewest));
                Assert.That(settings.registerUnityConsoleLogSink, Is.True);
                Assert.That(settings.registerFileLogSink, Is.False);

                long maximumRecordCharacters = (long)settings.maxMessageCharacters
                    + settings.maxCategoryCharacters
                    + settings.maxSourcePathCharacters
                    + settings.maxMemberNameCharacters;
                Assert.That(
                    (long)settings.reservedCriticalCharacters,
                    Is.GreaterThanOrEqualTo(maximumRecordCharacters),
                    "Critical reserve must fit at least one worst-case critical record.");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void AssetRoleClassification_DistinguishesDefaultProfileGeneratedAndInMemory()
        {
            Assert.AreEqual(
                LoggingSettingsAssetRole.ProjectDefault,
                LoggingSettingsEditor.ClassifyAssetRole(
                    LoggingSettingsBuildProcessor.CanonicalSettingsAssetPath));
            Assert.AreEqual(
                LoggingSettingsAssetRole.BuildOverride,
                LoggingSettingsEditor.ClassifyAssetRole(
                    LoggingSettingsBuildOverrideTransaction.GeneratedSettingsAssetPath));
            Assert.AreEqual(
                LoggingSettingsAssetRole.Profile,
                LoggingSettingsEditor.ClassifyAssetRole("Assets/Config/Logging/ServerProfile.asset"));
            Assert.AreEqual(
                LoggingSettingsAssetRole.InMemory,
                LoggingSettingsEditor.ClassifyAssetRole(string.Empty));
        }

        [Test]
        public void ResolveLabelWidth_ClampsForNarrowAndWideInspectors()
        {
            Assert.That(
                LoggingInspectorUi.ResolveLabelWidth(240f, 150f),
                Is.EqualTo(86f));
            Assert.That(
                LoggingInspectorUi.ResolveLabelWidth(500f, 150f),
                Is.EqualTo(150f));
            Assert.That(
                LoggingInspectorUi.ResolveLabelWidth(360f, 150f),
                Is.InRange(86f, 150f));
        }

        [Test]
        public void ResolveFieldLayout_FallsBackFromInlineToStacked()
        {
            Assert.That(
                LoggingInspectorUi.ResolveFieldLayout(520f, 160f),
                Is.EqualTo(LoggingInspectorFieldLayoutMode.Inline));
            Assert.That(
                LoggingInspectorUi.ResolveFieldLayout(220f, 160f),
                Is.EqualTo(LoggingInspectorFieldLayoutMode.Stacked));
            Assert.That(
                LoggingInspectorUi.ResolveFieldLayout(90f, 160f),
                Is.EqualTo(LoggingInspectorFieldLayoutMode.Vertical));
        }

        [Test]
        public void ToneColors_AreDistinctPerSemanticState()
        {
            Assert.That(
                LoggingInspectorUi.GetToneColor(LoggingInspectorTone.Neutral),
                Is.Not.EqualTo(LoggingInspectorUi.GetToneColor(LoggingInspectorTone.Warning)));
            Assert.That(
                LoggingInspectorUi.GetToneColor(LoggingInspectorTone.Ready),
                Is.Not.EqualTo(LoggingInspectorUi.GetToneColor(LoggingInspectorTone.Error)));
            Assert.That(
                LoggingInspectorUi.GetToneColor(LoggingInspectorTone.Info),
                Is.Not.EqualTo(LoggingInspectorUi.GetToneColor(LoggingInspectorTone.Disabled)));
        }
    }
}
