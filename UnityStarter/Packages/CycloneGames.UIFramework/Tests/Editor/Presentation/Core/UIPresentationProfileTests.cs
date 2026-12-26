using System;
using System.Collections.Generic;
using System.Threading;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.UIFramework.Tests.Editor.Presentation
{
    public sealed class UIPresentationProfileTests
    {
        [Test]
        public void Profile_ValidatesOpenKeysAndConfigFailures()
        {
            var profile = CreateConfig<UIPresentationProfile>();
            try
            {
                Assert.That(
                    profile.Validate().Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.InvalidConfiguration));

                SetField(profile, "profileId", "cyclone-games.ui.profile.test");
                SetField(profile, "backendKey", "acme.ui.presentation.backend.test");
                SetField(profile, "requiredCapabilityKeys", new[]
                {
                    UIPresentationCapabilityKeys.ViewportIsolation.Value,
                });
                SetField(profile, "optInCapabilityKeys", Array.Empty<string>());
                Assert.That(profile.Validate().Succeeded, Is.True);
                Assert.That(profile.TryGetBackendKey(out UIPresentationKey key), Is.True);
                Assert.That(key.Value, Is.EqualTo("acme.ui.presentation.backend.test"));
                Assert.That(profile.TryGetCapabilitySets(out UIPresentationKeySet required, out _), Is.True);
                Assert.That(required.Count, Is.EqualTo(1));

                SetField(profile, "backendKey", "Not Canonnical");
                Assert.That(
                    profile.Validate().Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.InvalidKey));

                SetField(profile, "backendKey", "acme.ui.presentation.backend.test");
                SetField(profile, "requiredCapabilityKeys", new[] { "bad key" });
                Assert.That(
                    profile.Validate().Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.InvalidKey));

                SetField(profile, "requiredCapabilityKeys", new[]
                {
                    UIPresentationCapabilityKeys.ViewportIsolation.Value,
                    UIPresentationCapabilityKeys.ViewportIsolation.Value,
                });
                Assert.That(
                    profile.Validate().Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.InvalidConfiguration));

                SetField(profile, "requiredCapabilityKeys", new[]
                {
                    UIPresentationCapabilityKeys.ViewportIsolation.Value,
                });
                SetField(profile, "optInCapabilityKeys", new[]
                {
                    UIPresentationCapabilityKeys.ViewportIsolation.Value,
                });
                Assert.That(
                    profile.Validate().Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.InvalidConfiguration));

                SetField(profile, "optInCapabilityKeys", Array.Empty<string>());
                var config = CreateConfig<TestConfig>();
                config.Valid = false;
                SetField(profile, "backendConfig", config);
                Assert.That(
                    profile.Validate().Failure.ErrorKey,
                    Is.EqualTo(UIPresentationErrorKeys.InvalidConfiguration));
                config.Valid = true;
                Assert.That(profile.Validate().Succeeded, Is.True);
                UnityEngine.Object.DestroyImmediate(config);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        private sealed class TestConfig : UIPresentationBackendConfig
        {
            public bool Valid = true;
            public int ValidateCalls;
            public UIPresentationParameterSet Parameters =
                UIPresentationParameterSet.Empty;

            public override UIPresentationResult Validate()
            {
                ValidateCalls++;
                return Valid
                    ? UIPresentationResult.Success
                    : UIPresentationResult.Fail(
                        UIPresentationErrorKeys.InvalidConfiguration,
                        "test config invalid");
            }

            public override UIPresentationParameterSet CollectParameters()
            {
                return Parameters;
            }
        }

        private static T CreateConfig<T>()
            where T : ScriptableObject
        {
            return ScriptableObject.CreateInstance<T>();
        }

        private static void SetField(UnityEngine.Object target, string name, object value)
        {
            var serialized = new UnityEditor.SerializedObject(target);
            var property = serialized.FindProperty(name);
            Assert.That(property, Is.Not.Null, name);
            if (value is string text)
            {
                property.stringValue = text;
            }
            else if (value is string[] array)
            {
                property.arraySize = array.Length;
                for (int index = 0; index < array.Length; index++)
                {
                    property.GetArrayElementAtIndex(index).stringValue = array[index];
                }
            }
            else if (value is UnityEngine.Object reference)
            {
                property.objectReferenceValue = reference;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
