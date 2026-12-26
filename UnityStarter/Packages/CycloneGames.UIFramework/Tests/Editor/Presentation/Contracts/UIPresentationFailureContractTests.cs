using System;
using System.Threading;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.UIFramework.Tests.Editor.Presentation
{
    public sealed class UIPresentationFailureContractTests
    {
        [Test]
        public void FailureAndResults_FailClosedAndPreserveContext()
        {
            Assert.That(UIPresentationFailure.None.IsFailure, Is.False);
            var failure = new UIPresentationFailure(
                UIPresentationErrorKeys.InvalidConfiguration,
                "bad value");
            Assert.That(failure.IsFailure, Is.True);
            Assert.That(failure.ErrorKey, Is.EqualTo(UIPresentationErrorKeys.InvalidConfiguration));
            Assert.That(failure.Detail, Is.EqualTo("bad value"));
            Assert.Throws<ArgumentException>(() =>
                new UIPresentationFailure(UIPresentationKey.None, "invalid"));

            Assert.That(UIPresentationResult.Success.Succeeded, Is.True);
            Assert.That(UIPresentationResult.Fail(failure).Succeeded, Is.False);
            Assert.Throws<ArgumentException>(() =>
                UIPresentationResult.Fail(UIPresentationFailure.None));

            Assert.That(UIPresentationSurfaceResult.Fail(failure).Surface, Is.Null);
            Assert.That(UIPresentationContentResult.Fail(failure).Session, Is.Null);
            Assert.That(UIPresentationResourceLeaseResult.Fail(failure).Lease, Is.Null);
            Assert.That(UIPresentationCompositionHandleResult.Fail(failure).Handle, Is.Null);
            Assert.That(UIPresentationStyleResult.Fail(failure).Succeeded, Is.False);
            Assert.That(UIPresentationStyleResult.Success(UIPresentationParameterSet.Empty).Succeeded, Is.True);
        }
    }
}
