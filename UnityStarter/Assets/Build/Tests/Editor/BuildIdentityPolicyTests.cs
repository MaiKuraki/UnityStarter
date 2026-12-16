using System;
using Build.Pipeline.Editor;
using NUnit.Framework;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class BuildIdentityPolicyTests
    {
        [TestCase("com.cyclonegames.unitystarter")]
        [TestCase("com.CycloneGames.BuildFoundation2")]
        public void ValidateApplicationIdentifier_WithPortableSegments_Succeeds(
            string value)
        {
            Assert.DoesNotThrow(
                () => BuildIdentityPolicy.ValidateApplicationIdentifier(value));
        }

        [TestCase("single")]
        [TestCase("com..product")]
        [TestCase("com.product-name")]
        [TestCase("com.product_name")]
        [TestCase("com.2product")]
        public void ValidateApplicationIdentifier_WithCrossPlatformUnsafeValue_Throws(
            string value)
        {
            Assert.Throws<ArgumentException>(
                () => BuildIdentityPolicy.ValidateApplicationIdentifier(value));
        }

        [TestCase(" leading")]
        [TestCase("trailing ")]
        [TestCase("zero\u200Bwidth")]
        [TestCase("private\uE000use")]
        public void ValidatePlainText_WithInvisibleOrUnstableText_Throws(string value)
        {
            Assert.Throws<ArgumentException>(() =>
                BuildIdentityPolicy.ValidatePlainText(value, "Identity", 64));
        }

        [TestCase("0.1.0")]
        [TestCase("2026.8.2")]
        [TestCase("4294967295.0.1")]
        public void ValidateApplicationVersion_WithThreeUnsignedComponents_Succeeds(
            string value)
        {
            Assert.DoesNotThrow(
                () => BuildIdentityPolicy.ValidateApplicationVersion(value));
        }

        [TestCase("v1.2.3")]
        [TestCase("1.2")]
        [TestCase("1.2.3.4")]
        [TestCase("01.2.3")]
        [TestCase("1.-2.3")]
        [TestCase("4294967296.0.1")]
        public void ValidateApplicationVersion_WithNonPortableNativeVersion_Throws(
            string value)
        {
            Assert.Throws<ArgumentException>(
                () => BuildIdentityPolicy.ValidateApplicationVersion(value));
        }

        [TestCase("6.0.0.8249")]
        [TestCase("App: 6.0.0.8249")]
        public void ValidateApplicationDisplayVersion_WithDisplayText_Succeeds(
            string value)
        {
            Assert.DoesNotThrow(
                () => BuildIdentityPolicy.ValidateApplicationDisplayVersion(
                    value));
        }

        [TestCase("6.0.52.124")]
        [TestCase("2026.07.13-release_01")]
        public void ValidatePackageVersion_WithPortablePathSegment_Succeeds(
            string value)
        {
            Assert.DoesNotThrow(
                () => BuildIdentityPolicy.ValidatePackageVersion(
                    value,
                    "Package version"));
        }

        [TestCase("../escape")]
        [TestCase("1/2")]
        [TestCase("1..2")]
        [TestCase("CON")]
        public void ValidatePackageVersion_WithUnsafePathSegment_Throws(
            string value)
        {
            Assert.Throws<ArgumentException>(
                () => BuildIdentityPolicy.ValidatePackageVersion(
                    value,
                    "Package version"));
        }

        [TestCase(BuildIdentityOrigin.ExplicitOverride)]
        [TestCase(BuildIdentityOrigin.LocalDevelopment)]
        [TestCase(BuildIdentityOrigin.LocalPreview)]
        [TestCase(BuildIdentityOrigin.LocalUpdatePreview)]
        public void ValidateIdentityOrigin_WithCurrentOrigin_Succeeds(
            BuildIdentityOrigin value)
        {
            Assert.DoesNotThrow(
                () => BuildIdentityPolicy.ValidateIdentityOrigin(value));
            Assert.That(
                BuildIdentityPolicy.IsCurrentIdentityOriginName(value.ToString()),
                Is.True);
        }

        [TestCase(0)]
        [TestCase(99)]
        public void ValidateIdentityOrigin_WithRetiredOrUndefinedOrigin_Throws(
            int rawValue)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                BuildIdentityPolicy.ValidateIdentityOrigin(
                    (BuildIdentityOrigin)rawValue));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("VersionControl")]
        [TestCase("explicitoOverride")]
        public void IsCurrentIdentityOriginName_WithNonCurrentSerializedValue_IsFalse(
            string value)
        {
            Assert.That(
                BuildIdentityPolicy.IsCurrentIdentityOriginName(value),
                Is.False);
        }
    }
}
