using System;
using System.Collections.Generic;
using System.Threading;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.UIFramework.Tests.Editor.Presentation
{
    public sealed class UIPresentationProviderContractTests
    {
        [Test]
        public void ProviderContracts_AreMinimalAndResultsFailClosed()
        {
            Type resourceProvider = typeof(IUIPresentationResourceProvider);
            Assert.That(resourceProvider.GetInterfaces().Length, Is.EqualTo(0));
            Assert.That(resourceProvider.GetProperty("IsAvailable"), Is.Not.Null);
            Assert.That(resourceProvider.GetMethod("Resolve"), Is.Not.Null);

            Type lease = typeof(IUIPresentationResourceLease);
            Assert.That(lease.GetInterfaces(), Does.Contain(typeof(IDisposable)));
            Assert.That(lease.GetProperty("ResourceKey"), Is.Not.Null);
            Assert.That(lease.GetProperty("Resource"), Is.Not.Null);
            Assert.That(lease.GetProperty("IsReleased"), Is.Not.Null);
            Assert.That(lease.GetMethod("Release"), Is.Not.Null);

            Type contentProvider = typeof(IUIPresentationContentProvider);
            Assert.That(contentProvider.GetProperty("IsAvailable"), Is.Not.Null);
            Assert.That(contentProvider.GetMethod("AcquireAsync"), Is.Not.Null);
            Assert.That(contentProvider.GetMethod("Mount"), Is.Null);

            Type contentSession = typeof(IUIPresentationContentSession);
            Assert.That(contentSession.GetInterfaces(), Does.Contain(typeof(IDisposable)));
            Assert.That(contentSession.GetMethod("Mount"), Is.Not.Null);
            Assert.That(contentSession.GetMethod("Release"), Is.Not.Null);

            Type stylingProvider = typeof(IUIPresentationStylingProvider);
            Assert.That(stylingProvider.GetMethod("Resolve"), Is.Not.Null);

            var failure = new UIPresentationFailure(
                UIPresentationErrorKeys.ResourceUnavailable,
                "missing");
            Assert.That(UIPresentationResourceLeaseResult.Fail(failure).Lease, Is.Null);
            Assert.That(UIPresentationResourceLeaseResult.Fail(failure).Succeeded, Is.False);
            Assert.That(UIPresentationContentResult.Fail(failure).Session, Is.Null);
            Assert.That(UIPresentationContentResult.Fail(failure).Succeeded, Is.False);
            Assert.That(UIPresentationStyleResult.Fail(failure).Succeeded, Is.False);
            Assert.Throws<ArgumentNullException>(() =>
                UIPresentationResourceLeaseResult.Success(null));
            Assert.Throws<ArgumentNullException>(() =>
                UIPresentationContentResult.Success(null));
        }
    }
}
