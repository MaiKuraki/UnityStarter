using System;
using System.Buffers;
using System.IO;
using CycloneGames.Persistence.MessagePack;
using MessagePack;
using NUnit.Framework;

namespace CycloneGames.Persistence.Tests.MessagePack
{
    [TestFixture]
    public sealed class MessagePackPersistenceCodecTests
    {
        private static readonly MessagePackPersistenceProfile Profile =
            MessagePackPersistenceProfile.CreateAot(
                "messagepack-nocompress",
                maxDepth: 64,
                maxBufferedMessageSize: PersistenceLimits.HardMaximumPayloadBytes);

        private static readonly MessagePackSerializerOptions WireOptions =
            MessagePackSerializerOptions.DefaultAot with
            {
                MaxDepth = 64,
                MaxBufferedMessageSize = PersistenceLimits.HardMaximumPayloadBytes
            };

        [Test]
        public void Codec_RoundTripsGeneratedClassAndUsesStableIdentifier()
        {
            var codec = new MessagePackPersistenceCodec<MessagePackClassContract>(
                Profile);
            var expected = new MessagePackClassContract
            {
                Revision = 3,
                Name = "pilot"
            };
            var writer = new ArrayBufferWriter<byte>();
            PersistenceWriteContext writeContext = default;

            codec.Serialize(in expected, writer, in writeContext);
            PersistenceReadContext readContext = default;
            MessagePackClassContract actual = codec.Deserialize(
                writer.WrittenMemory,
                in readContext);

            Assert.That(codec.CodecId.Value, Is.EqualTo("messagepack-nocompress"));
            Assert.That(actual.Revision, Is.EqualTo(expected.Revision));
            Assert.That(actual.Name, Is.EqualTo(expected.Name));
        }

        [Test]
        public void Codec_RoundTripsGeneratedStruct()
        {
            var codec = new MessagePackPersistenceCodec<MessagePackStructContract>(
                Profile);
            var expected = new MessagePackStructContract
            {
                Level = 17,
                Enabled = true
            };
            var writer = new ArrayBufferWriter<byte>();
            PersistenceWriteContext writeContext = default;
            codec.Serialize(in expected, writer, in writeContext);

            PersistenceReadContext readContext = default;
            MessagePackStructContract actual = codec.Deserialize(
                writer.WrittenMemory,
                in readContext);

            Assert.That(actual.Level, Is.EqualTo(expected.Level));
            Assert.That(actual.Enabled, Is.EqualTo(expected.Enabled));
        }

        [Test]
        public void Codec_RejectsTrailingAndTruncatedPayloads()
        {
            var codec = new MessagePackPersistenceCodec<MessagePackClassContract>(
                Profile);
            var value = new MessagePackClassContract { Revision = 1, Name = "one" };
            var writer = new ArrayBufferWriter<byte>();
            PersistenceWriteContext writeContext = default;
            codec.Serialize(in value, writer, in writeContext);
            byte[] encoded = writer.WrittenSpan.ToArray();

            var trailing = new byte[encoded.Length + 1];
            Buffer.BlockCopy(encoded, 0, trailing, 0, encoded.Length);
            trailing[trailing.Length - 1] = 0xc0;
            var truncated = new byte[encoded.Length - 1];
            Buffer.BlockCopy(encoded, 0, truncated, 0, truncated.Length);
            PersistenceReadContext readContext = default;

            Assert.Throws<InvalidDataException>(() =>
                codec.Deserialize(trailing, readContext));
            Assert.Catch<Exception>(() =>
                codec.Deserialize(truncated, readContext));
        }

        [Test]
        public void Constructor_RejectsNullProfile()
        {
            Assert.Throws<ArgumentNullException>(() =>
                new MessagePackPersistenceCodec<MessagePackClassContract>(
                    null));
        }

        [Test]
        public void Constructor_RejectsProfileBeyondPersistenceHardLimit()
        {
            MessagePackPersistenceProfile profile = MessagePackPersistenceProfile.CreateAot(
                "messagepack-too-large",
                maxDepth: 64,
                maxBufferedMessageSize: PersistenceLimits.HardMaximumPayloadBytes + 1);

            Assert.Throws<ArgumentException>(() =>
                new MessagePackPersistenceCodec<MessagePackClassContract>(
                    profile));
        }

        [Test]
        public void Codec_UsesProfileWireIdAsCodecIdentity()
        {
            MessagePackPersistenceProfile profile = MessagePackPersistenceProfile.CreateAot(
                "messagepack-compat-v1",
                maxDepth: 64,
                maxBufferedMessageSize: PersistenceLimits.HardMaximumPayloadBytes);
            var codec = new MessagePackPersistenceCodec<MessagePackClassContract>(profile);

            Assert.That(codec.CodecId.Value, Is.EqualTo("messagepack-compat-v1"));
        }

        [Test]
        public void Profile_RejectsWeakBaseSelectionInvalidWireIdAndLimits()
        {
            Assert.Throws<ArgumentException>(() =>
                MessagePackPersistenceProfile.CreateAot(
                    "messagepack-invalid",
                    MessagePackFormatterFactory.Default));
            Assert.Throws<ArgumentException>(() =>
                MessagePackPersistenceProfile.CreateAot("Invalid"));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                MessagePackPersistenceProfile.CreateAot("valid-id", maxDepth: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                MessagePackPersistenceProfile.CreateAot("valid-id", maxBufferedMessageSize: 0));
        }

        [Test]
        public void Profile_SupportsCompatibilitySettingsAndValidatedOptions()
        {
            var settings = new MessagePackPersistenceProfileSettings(
                "messagepack-compatible-v1",
                maxDepth: 32,
                maxBufferedMessageSize: 4096,
                validateRequiredMembers: false,
                validateNullableAnnotations: false,
                throwOnLegacyFormatter: false);
            MessagePackPersistenceProfile profile =
                MessagePackPersistenceProfile.CreateAot(settings);

            Assert.That(profile.WireId, Is.EqualTo("messagepack-compatible-v1"));
            Assert.That(profile.Settings.ValidateRequiredMembers, Is.False);
            Assert.That(profile.Settings.ValidateNullableAnnotations, Is.False);
            Assert.That(profile.Settings.ThrowOnLegacyFormatter, Is.False);

            MessagePackSerializerOptions options = MessagePackSerializerOptions.DefaultAot with
            {
                MaxDepth = 32,
                MaxBufferedMessageSize = 4096
            };
            MessagePackPersistenceProfile validated =
                MessagePackPersistenceProfile.CreateValidated("messagepack-validated-v1", options);
            Assert.That(validated.MaxDepth, Is.EqualTo(32));
        }

        [Test]
        public void CreateValidated_RejectsMessageProcessor()
        {
            MessagePackSerializerOptions processed =
                MessagePackSerializerOptions.DefaultAot.WithFraming();

            Assert.Throws<ArgumentException>(() =>
                MessagePackPersistenceProfile.CreateValidated(
                    "messagepack-processed-v1",
                    processed));
        }

        [Test]
        public void Codec_UsesStandardUncompressedWireProfile()
        {
            var value = new MessagePackClassContract { Revision = 5, Name = "stable" };
            var codec = new MessagePackPersistenceCodec<MessagePackClassContract>(
                Profile);
            var writer = new ArrayBufferWriter<byte>();
            PersistenceWriteContext context = default;

            codec.Serialize(in value, writer, in context);
            byte[] expected = MessagePackSerializer.Serialize(value, WireOptions);

            CollectionAssert.AreEqual(expected, writer.WrittenSpan.ToArray());
        }
    }

    [MessagePackObject]
    public sealed class MessagePackClassContract
    {
        [Key(0)]
        public int Revision { get; set; }

        [Key(1)]
        public string Name { get; set; }
    }

    [MessagePackObject]
    public struct MessagePackStructContract
    {
        [Key(0)]
        public int Level;

        [Key(1)]
        public bool Enabled;
    }
}
