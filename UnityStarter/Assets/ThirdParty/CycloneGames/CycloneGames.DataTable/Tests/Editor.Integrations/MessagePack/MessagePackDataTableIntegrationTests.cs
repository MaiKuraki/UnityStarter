using System;
using System.IO;
using System.Threading;
using CycloneGames.DataTable.Unity.Integrations.MessagePack;
using MessagePack;
using NUnit.Framework;
using UnityEditor.PackageManager;
using MessagePackIntegration = CycloneGames.DataTable.Unity.Integrations.MessagePack;

namespace CycloneGames.DataTable.Tests.Editor.Integrations.MessagePack
{
    [MessagePackSerializable(typeof(TestRow[]))]
    public sealed partial class TestRowSerializationRoots
    {
    }

    public sealed class MessagePackDataTableIntegrationTests
    {
        private static readonly MessagePackSerializerOptions Options =
            MessagePackSerializerOptions.DefaultAot with
            {
                MaxDepth = 16,
                MaxBufferedMessageSize = 1024 * 1024
            };

        private static readonly MessagePackDataTableProfile Profile =
            MessagePackDataTableProfile.CreateAot(
                maxDepth: 16,
                maxBufferedMessageSize: 1024 * 1024);

        private static readonly DataTableLoadLimits Limits = new DataTableLoadLimits(
            maxTableCount: 8,
            maxBytesPerTable: 1024 * 1024,
            maxTotalBytes: 8L * 1024 * 1024,
            maxRowsPerTable: 4,
            maxTableNameLength: 64);

        [Test]
        public void InstalledUnityClientAndRuntimeAssemblies_HaveMatchingVersions()
        {
            PackageInfo package = PackageInfo.FindForPackageName("com.messagepack-csharp.unity");
            Assert.That(package, Is.Not.Null, "The MessagePack Unity client package must be registered.");

            string semanticVersion = package.version.Split('-', '+')[0];
            Assert.That(Version.TryParse(semanticVersion, out Version packageVersion), Is.True);
            AssertMatchingVersion(
                packageVersion,
                typeof(MessagePackSerializer).Assembly.GetName().Version,
                "MessagePack.dll");
            Assert.That(
                typeof(MessagePackObjectAttribute).Assembly,
                Is.SameAs(typeof(MessagePackSerializer).Assembly),
                "MessagePack annotations must be part of MessagePack.dll in MessagePack 4.0.");
        }

        [Test]
        public void Build_UsesSourceGeneratedFormattersAndBuildsImmutableLookup()
        {
            TestRow[] rows =
            {
                new TestRow { Id = 7, Name = "alpha" },
                new TestRow { Id = 13, Name = "beta" }
            };
            byte[] payload = MessagePackSerializer.Serialize(rows, Options);

            DataTable<TestRow> table = MessagePackIntegration.MessagePackDataTableDecoder.Build<TestRow>(
                payload,
                Profile,
                Limits);

            Assert.That(table.Count, Is.EqualTo(2));
            Assert.That(table.Get(13).Name, Is.EqualTo("beta"));
            Assert.That(table.TryGet(7, out TestRow row), Is.True);
            Assert.That(row.Name, Is.EqualTo("alpha"));
        }

        [Test]
        public void Build_RejectsTrailingPayloadBytes()
        {
            byte[] encoded = MessagePackSerializer.Serialize(
                new[] { new TestRow { Id = 1, Name = "one" } },
                Options);
            var payload = new byte[encoded.Length + 1];
            Buffer.BlockCopy(encoded, 0, payload, 0, encoded.Length);
            payload[payload.Length - 1] = 0xc0;

            Assert.Throws<InvalidDataException>(() =>
                MessagePackIntegration.MessagePackDataTableDecoder.Build<TestRow>(
                    payload,
                    Profile,
                    Limits));
        }

        [Test]
        public void Build_RejectsTruncatedPayload()
        {
            byte[] encoded = MessagePackSerializer.Serialize(
                new[] { new TestRow { Id = 1, Name = "one" } },
                Options);
            var truncated = new byte[encoded.Length - 1];
            Buffer.BlockCopy(encoded, 0, truncated, 0, truncated.Length);

            Assert.Throws<InvalidDataException>(() =>
                MessagePackIntegration.MessagePackDataTableDecoder.Build<TestRow>(
                    truncated,
                    Profile,
                    Limits));
        }

        [Test]
        public void Build_RejectsFramedPayload()
        {
            MessagePackSerializerOptions processedOptions = Options.WithFraming();
            byte[] payload = MessagePackSerializer.Serialize(
                new[] { new TestRow { Id = 1, Name = "one" } },
                processedOptions);

            Assert.Throws<InvalidDataException>(() =>
                MessagePackIntegration.MessagePackDataTableDecoder.Build<TestRow>(
                    payload,
                    Profile,
                    Limits));
        }

        [Test]
        public void Build_RejectsPayloadBeyondPerTableByteLimit()
        {
            byte[] payload = MessagePackSerializer.Serialize(
                new[] { new TestRow { Id = 1, Name = "one" } },
                Options);
            var oneByteLimit = new DataTableLoadLimits(
                maxTableCount: 1,
                maxBytesPerTable: 1,
                maxTotalBytes: 1,
                maxRowsPerTable: 4,
                maxTableNameLength: 32);
            MessagePackDataTableProfile oneByteProfile = MessagePackDataTableProfile.CreateAot(
                maxDepth: 16,
                maxBufferedMessageSize: 1);

            Assert.Throws<InvalidOperationException>(() =>
                MessagePackIntegration.MessagePackDataTableDecoder.Build<TestRow>(
                    payload,
                    oneByteProfile,
                    oneByteLimit));
        }

        [Test]
        public void Build_ObservesAlreadyCanceledTokenBeforeParsing()
        {
            byte[] payload = MessagePackSerializer.Serialize(
                new[] { new TestRow { Id = 1, Name = "one" } },
                Options);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            Assert.Throws<OperationCanceledException>(() =>
                MessagePackIntegration.MessagePackDataTableDecoder.Build<TestRow>(
                    payload,
                    Profile,
                    Limits,
                    cancellation.Token));
        }

        [Test]
        public void Build_RejectsDeclaredRowCountBeforeMaterialization()
        {
            byte[] payload = MessagePackSerializer.Serialize(
                new[]
                {
                    new TestRow { Id = 1, Name = "one" },
                    new TestRow { Id = 2, Name = "two" }
                },
                Options);
            var oneRowLimit = new DataTableLoadLimits(
                maxTableCount: 1,
                maxBytesPerTable: 1024 * 1024,
                maxTotalBytes: 1024 * 1024,
                maxRowsPerTable: 1,
                maxTableNameLength: 32);

            Assert.Throws<InvalidDataException>(() =>
                MessagePackIntegration.MessagePackDataTableDecoder.Build<TestRow>(
                    payload,
                    Profile,
                    oneRowLimit));
        }

        [Test]
        public void Build_RejectsProfileBufferLimitBeyondTableLimit()
        {
            byte[] payload = MessagePackSerializer.Serialize(
                new[] { new TestRow { Id = 1, Name = "one" } },
                Options);
            MessagePackDataTableProfile oversizedProfile = MessagePackDataTableProfile.CreateAot(
                maxDepth: 16,
                maxBufferedMessageSize: 2 * 1024 * 1024);

            ArgumentException exception = Assert.Throws<ArgumentException>(() =>
                MessagePackIntegration.MessagePackDataTableDecoder.Build<TestRow>(
                    payload,
                    oversizedProfile,
                    Limits));

            Assert.That(exception.ParamName, Is.EqualTo("profile"));
        }

        [Test]
        public void Build_RejectsNullProfile()
        {
            byte[] payload = MessagePackSerializer.Serialize(
                new[] { new TestRow { Id = 1, Name = "one" } },
                Options);

            Assert.Throws<ArgumentNullException>(() =>
                MessagePackIntegration.MessagePackDataTableDecoder.Build<TestRow>(
                    payload,
                    null,
                    Limits));
        }

        [Test]
        public void Profile_RejectsWeakBaseSelectionAndInvalidLimits()
        {
            Assert.Throws<ArgumentException>(() =>
                MessagePackDataTableProfile.CreateAot(MessagePackFormatterFactory.Default));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                MessagePackDataTableProfile.CreateAot(maxDepth: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                MessagePackDataTableProfile.CreateAot(maxBufferedMessageSize: 0));
        }

        [Test]
        public void Profile_SupportsCompatibilitySettingsAndValidatedOptions()
        {
            var settings = new MessagePackDataTableProfileSettings(
                maxDepth: 32,
                maxBufferedMessageSize: 4096,
                validateRequiredMembers: false,
                validateNullableAnnotations: false,
                throwOnLegacyFormatter: false);
            MessagePackDataTableProfile profile = MessagePackDataTableProfile.CreateAot(settings);

            Assert.That(profile.Settings.ValidateRequiredMembers, Is.False);
            Assert.That(profile.Settings.ValidateNullableAnnotations, Is.False);
            Assert.That(profile.Settings.ThrowOnLegacyFormatter, Is.False);

            MessagePackSerializerOptions options = MessagePackSerializerOptions.DefaultAot with
            {
                MaxDepth = 32,
                MaxBufferedMessageSize = 4096
            };
            MessagePackDataTableProfile validated =
                MessagePackDataTableProfile.CreateValidated(options);
            Assert.That(validated.MaxDepth, Is.EqualTo(32));
        }

        [Test]
        public void CreateValidated_RejectsMessageProcessor()
        {
            MessagePackSerializerOptions processed =
                MessagePackSerializerOptions.DefaultAot.WithFraming();

            Assert.Throws<ArgumentException>(() =>
                MessagePackDataTableProfile.CreateValidated(processed));
        }

        private static void AssertMatchingVersion(
            Version packageVersion,
            Version assemblyVersion,
            string assemblyName)
        {
            Assert.That(assemblyVersion, Is.Not.Null, $"{assemblyName} must expose an assembly version.");
            Assert.That(
                new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build),
                Is.EqualTo(new Version(packageVersion.Major, packageVersion.Minor, packageVersion.Build)),
                $"{assemblyName} must match the registered MessagePack Unity client package version.");
        }
    }

    [MessagePackObject]
    public sealed class TestRow : IDataRow
    {
        [Key(0)]
        public int Id { get; set; }

        [Key(1)]
        public string Name { get; set; }
    }
}
