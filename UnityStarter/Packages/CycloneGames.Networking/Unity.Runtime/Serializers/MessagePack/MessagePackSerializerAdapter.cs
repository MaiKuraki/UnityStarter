#if CYCLONEGAMES_HAS_MESSAGEPACK
using System;
using System.Buffers;
using System.IO;
using CycloneGames.Networking.Serialization;
using MessagePack.Unity;

namespace CycloneGames.Networking.Serializer.MessagePack
{
    /// <summary>
    /// MessagePack-CSharp adapter for network payloads. Message DTOs require source-generated formatters.
    /// </summary>
    public sealed class MessagePackSerializerAdapter
        : INetSerializer, INetCodecContractProvider, INetFrameSerializer
    {
        private const int INITIAL_BUFFER_SIZE = 256;
        private const int MAX_RETAINED_BUFFER_SIZE = NetworkConstants.MaxMTU;

        // Scratch writers are thread-local, so concurrent calls on different threads
        // do not share buffers.
        [ThreadStatic] private static PooledBufferWriter _threadWriter;
        [ThreadStatic] private static FixedBufferWriter _threadFixedWriter;

        private static readonly MessagePackNetworkProfile DefaultProfile =
            MessagePackNetworkProfile.CreateAot(
                UnityFormatterFactory.Instance);

        private readonly MessagePackNetworkProfile _profile;

        public MessagePackSerializerAdapter()
            : this(DefaultProfile)
        {
        }

        public MessagePackSerializerAdapter(MessagePackNetworkProfile profile)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        }

        public NetworkCodecContract CodecContract => _profile.CodecContract;

        public void Serialize<T>(in T value, byte[] buffer, int offset, out int writtenBytes) where T : struct
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            if ((uint)offset > (uint)buffer.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset));
            }

            FixedBufferWriter bufferWriter = GetThreadFixedWriter(buffer, offset);
            try
            {
                _profile.Serialize(bufferWriter, in value);
                writtenBytes = bufferWriter.WrittenCount;
                if (writtenBytes > _profile.MaxPayloadSize)
                {
                    throw new InvalidDataException(
                        $"MessagePack payload length {writtenBytes} exceeds the network profile limit {_profile.MaxPayloadSize}.");
                }

                bufferWriter.FlushToDestination();
            }
            finally
            {
                bufferWriter.Release();
            }
        }

        public void Serialize<T>(in T value, INetWriter writer) where T : struct
        {
            if (writer == null)
            {
                throw new ArgumentNullException(nameof(writer));
            }

            PooledBufferWriter bufferWriter = GetThreadWriter();
            try
            {
                _profile.Serialize(bufferWriter, in value);
                ReadOnlySpan<byte> written = bufferWriter.WrittenSpan;
                if (written.Length > _profile.MaxPayloadSize)
                {
                    throw new InvalidDataException(
                        $"MessagePack payload length {written.Length} exceeds the network profile limit {_profile.MaxPayloadSize}.");
                }

                writer.WriteBytes(written);
            }
            finally
            {
                bufferWriter.TrimOversizedBuffer();
            }
        }

        public T Deserialize<T>(ReadOnlySpan<byte> data) where T : struct
        {
            if (data.Length > _profile.MaxPayloadSize)
            {
                throw new InvalidDataException(
                    $"MessagePack payload length {data.Length} exceeds the network profile limit {_profile.MaxPayloadSize}.");
            }

            return _profile.DeserializeFrame<T>(data);
        }

        public T DeserializeFrame<T>(ReadOnlyMemory<byte> data) where T : struct
        {
            if (data.Length > _profile.MaxPayloadSize)
            {
                throw new InvalidDataException(
                    $"MessagePack payload length {data.Length} exceeds the network profile limit {_profile.MaxPayloadSize}.");
            }

            return _profile.DeserializeFrame<T>(data);
        }

        public T Deserialize<T>(INetReader reader) where T : struct
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }

            if (reader.Remaining > _profile.MaxPayloadSize)
            {
                throw new InvalidDataException(
                    $"MessagePack payload length {reader.Remaining} exceeds the network profile limit {_profile.MaxPayloadSize}.");
            }

            ReadOnlySpan<byte> span = reader.ReadBytesSpan(reader.Remaining);
            return Deserialize<T>(span);
        }

        private static PooledBufferWriter GetThreadWriter()
        {
            PooledBufferWriter writer = _threadWriter;
            if (writer == null)
            {
                writer = new PooledBufferWriter(INITIAL_BUFFER_SIZE);
                _threadWriter = writer;
            }

            writer.Reset();
            return writer;
        }

        private static FixedBufferWriter GetThreadFixedWriter(byte[] buffer, int offset)
        {
            FixedBufferWriter writer = _threadFixedWriter;
            if (writer == null)
            {
                writer = new FixedBufferWriter();
                _threadFixedWriter = writer;
            }

            writer.Reset(buffer, offset);
            return writer;
        }

        private sealed class PooledBufferWriter : IBufferWriter<byte>
        {
            private byte[] _buffer;
            private int _written;

            public PooledBufferWriter(int initialCapacity)
            {
                _buffer = ArrayPool<byte>.Shared.Rent(initialCapacity);
            }

            public ReadOnlySpan<byte> WrittenSpan => new ReadOnlySpan<byte>(_buffer, 0, _written);

            public void Reset()
            {
                _written = 0;
                if (_buffer == null)
                {
                    _buffer = ArrayPool<byte>.Shared.Rent(INITIAL_BUFFER_SIZE);
                }
            }

            public void Advance(int count)
            {
                if (count < 0 || count > _buffer.Length - _written)
                {
                    throw new ArgumentOutOfRangeException(nameof(count));
                }

                _written += count;
            }

            public Memory<byte> GetMemory(int sizeHint = 0)
            {
                EnsureCapacity(sizeHint);
                return new Memory<byte>(_buffer, _written, _buffer.Length - _written);
            }

            public Span<byte> GetSpan(int sizeHint = 0)
            {
                EnsureCapacity(sizeHint);
                return new Span<byte>(_buffer, _written, _buffer.Length - _written);
            }

            public void TrimOversizedBuffer()
            {
                if (_buffer == null || _buffer.Length <= MAX_RETAINED_BUFFER_SIZE)
                {
                    return;
                }

                ArrayPool<byte>.Shared.Return(_buffer);
                _buffer = ArrayPool<byte>.Shared.Rent(INITIAL_BUFFER_SIZE);
            }

            private void EnsureCapacity(int sizeHint)
            {
                if (sizeHint < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(sizeHint));
                }

                if (sizeHint == 0)
                {
                    sizeHint = 1;
                }

                if (_buffer == null)
                {
                    _buffer = ArrayPool<byte>.Shared.Rent(Math.Max(INITIAL_BUFFER_SIZE, sizeHint));
                    return;
                }

                if (sizeHint <= _buffer.Length - _written)
                {
                    return;
                }

                int required = checked(_written + sizeHint);
                int newCapacity = Math.Max(required, _buffer.Length * 2);
                byte[] newBuffer = ArrayPool<byte>.Shared.Rent(newCapacity);
                Buffer.BlockCopy(_buffer, 0, newBuffer, 0, _written);
                ArrayPool<byte>.Shared.Return(_buffer);
                _buffer = newBuffer;
            }
        }

        private sealed class FixedBufferWriter : IBufferWriter<byte>
        {
            private byte[] _buffer;
            private int _offset;
            private int _capacity;
            private int _written;
            private byte[] _spillBuffer;
            private int _spillStart;
            private int _spillWritten;

            public int WrittenCount => _written;

            public void Reset(byte[] buffer, int offset)
            {
                ReturnSpillBuffer();
                _buffer = buffer;
                _offset = offset;
                _capacity = buffer.Length - offset;
                _written = 0;
                _spillStart = 0;
            }

            public void Release()
            {
                ReturnSpillBuffer();
                _buffer = null;
                _offset = 0;
                _capacity = 0;
                _written = 0;
                _spillStart = 0;
            }

            public void FlushToDestination()
            {
                if (_spillWritten <= 0)
                {
                    return;
                }

                Buffer.BlockCopy(
                    _spillBuffer,
                    0,
                    _buffer,
                    _offset + _spillStart,
                    _spillWritten);
            }

            public void Advance(int count)
            {
                if (count < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(count));
                }

                int writable = _spillBuffer == null
                    ? _capacity - _written
                    : _spillBuffer.Length - _spillWritten;
                if (count > writable || (long)_written + count > _capacity)
                {
                    throw new ArgumentException(
                        "Destination buffer is too small for the serialized MessagePack payload.");
                }

                _written += count;
                if (_spillBuffer != null)
                {
                    _spillWritten += count;
                }
            }

            public Memory<byte> GetMemory(int sizeHint = 0)
            {
                EnsureCapacity(sizeHint);
                if (_spillBuffer != null)
                {
                    return new Memory<byte>(
                        _spillBuffer,
                        _spillWritten,
                        _spillBuffer.Length - _spillWritten);
                }

                return new Memory<byte>(_buffer, _offset + _written, _capacity - _written);
            }

            public Span<byte> GetSpan(int sizeHint = 0)
            {
                EnsureCapacity(sizeHint);
                if (_spillBuffer != null)
                {
                    return new Span<byte>(
                        _spillBuffer,
                        _spillWritten,
                        _spillBuffer.Length - _spillWritten);
                }

                return new Span<byte>(_buffer, _offset + _written, _capacity - _written);
            }

            private void EnsureCapacity(int sizeHint)
            {
                if (sizeHint < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(sizeHint));
                }

                if (_buffer == null)
                {
                    throw new InvalidOperationException("The destination buffer was not initialized.");
                }

                if (_spillBuffer == null && sizeHint <= _capacity - _written)
                {
                    return;
                }

                if (_spillBuffer == null)
                {
                    _spillStart = _written;
                }
                else if (sizeHint <= _spillBuffer.Length - _spillWritten)
                {
                    return;
                }

                // IBufferWriter may request a contiguous span larger than the remaining destination
                // even when the final payload fits. Serialize through spill storage, then copy once.
                int minimum = Math.Max(sizeHint, 1);
                int newCapacity = _spillBuffer == null
                    ? Math.Max(minimum, INITIAL_BUFFER_SIZE)
                    : Math.Max(minimum, _spillBuffer.Length * 2);
                byte[] newSpill = ArrayPool<byte>.Shared.Rent(newCapacity);
                if (_spillWritten > 0)
                {
                    Buffer.BlockCopy(
                        _spillBuffer,
                        0,
                        newSpill,
                        0,
                        _spillWritten);
                }

                ReturnSpillBuffer(clearWritten: false);
                _spillBuffer = newSpill;
            }

            private void ReturnSpillBuffer(bool clearWritten = true)
            {
                if (_spillBuffer != null)
                {
                    ArrayPool<byte>.Shared.Return(_spillBuffer);
                    _spillBuffer = null;
                }

                if (clearWritten)
                {
                    _spillWritten = 0;
                }
            }
        }
    }
}
#endif
