using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace CycloneGames.Hash.Core
{
    /// <summary>
    /// Pure C# XXH64 implementation for fast non-cryptographic content hashing.
    /// The mutable state owns a 32-byte inline tail buffer and does not allocate. A state has one
    /// mutation owner and is not safe for concurrent <see cref="Append(ReadOnlySpan{byte})"/> calls.
    /// Copies are independent snapshots because the state contains no references or native memory.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct XxHash64
    {
        public const int HashSizeInBytes = sizeof(ulong);

        private const ulong PRIME64_1 = 0x9E3779B185EBCA87UL;
        private const ulong PRIME64_2 = 0xC2B2AE3D27D4EB4FUL;
        private const ulong PRIME64_3 = 0x165667B19E3779F9UL;
        private const ulong PRIME64_4 = 0x85EBCA77C2B2AE63UL;
        private const ulong PRIME64_5 = 0x27D4EB2F165667C5UL;

        private ulong _lane1;
        private ulong _lane2;
        private ulong _lane3;
        private ulong _lane4;
        private ulong _totalLength;
        private int _memorySize;
        private byte _initialized;
        private ulong _buf0;
        private ulong _buf1;
        private ulong _buf2;
        private ulong _buf3;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static XxHash64 Create(ulong seed = 0UL)
        {
            XxHash64 state = default;
            state.Reset(seed);
            return state;
        }

        /// <summary>
        /// Resets the state for reuse. Buffered bytes are cleared so a reused state does not retain
        /// the tail of the previous input.
        /// </summary>
        public void Reset(ulong seed = 0UL)
        {
            unchecked
            {
                _lane1 = seed + PRIME64_1 + PRIME64_2;
                _lane2 = seed + PRIME64_2;
                _lane3 = seed;
                _lane4 = seed - PRIME64_1;
            }

            _totalLength = 0UL;
            _memorySize = 0;
            _buf0 = 0UL;
            _buf1 = 0UL;
            _buf2 = 0UL;
            _buf3 = 0UL;
            _initialized = 1;
        }

        public void Append(ReadOnlySpan<byte> data)
        {
            EnsureInitialized();

            int length = data.Length;
            if (length == 0)
            {
                return;
            }

            unchecked
            {
                _totalLength += (ulong)length;
            }

            int offset = 0;
            if (_memorySize > 0)
            {
                Span<byte> buffer = BufferSpan;
                int fillLength = 32 - _memorySize;
                if (length < fillLength)
                {
                    data.CopyTo(buffer.Slice(_memorySize));
                    _memorySize += length;
                    return;
                }

                data.Slice(0, fillLength).CopyTo(buffer.Slice(_memorySize));
                ProcessStripe(buffer);
                offset = fillLength;
                _memorySize = 0;
            }

            if (length - offset >= 32)
            {
                int limit = length - 32;
                do
                {
                    _lane1 = Round(_lane1, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(offset)));
                    _lane2 = Round(_lane2, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(offset + 8)));
                    _lane3 = Round(_lane3, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(offset + 16)));
                    _lane4 = Round(_lane4, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(offset + 24)));
                    offset += 32;
                }
                while (offset <= limit);
            }

            if (offset < length)
            {
                data.Slice(offset).CopyTo(BufferSpan);
                _memorySize = length - offset;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Append(byte[] data, int offset, int count)
        {
            Append(new ReadOnlySpan<byte>(data, offset, count));
        }

        public ulong GetDigest()
        {
            unchecked
            {
                ulong h64;

                if (_totalLength >= 32)
                {
                    h64 = RotateLeft(_lane1, 1) + RotateLeft(_lane2, 7) + RotateLeft(_lane3, 12) + RotateLeft(_lane4, 18);
                    h64 = MergeRound(h64, _lane1);
                    h64 = MergeRound(h64, _lane2);
                    h64 = MergeRound(h64, _lane3);
                    h64 = MergeRound(h64, _lane4);
                }
                else
                {
                    h64 = _lane3 + PRIME64_5;
                }

                h64 += _totalLength;

                ReadOnlySpan<byte> remaining = BufferSpan.Slice(0, _memorySize);
                int offset = 0;

                while (offset + 8 <= _memorySize)
                {
                    h64 ^= Round(0UL, BinaryPrimitives.ReadUInt64LittleEndian(remaining.Slice(offset)));
                    h64 = RotateLeft(h64, 27) * PRIME64_1 + PRIME64_4;
                    offset += 8;
                }

                if (offset + 4 <= _memorySize)
                {
                    h64 ^= (ulong)BinaryPrimitives.ReadUInt32LittleEndian(remaining.Slice(offset)) * PRIME64_1;
                    h64 = RotateLeft(h64, 23) * PRIME64_2 + PRIME64_3;
                    offset += 4;
                }

                while (offset < _memorySize)
                {
                    h64 ^= remaining[offset] * PRIME64_5;
                    h64 = RotateLeft(h64, 11) * PRIME64_1;
                    offset++;
                }

                h64 ^= h64 >> 33;
                h64 *= PRIME64_2;
                h64 ^= h64 >> 29;
                h64 *= PRIME64_3;
                h64 ^= h64 >> 32;

                return h64;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryWriteHash(Span<byte> destination)
        {
            return TryWriteHashBigEndian(destination);
        }

        public bool TryWriteHashBigEndian(Span<byte> destination)
        {
            if (destination.Length < HashSizeInBytes)
            {
                return false;
            }

            BinaryPrimitives.WriteUInt64BigEndian(destination, GetDigest());
            return true;
        }

        /// <summary>
        /// Writes the numeric digest in little-endian order for explicitly little-endian local formats.
        /// This is not the canonical xxHash byte representation.
        /// </summary>
        public bool TryWriteHashLittleEndian(Span<byte> destination)
        {
            if (destination.Length < HashSizeInBytes)
            {
                return false;
            }

            BinaryPrimitives.WriteUInt64LittleEndian(destination, GetDigest());
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong Compute(ReadOnlySpan<byte> data, ulong seed = 0UL)
        {
            XxHash64 state = Create(seed);
            state.Append(data);
            return state.GetDigest();
        }

        private Span<byte> BufferSpan
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref _buf0, 4));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void EnsureInitialized()
        {
            if (_initialized == 0)
            {
                Reset();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ProcessStripe(ReadOnlySpan<byte> stripe)
        {
            _lane1 = Round(_lane1, BinaryPrimitives.ReadUInt64LittleEndian(stripe));
            _lane2 = Round(_lane2, BinaryPrimitives.ReadUInt64LittleEndian(stripe.Slice(8)));
            _lane3 = Round(_lane3, BinaryPrimitives.ReadUInt64LittleEndian(stripe.Slice(16)));
            _lane4 = Round(_lane4, BinaryPrimitives.ReadUInt64LittleEndian(stripe.Slice(24)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Round(ulong accumulator, ulong input)
        {
            unchecked
            {
                accumulator += input * PRIME64_2;
                accumulator = RotateLeft(accumulator, 31);
                accumulator *= PRIME64_1;
                return accumulator;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong MergeRound(ulong accumulator, ulong value)
        {
            unchecked
            {
                accumulator ^= Round(0UL, value);
                accumulator = accumulator * PRIME64_1 + PRIME64_4;
                return accumulator;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong RotateLeft(ulong value, int count)
        {
            return (value << count) | (value >> (64 - count));
        }
    }
}
