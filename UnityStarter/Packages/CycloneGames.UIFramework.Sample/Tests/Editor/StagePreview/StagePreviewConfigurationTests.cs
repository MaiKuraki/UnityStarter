using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using CycloneGames.UIFramework.Samples.StagePreview;
using NUnit.Framework;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Tests.Editor
{
    [TestFixture]
    public sealed class StagePreviewConfigurationTests
    {
        private readonly List<UnityEngine.Object> ownedObjects =
            new List<UnityEngine.Object>();
        private readonly List<GameObject> ownedGameObjects =
            new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int index = ownedGameObjects.Count - 1;
                 index >= 0;
                 index--)
            {
                if (ownedGameObjects[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(ownedGameObjects[index]);
                }
            }

            ownedGameObjects.Clear();
            for (int index = ownedObjects.Count - 1; index >= 0; index--)
            {
                if (ownedObjects[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(ownedObjects[index]);
                }
            }

            ownedObjects.Clear();
        }

        [Test]
        public void ConfigAndProfile_ValidateFieldsAndPublishOpenParameters()
        {
            StagePreviewConfig config = SampleTestPaths.LoadAsset<StagePreviewConfig>(
                "Samples/StagePreview/Config/StagePreviewConfig.asset");
            Assert.IsTrue(config.Validate().Succeeded);
            Assert.IsFalse(typeof(StagePreviewConfig).IsSealed);
            Assert.IsFalse(typeof(StagePreviewProfile).IsSealed);

            UIPresentationParameterSet parameters = config.CollectParameters();
            Assert.IsTrue(parameters.TryGetFloat(
                StagePreviewKeys.SpinSpeed,
                out float spinSpeed));
            Assert.AreEqual(45f, spinSpeed, 0.001f);
            Assert.IsTrue(parameters.TryGetValue(
                StagePreviewKeys.BackgroundColor,
                out UIPresentationParameterValue backgroundColorValue));
            Assert.IsTrue(backgroundColorValue.TryGetColor(
                out Color backgroundColor));
            Assert.AreEqual(0.05f, backgroundColor.r, 0.001f);
            Assert.IsTrue(parameters.TryGetFloat(
                StagePreviewKeys.FieldOfView,
                out float fieldOfView));
            Assert.AreEqual(35f, fieldOfView, 0.001f);

            StagePreviewConfig mutated =
                UnityEngine.Object.Instantiate(config);
            ownedObjects.Add(mutated);
            var serialized = new SerializedObject(mutated);
            serialized.FindProperty("spinSpeedDegreesPerSecond").floatValue =
                -1f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            UIPresentationResult validation = mutated.Validate();
            Assert.IsFalse(validation.Succeeded);
            Assert.AreEqual(
                UIPresentationErrorKeys.InvalidConfiguration,
                validation.Failure.ErrorKey);
            Assert.Throws<ArgumentException>(() =>
                UIPresentationParameterSet.Create(
                    new UIPresentationParameterEntry(
                        StagePreviewKeys.SpinSpeed,
                        UIPresentationParameterValue.FromFloat(1f)),
                    new UIPresentationParameterEntry(
                        StagePreviewKeys.SpinSpeed,
                        UIPresentationParameterValue.FromFloat(2f))));

            StagePreviewProfile profile =
                SampleTestPaths.LoadAsset<StagePreviewProfile>(
                    "Samples/StagePreview/Config/StagePreviewProfile.asset");
            Assert.IsTrue(profile.Validate().Succeeded);
            Assert.AreEqual("Stage Preview 3D Demo", profile.DisplayTitle);

            StagePreviewProfile mutatedProfile =
                UnityEngine.Object.Instantiate(profile);
            ownedObjects.Add(mutatedProfile);
            var profileSerialized = new SerializedObject(mutatedProfile);
            profileSerialized.FindProperty("displayTitle").stringValue =
                "   ";
            profileSerialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsFalse(mutatedProfile.Validate().Succeeded);
            Assert.AreEqual(
                UIPresentationErrorKeys.InvalidConfiguration,
                mutatedProfile.Validate().Failure.ErrorKey);
        }
    }
}
