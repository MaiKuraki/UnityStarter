using System;
using System.Collections.Generic;
using System.Linq;
using Build.Pipeline.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class BuildProfileInspectorSerializedFieldContractTests
    {
        private sealed class PublicSerializedFieldFixture
        {
            public int value = 0;
        }

        [Test]
        public void DeclaredContract_CoversExactCurrentSerializedFields()
        {
            BuildProfileInspectorContractReport report =
                BuildProfileInspectorSerializedFieldContract.InspectDeclaredContract();

            Assert.That(report.IsValid, Is.True, report.Diagnostic);
            CollectionAssert.AreEqual(
                new[]
                {
                    "launchScene",
                    "applicationVersion",
                    "applicationDisplayVersion",
                    "outputBasePath",
                    "companyName",
                    "productName",
                    "applicationIdentifier",
                    "versionInfoAssetPath",
                    "additionalScenes",
                    "recipeInvocations",
                    "sourceCleanlinessPolicy",
                    "integrationQualificationPolicy",
                    "cheatBuildMode"
                },
                BuildProfileInspectorFieldNames.Profile.All);
            CollectionAssert.AreEqual(
                new[]
                {
                    "enabled",
                    "invocationId",
                    "stepTypeId",
                    "configuration",
                    "incrementality",
                    "dependencies"
                },
                BuildProfileInspectorFieldNames.Invocation.All);
            CollectionAssert.AreEqual(
                new[] { "invocationId", "mode" },
                BuildProfileInspectorFieldNames.Dependency.All);
        }

        [Test]
        public void Bind_DefaultProfile_ResolvesEveryRootProperty()
        {
            BuildProfile profile = ScriptableObject.CreateInstance<BuildProfile>();
            try
            {
                var serialized = new SerializedObject(profile);
                BuildProfileInspectorPropertyBinding binding =
                    BuildProfileInspectorSerializedFieldContract.Bind(serialized);

                Assert.That(binding.Report.IsValid, Is.True, binding.Report.Diagnostic);
                foreach (string fieldName in BuildProfileInspectorFieldNames.Profile.All)
                {
                    Assert.That(
                        binding.TryGet(fieldName, out SerializedProperty property),
                        Is.True,
                        fieldName);
                    Assert.That(property, Is.Not.Null, fieldName);
                }
                Assert.That(
                    binding.GetRequired(
                        BuildProfileInspectorFieldNames.Profile.RecipeInvocations),
                    Is.Not.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void DeclaredType_ReportsUnknownSerializedField()
        {
            string[] claims = BuildProfileInspectorFieldNames.Profile.All
                .Where(name => !string.Equals(
                    name,
                    BuildProfileInspectorFieldNames.Profile.CheatBuildMode,
                    StringComparison.Ordinal))
                .ToArray();

            BuildProfileInspectorContractReport report =
                BuildProfileInspectorSerializedFieldContract.InspectDeclaredType(
                    typeof(BuildProfile),
                    claims);

            AssertIssue(
                report,
                BuildProfileInspectorContractIssueKind.UnknownSerializedField,
                BuildProfileInspectorFieldNames.Profile.CheatBuildMode);
        }

        [Test]
        public void DeclaredType_ReportsStaleFieldClaim()
        {
            var claims = new List<string>(BuildProfileInspectorFieldNames.Profile.All)
            {
                "futureField"
            };

            BuildProfileInspectorContractReport report =
                BuildProfileInspectorSerializedFieldContract.InspectDeclaredType(
                    typeof(BuildProfile),
                    claims);

            AssertIssue(
                report,
                BuildProfileInspectorContractIssueKind.StaleFieldClaim,
                "futureField");
        }

        [Test]
        public void DeclaredType_ReportsDuplicateFieldClaim()
        {
            var claims = new List<string>(BuildProfileInspectorFieldNames.Profile.All)
            {
                BuildProfileInspectorFieldNames.Profile.LaunchScene
            };

            BuildProfileInspectorContractReport report =
                BuildProfileInspectorSerializedFieldContract.InspectDeclaredType(
                    typeof(BuildProfile),
                    claims);

            AssertIssue(
                report,
                BuildProfileInspectorContractIssueKind.DuplicateFieldClaim,
                BuildProfileInspectorFieldNames.Profile.LaunchScene);
        }

        [Test]
        public void DeclaredType_RejectsPublicSerializedFieldConvention()
        {
            BuildProfileInspectorContractReport report =
                BuildProfileInspectorSerializedFieldContract.InspectDeclaredType(
                    typeof(PublicSerializedFieldFixture),
                    new[] { "value" });

            AssertIssue(
                report,
                BuildProfileInspectorContractIssueKind.PublicSerializedField,
                "value");
        }

        [Test]
        public void DeclaredType_ReportsFindPropertyBindingFailure()
        {
            BuildProfileInspectorContractReport report =
                BuildProfileInspectorSerializedFieldContract.InspectDeclaredType(
                    typeof(BuildProfile),
                    BuildProfileInspectorFieldNames.Profile.All,
                    fieldName => !string.Equals(
                        fieldName,
                        BuildProfileInspectorFieldNames.Profile.OutputBasePath,
                        StringComparison.Ordinal));

            AssertIssue(
                report,
                BuildProfileInspectorContractIssueKind.SerializedPropertyBindingMissing,
                BuildProfileInspectorFieldNames.Profile.OutputBasePath);
        }

        private static void AssertIssue(
            BuildProfileInspectorContractReport report,
            BuildProfileInspectorContractIssueKind kind,
            string fieldName)
        {
            Assert.That(report.IsValid, Is.False);
            Assert.That(
                report.Issues.Any(issue => issue.Kind == kind
                    && string.Equals(
                        issue.FieldName,
                        fieldName,
                        StringComparison.Ordinal)),
                Is.True,
                report.Diagnostic);
        }
    }
}
