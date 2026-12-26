using System;
using System.Collections.Generic;
using System.Threading;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.UIFramework.Tests.Editor.Presentation
{
    public sealed class UIPresentationKeyContractTests
    {
        [Test]
        public void Key_ValidatesCanonicalSyntaxAndEquality()
        {
            Assert.That(UIPresentationKey.TryCreate(null, out _), Is.False);
            Assert.That(UIPresentationKey.TryCreate(string.Empty, out _), Is.False);
            Assert.That(UIPresentationKey.TryCreate("cyclone-games.ui", out _), Is.False);
            Assert.That(UIPresentationKey.TryCreate("Cyclone-Games.ui.presentation.capability.x", out _), Is.False);
            Assert.That(UIPresentationKey.TryCreate("cyclone-games.ui.presentation.capability.", out _), Is.False);
            Assert.That(UIPresentationKey.TryCreate("cyclone-games..presentation.capability.x", out _), Is.False);
            Assert.That(UIPresentationKey.TryCreate("cyclone-games.ui.presentation.capability--x", out _), Is.False);
            Assert.That(UIPresentationKey.TryCreate("cyclone-games.ui.presentation.capability.-x", out _), Is.False);
            Assert.That(UIPresentationKey.TryCreate("cyclone-games.ui.presentation.capability.x-", out _), Is.False);
            Assert.That(UIPresentationKey.TryCreate("cyclone-games.ui.presentation.capability.x_y", out _), Is.False);

            UIPresentationKey key = UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.viewport-isolation");
            UIPresentationKey same = UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.viewport-isolation");
            Assert.That(key.IsValid, Is.True);
            Assert.That(key, Is.EqualTo(same));
            Assert.That(key.GetHashCode(), Is.EqualTo(same.GetHashCode()));
            Assert.That(key == same, Is.True);
            Assert.That(key == UIPresentationKey.None, Is.False);
            Assert.That(UIPresentationKey.None.IsValid, Is.False);
            Assert.That(UIPresentationKey.None.Value, Is.EqualTo(string.Empty));

            var thirdParty = UIPresentationKey.Create(
                "acme.ui.presentation.capability.water-ripple");
            Assert.That(thirdParty.IsValid, Is.True);
            Assert.That(
                UIPresentationBackendKeys.RenderTextureStage.Value,
                Is.EqualTo("cyclone-games.ui.presentation.backend.render-texture-stage"));
            Assert.That(
                UIPresentationErrorKeys.MissingRequiredCapability.Value,
                Is.EqualTo("cyclone-games.ui.presentation.error.missing-required-capability"));
            Assert.That(
                UIPresentationPointerKeys.PhaseClick.Value,
                Is.EqualTo("cyclone-games.ui.presentation.pointer.phase.click"));
            Assert.That(
                UIPresentationCapabilityKeys.CameraStackRouting.Value,
                Is.EqualTo("cyclone-games.ui.presentation.capability.camera-stack-routing"));
            Assert.That(
                UIPresentationCapabilityKeys.CameraStackRouting.IsValid,
                Is.True);
            Assert.That(
                UIPresentationKey.TryCreate(
                    UIPresentationCapabilityKeys.CameraStackRouting.Value,
                    out UIPresentationKey parsedRouting),
                Is.True);
            Assert.That(
                parsedRouting,
                Is.EqualTo(UIPresentationCapabilityKeys.CameraStackRouting));
        }

        [Test]
        public void KeySet_ParsesCombinesAndReportsMissingWithoutAllocation()
        {
            UIPresentationKey a = UIPresentationCapabilityKeys.ViewportIsolation;
            UIPresentationKey b = UIPresentationCapabilityKeys.PointerForwarding;
            UIPresentationKey c = UIPresentationCapabilityKeys.PauseControl;
            UIPresentationKeySet first = UIPresentationKeySet.Create(b, a);
            UIPresentationKeySet second = UIPresentationKeySet.Create(c);

            Assert.That(first.Count, Is.EqualTo(2));
            Assert.That(first[0], Is.EqualTo(b));
            Assert.That(first[1], Is.EqualTo(a));
            Assert.That(first.Contains(a), Is.True);
            Assert.That(first.Contains(c), Is.False);
            Assert.That(first.ContainsAll(UIPresentationKeySet.Create(a)), Is.True);
            Assert.That(first.ContainsAll(second), Is.False);

            UIPresentationKeySet union = first.Union(second);
            Assert.That(union.Count, Is.EqualTo(3));
            Assert.That(union.ContainsAll(first), Is.True);
            Assert.That(union.ContainsAll(second), Is.True);

            UIPresentationKeySet missing = union.MissingFrom(first);
            Assert.That(missing.Count, Is.EqualTo(1));
            Assert.That(missing[0], Is.EqualTo(c));
            Assert.That(first.MissingFrom(union).IsEmpty, Is.True);

            Assert.That(
                UIPresentationKeySet.TryParse(
                    new[] { a.Value, b.Value },
                    out UIPresentationKeySet parsed,
                    out UIPresentationFailure parseFailure),
                Is.True);
            Assert.That(parseFailure.IsFailure, Is.False);
            Assert.That(parsed, Is.EqualTo(first));

            Assert.That(
                UIPresentationKeySet.TryParse(
                    new[] { a.Value, a.Value },
                    out _,
                    out UIPresentationFailure duplicateFailure),
                Is.False);
            Assert.That(duplicateFailure.ErrorKey, Is.EqualTo(UIPresentationErrorKeys.InvalidConfiguration));

            Assert.That(
                UIPresentationKeySet.TryParse(
                    new[] { "Not-A-Key" },
                    out _,
                    out UIPresentationFailure invalidFailure),
                Is.False);
            Assert.That(invalidFailure.ErrorKey, Is.EqualTo(UIPresentationErrorKeys.InvalidKey));

            Assert.Throws<ArgumentException>(() =>
                UIPresentationKeySet.Create(UIPresentationKey.None));
        }
    }
}
