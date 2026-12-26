using System;
using System.Collections.Generic;
using System.Threading;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.UIFramework.Tests.Editor.Presentation
{
    public sealed class UIPresentationParameterContractTests
    {
        [Test]
        public void ValueModels_ValidateAndExposeValues()
        {
            Assert.That(new UIPresentationViewportSize(512, 288, 24).Validate().Succeeded, Is.True);
            Assert.That(new UIPresentationViewportSize(8, 288, 24).Validate().Failure.ErrorKey,
                Is.EqualTo(UIPresentationErrorKeys.InvalidRequest));
            Assert.That(new UIPresentationViewportSize(512, 288, 8).Validate().Succeeded, Is.False);
            Assert.That(new UIPresentationViewportSize(512, 288, 24).Equals(new UIPresentationViewportSize(512, 288, 24)), Is.True);

            var refresh = new UIPresentationRefreshPolicy(UIPresentationRefreshModeKeys.DirtyFrame, 2);
            Assert.That(refresh.IsValid, Is.True);
            Assert.That(refresh.Validate().Succeeded, Is.True);
            Assert.That(new UIPresentationRefreshPolicy(UIPresentationKey.None, 1).Validate().Failure.ErrorKey,
                Is.EqualTo(UIPresentationErrorKeys.InvalidKey));
            Assert.That(new UIPresentationRefreshPolicy(UIPresentationRefreshModeKeys.Continuous, 0).Validate().Failure.ErrorKey,
                Is.EqualTo(UIPresentationErrorKeys.InvalidRequest));
            Assert.That(
                new UIPresentationRefreshPolicy(
                    UIPresentationKey.Create("acme.ui.presentation.refresh-mode.custom"),
                    4).IsValid,
                Is.True);

            UIPresentationParameterValue floatValue = UIPresentationParameterValue.FromFloat(2.5f);
            Assert.That(floatValue.TryGetFloat(out float parsedFloat), Is.True);
            Assert.That(parsedFloat, Is.EqualTo(2.5f));
            Assert.That(floatValue.TryGetBoolean(out _), Is.False);
            Assert.That(UIPresentationParameterValue.FromInt64(7L).TryGetInt64(out long parsedLong), Is.True);
            Assert.That(parsedLong, Is.EqualTo(7L));
            Assert.That(UIPresentationParameterValue.FromBoolean(true).TryGetBoolean(out bool parsedBool), Is.True);
            Assert.That(parsedBool, Is.True);
            Assert.That(UIPresentationParameterValue.FromString("x").TryGetString(out string parsedString), Is.True);
            Assert.That(parsedString, Is.EqualTo("x"));
            Assert.That(UIPresentationParameterValue.FromVector2(new Vector2(1f, 2f)).TryGetVector2(out Vector2 v2), Is.True);
            Assert.That(v2, Is.EqualTo(new Vector2(1f, 2f)));
            Assert.That(UIPresentationParameterValue.FromColor(new Color(0.1f, 0.2f, 0.3f, 0.4f)).TryGetColor(out Color color), Is.True);
            Assert.That(color.a, Is.EqualTo(0.4f));
            var material = new Material(Shader.Find("Sprites/Default"));
            try
            {
                Assert.That(UIPresentationParameterValue.FromObject(material).TryGetObject(out UnityEngine.Object parsedObject), Is.True);
                Assert.That(parsedObject, Is.SameAs(material));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(material);
            }

            UIPresentationKey parameterKey = UIPresentationKey.Create("cyclone-games.ui.presentation.parameter.custom-value");
            UIPresentationKey formatKey = UIPresentationKey.Create("cyclone-games.ui.presentation.parameter.output-format");
            UIPresentationParameterSet parameters = UIPresentationParameterSet.Create(
                new UIPresentationParameterEntry(
                    parameterKey,
                    UIPresentationParameterValue.FromFloat(1.25f)),
                new UIPresentationParameterEntry(
                    formatKey,
                    UIPresentationParameterValue.FromInt64(1L)));
            Assert.That(parameters.Count, Is.EqualTo(2));
            Assert.That(parameters.TryGetFloat(parameterKey, out float parameterValue), Is.True);
            Assert.That(parameterValue, Is.EqualTo(1.25f));
            Assert.That(parameters.TryGetInt64(formatKey, out long format), Is.True);
            Assert.That(format, Is.EqualTo(1L));
            Assert.Throws<ArgumentException>(() => UIPresentationParameterSet.Create(
                new UIPresentationParameterEntry(parameterKey, UIPresentationParameterValue.FromFloat(1f)),
                new UIPresentationParameterEntry(parameterKey, UIPresentationParameterValue.FromFloat(2f))));
        }
    }
}
