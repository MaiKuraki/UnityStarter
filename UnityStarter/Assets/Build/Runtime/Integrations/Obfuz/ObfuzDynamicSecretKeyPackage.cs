using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Build.Pipeline.Integrations.Obfuz.Runtime
{
    /// <summary>
    /// Encodes the dynamic-key package shared by the build publisher and runtime
    /// resolver. The package carries no project path, URL, seed, or log message.
    /// </summary>
    public static class ObfuzDynamicSecretKeyPackage
    {
        private const byte FormatVersion = 1;
        private const int SecretKeyLength = 1024;
        private const int ChecksumLength = 32;
        private const int MaximumIdentityUtf8Bytes = 128;
        private const int MaximumAssemblyNameUtf8Bytes = 256;
        private const int MaximumAssemblyCount = 64;
        private const int MaximumPackageBytes = 64 * 1024;
        private const int KeyIdHexLength = 64;

        private static readonly byte[] Magic =
        {
            (byte)'O',
            (byte)'B',
            (byte)'F',
            (byte)'U',
            (byte)'Z',
            (byte)'P',
            (byte)'K',
            (byte)'G'
        };

        private static readonly UTF8Encoding StrictUtf8 =
            new UTF8Encoding(false, true);

        public static byte[] Create(
            byte[] secretKey,
            string target,
            string scriptingBackend,
            IReadOnlyList<string> assemblyScope)
        {
            if (secretKey == null || secretKey.Length != SecretKeyLength)
            {
                throw new ArgumentException(
                    $"Dynamic secret key must contain exactly " +
                    $"{SecretKeyLength} bytes.",
                    nameof(secretKey));
            }

            string normalizedTarget = ValidateIdentity(
                target,
                nameof(target),
                "package target");
            string normalizedBackend = ValidateIdentity(
                scriptingBackend,
                nameof(scriptingBackend),
                "package scripting backend");
            string[] normalizedScope = NormalizeAssemblyScope(assemblyScope);
            string keyId = ComputeKeyId(secretKey);
            int contentLength = CalculateContentLength(
                normalizedTarget,
                normalizedBackend,
                normalizedScope,
                keyId);
            int packageLength = checked(contentLength + ChecksumLength);
            if (packageLength > MaximumPackageBytes)
            {
                throw new InvalidOperationException(
                    $"Dynamic-key package exceeds the " +
                    $"{MaximumPackageBytes}-byte limit.");
            }

            byte[] package = new byte[packageLength];
            int offset = 0;
            Buffer.BlockCopy(Magic, 0, package, offset, Magic.Length);
            offset += Magic.Length;
            package[offset++] = FormatVersion;
            package[offset++] = 0;
            WriteUInt16(package, ref offset, SecretKeyLength);
            WriteString(package, ref offset, normalizedTarget);
            WriteString(package, ref offset, normalizedBackend);
            WriteUInt16(package, ref offset, normalizedScope.Length);
            for (int index = 0; index < normalizedScope.Length; index++)
            {
                WriteString(package, ref offset, normalizedScope[index]);
            }

            WriteString(package, ref offset, keyId);
            Buffer.BlockCopy(
                secretKey,
                0,
                package,
                offset,
                SecretKeyLength);
            offset += SecretKeyLength;
            if (offset != packageLength - ChecksumLength)
            {
                throw new InvalidOperationException(
                    "Dynamic-key package length calculation changed.");
            }

            byte[] checksum = ComputeSha256(
                package,
                0,
                packageLength - ChecksumLength);
            Buffer.BlockCopy(
                checksum,
                0,
                package,
                packageLength - ChecksumLength,
                ChecksumLength);
            return package;
        }

        public static bool TryRead(
            ArraySegment<byte> package,
            string expectedKeyId,
            string expectedTarget,
            string expectedScriptingBackend,
            IReadOnlyList<string> expectedAssemblyScope,
            out byte[] secretKey,
            out ObfuzDynamicSecretKeyPackageMetadata metadata,
            out string error)
        {
            secretKey = null;
            metadata = null;
            error = null;
            if (package.Array == null
                || package.Count <= 0
                || package.Offset < 0
                || package.Offset > package.Array.Length - package.Count
                || package.Count > MaximumPackageBytes)
            {
                error = "Dynamic-key package buffer is empty or outside its budget.";
                return false;
            }

            if (package.Count
                < Magic.Length + 4 + KeyIdHexLength + SecretKeyLength + ChecksumLength)
            {
                error = "Dynamic-key package is shorter than its fixed fields.";
                return false;
            }

            int offset = package.Offset;
            int end = package.Offset + package.Count;
            int checksumOffset = end - ChecksumLength;
            for (int index = 0; index < Magic.Length; index++)
            {
                if (package.Array[offset + index] != Magic[index])
                {
                    error = "Dynamic-key package magic is invalid.";
                    return false;
                }
            }

            offset += Magic.Length;
            if (package.Array[offset] != FormatVersion
                || package.Array[offset + 1] != 0)
            {
                error = "Dynamic-key package version or reserved flags are unsupported.";
                return false;
            }

            offset += 2;
            if (!TryReadUInt16(
                    package.Array,
                    ref offset,
                    checksumOffset,
                    out int keyLength)
                || keyLength != SecretKeyLength)
            {
                error = "Dynamic-key package declares an unsupported key length.";
                return false;
            }

            if (!TryReadString(
                    package.Array,
                    ref offset,
                    checksumOffset,
                    MaximumIdentityUtf8Bytes,
                    out string target)
                || string.IsNullOrWhiteSpace(target)
                || !TryReadString(
                    package.Array,
                    ref offset,
                    checksumOffset,
                    MaximumIdentityUtf8Bytes,
                    out string backend)
                || string.IsNullOrWhiteSpace(backend)
                || !TryReadUInt16(
                    package.Array,
                    ref offset,
                    checksumOffset,
                    out int assemblyCount)
                || assemblyCount <= 0
                || assemblyCount > MaximumAssemblyCount)
            {
                error = "Dynamic-key package metadata is incomplete.";
                return false;
            }

            var assemblyScope = new string[assemblyCount];
            for (int index = 0; index < assemblyCount; index++)
            {
                if (!TryReadString(
                        package.Array,
                        ref offset,
                        checksumOffset,
                        MaximumAssemblyNameUtf8Bytes,
                        out string assemblyName)
                    || string.IsNullOrWhiteSpace(assemblyName)
                    || (index > 0
                        && string.CompareOrdinal(
                            assemblyScope[index - 1],
                            assemblyName) >= 0))
                {
                    error = "Dynamic-key package assembly scope is invalid or unsorted.";
                    return false;
                }

                assemblyScope[index] = assemblyName;
            }

            if (!TryReadString(
                    package.Array,
                    ref offset,
                    checksumOffset,
                    KeyIdHexLength,
                    out string keyId)
                || keyId.Length != KeyIdHexLength
                || !IsLowerHex(keyId)
                || offset > checksumOffset - SecretKeyLength
                || offset + SecretKeyLength != checksumOffset)
            {
                error = "Dynamic-key package key fields are invalid.";
                return false;
            }

            int payloadOffset = offset;
            byte[] expectedChecksum = ComputeSha256(
                package.Array,
                package.Offset,
                checksumOffset - package.Offset);
            if (!FixedTimeEquals(
                    package.Array,
                    checksumOffset,
                    expectedChecksum,
                    ChecksumLength))
            {
                error = "Dynamic-key package checksum is invalid.";
                return false;
            }

            string derivedKeyId = ComputeKeyId(
                package.Array,
                payloadOffset,
                SecretKeyLength);
            if (!string.Equals(keyId, derivedKeyId, StringComparison.Ordinal))
            {
                error = "Dynamic-key package key ID does not match its key.";
                return false;
            }

            var expectedScope = NormalizeAssemblyScope(expectedAssemblyScope);
            if (!string.Equals(keyId, expectedKeyId, StringComparison.Ordinal)
                || !string.Equals(target, expectedTarget, StringComparison.Ordinal)
                || !string.Equals(
                    backend,
                    expectedScriptingBackend,
                    StringComparison.Ordinal)
                || !ScopeEquals(assemblyScope, expectedScope))
            {
                error = "Dynamic-key package identity does not match the expected target, backend, key ID, or assembly scope.";
                return false;
            }

            byte[] resolvedKey = new byte[SecretKeyLength];
            Buffer.BlockCopy(
                package.Array,
                payloadOffset,
                resolvedKey,
                0,
                SecretKeyLength);
            secretKey = resolvedKey;
            metadata = new ObfuzDynamicSecretKeyPackageMetadata(
                keyId,
                target,
                backend,
                assemblyScope);
            return true;
        }

        public static string ComputeKeyId(byte[] secretKey)
        {
            if (secretKey == null || secretKey.Length != SecretKeyLength)
            {
                throw new ArgumentException(
                    $"Dynamic secret key must contain exactly " +
                    $"{SecretKeyLength} bytes.",
                    nameof(secretKey));
            }

            return ComputeKeyId(secretKey, 0, secretKey.Length);
        }

        private static string ComputeKeyId(
            byte[] bytes,
            int offset,
            int count)
        {
            byte[] hash = ComputeSha256(bytes, offset, count);
            var builder = new StringBuilder(KeyIdHexLength);
            for (int index = 0; index < hash.Length; index++)
            {
                builder.Append(hash[index].ToString("x2"));
            }

            return builder.ToString();
        }

        private static byte[] ComputeSha256(
            byte[] bytes,
            int offset,
            int count)
        {
            using (IncrementalHash hash =
                   IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                hash.AppendData(bytes, offset, count);
                return hash.GetHashAndReset();
            }
        }

        private static int CalculateContentLength(
            string target,
            string backend,
            IReadOnlyList<string> assemblyScope,
            string keyId)
        {
            int length = Magic.Length + 2 + 2;
            length = checked(length + 2 + StrictUtf8.GetByteCount(target));
            length = checked(length + 2 + StrictUtf8.GetByteCount(backend));
            length = checked(length + 2);
            for (int index = 0; index < assemblyScope.Count; index++)
            {
                length = checked(
                    length
                    + 2
                    + StrictUtf8.GetByteCount(assemblyScope[index]));
            }

            length = checked(length + 2 + KeyIdHexLength);
            return checked(length + SecretKeyLength);
        }

        private static string ValidateIdentity(
            string value,
            string parameterName,
            string displayName)
        {
            string normalized = value?.Trim();
            if (string.IsNullOrEmpty(normalized))
            {
                throw new ArgumentException(
                    $"{displayName} is required.",
                    parameterName);
            }

            if (normalized.IndexOf('\0') >= 0)
            {
                throw new ArgumentException(
                    $"{displayName} contains a null character.",
                    parameterName);
            }

            int byteCount = StrictUtf8.GetByteCount(normalized);
            if (byteCount > MaximumIdentityUtf8Bytes)
            {
                throw new ArgumentException(
                    $"{displayName} exceeds {MaximumIdentityUtf8Bytes} UTF-8 bytes.",
                    parameterName);
            }

            return normalized;
        }

        private static string[] NormalizeAssemblyScope(
            IReadOnlyList<string> assemblyScope)
        {
            if (assemblyScope == null
                || assemblyScope.Count <= 0
                || assemblyScope.Count > MaximumAssemblyCount)
            {
                throw new ArgumentException(
                    $"Dynamic assembly scope must contain between 1 and " +
                    $"{MaximumAssemblyCount} entries.",
                    nameof(assemblyScope));
            }

            var normalized = new string[assemblyScope.Count];
            for (int index = 0; index < assemblyScope.Count; index++)
            {
                string value = ValidateIdentity(
                    assemblyScope[index],
                    nameof(assemblyScope),
                    "dynamic assembly name");
                if (StrictUtf8.GetByteCount(value)
                    > MaximumAssemblyNameUtf8Bytes)
                {
                    throw new ArgumentException(
                        $"Dynamic assembly name exceeds " +
                        $"{MaximumAssemblyNameUtf8Bytes} UTF-8 bytes.",
                        nameof(assemblyScope));
                }

                normalized[index] = value;
            }

            Array.Sort(normalized, StringComparer.Ordinal);
            for (int index = 1; index < normalized.Length; index++)
            {
                if (string.Equals(
                        normalized[index - 1],
                        normalized[index],
                        StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        $"Dynamic assembly scope contains duplicate " +
                        $"'{normalized[index]}'.",
                        nameof(assemblyScope));
                }
            }

            return normalized;
        }

        private static bool ScopeEquals(
            IReadOnlyList<string> first,
            IReadOnlyList<string> second)
        {
            if (first.Count != second.Count)
            {
                return false;
            }

            for (int index = 0; index < first.Count; index++)
            {
                if (!string.Equals(
                        first[index],
                        second[index],
                        StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static void WriteString(
            byte[] destination,
            ref int offset,
            string value)
        {
            int byteCount = StrictUtf8.GetByteCount(value);
            if (byteCount > ushort.MaxValue)
            {
                throw new InvalidOperationException(
                    "Dynamic-key package string exceeds its encoded limit.");
            }

            WriteUInt16(destination, ref offset, byteCount);
            StrictUtf8.GetBytes(
                value,
                0,
                value.Length,
                destination,
                offset);
            offset += byteCount;
        }

        private static void WriteUInt16(
            byte[] destination,
            ref int offset,
            int value)
        {
            destination[offset++] = (byte)value;
            destination[offset++] = (byte)(value >> 8);
        }

        private static bool TryReadUInt16(
            byte[] source,
            ref int offset,
            int end,
            out int value)
        {
            value = 0;
            if (offset < 0 || offset > end - 2)
            {
                return false;
            }

            value = source[offset] | (source[offset + 1] << 8);
            offset += 2;
            return true;
        }

        private static bool TryReadString(
            byte[] source,
            ref int offset,
            int end,
            int maximumBytes,
            out string value)
        {
            value = null;
            if (!TryReadUInt16(source, ref offset, end, out int byteCount)
                || byteCount <= 0
                || byteCount > maximumBytes
                || offset > end - byteCount)
            {
                return false;
            }

            try
            {
                value = StrictUtf8.GetString(source, offset, byteCount);
            }
            catch (DecoderFallbackException)
            {
                return false;
            }

            offset += byteCount;
            return true;
        }

        private static bool IsLowerHex(string value)
        {
            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                if ((character < '0' || character > '9')
                    && (character < 'a' || character > 'f'))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool FixedTimeEquals(
            byte[] actual,
            int actualOffset,
            byte[] expected,
            int count)
        {
            int difference = 0;
            for (int index = 0; index < count; index++)
            {
                difference |= actual[actualOffset + index] ^ expected[index];
            }

            return difference == 0;
        }
    }

    public sealed class ObfuzDynamicSecretKeyPackageMetadata
    {
        private readonly string[] assemblyScope;

        internal ObfuzDynamicSecretKeyPackageMetadata(
            string keyId,
            string target,
            string scriptingBackend,
            string[] assemblyScope)
        {
            KeyId = keyId;
            Target = target;
            ScriptingBackend = scriptingBackend;
            this.assemblyScope = assemblyScope
                ?? throw new ArgumentNullException(nameof(assemblyScope));
        }

        public string KeyId { get; }
        public string Target { get; }
        public string ScriptingBackend { get; }
        public IReadOnlyList<string> AssemblyScope => assemblyScope;
    }
}
