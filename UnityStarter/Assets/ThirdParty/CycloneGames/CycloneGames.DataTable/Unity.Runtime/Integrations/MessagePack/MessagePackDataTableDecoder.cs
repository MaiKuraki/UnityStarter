using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using MessagePack;

namespace CycloneGames.DataTable.Unity.Integrations.MessagePack
{
    /// <summary>
    /// Decodes bounded MessagePack row arrays into catalog candidates. Loading, catalog publication,
    /// resolver selection, and the trust policy remain explicit caller responsibilities.
    /// </summary>
    public static class MessagePackDataTableDecoder
    {
        private static readonly DataTableDiagnosticChannel Diagnostics =
            DataTableMessagePackDiagnostics.Channel;

        /// <summary>
        /// Deserializes a MessagePack array payload without publishing it to a store.
        /// Pass a shared AOT-safe wire profile. The profile owns resolver, security, and
        /// single-value boundary policy.
        /// </summary>
        public static DataTable<TRow> Build<TRow>(
            ReadOnlyMemory<byte> bytes,
            MessagePackDataTableProfile profile,
            DataTableLoadLimits limits,
            CancellationToken cancellationToken = default)
            where TRow : IDataRow
        {
            TRow[] rows = DeserializeArray<TRow>(
                bytes,
                profile,
                limits,
                cancellationToken);
            return BuildRows(
                rows,
                new DataTableBuildContext(limits, cancellationToken));
        }

        /// <summary>
        /// Deserializes rows that cannot or should not implement a framework interface. The key
        /// selector runs once per row while the immutable lookup index is built.
        /// </summary>
        public static DataTable<TKey, TRow> Build<TKey, TRow>(
            ReadOnlyMemory<byte> bytes,
            Func<TRow, TKey> keySelector,
            MessagePackDataTableProfile profile,
            DataTableLoadLimits limits,
            IEqualityComparer<TKey> comparer = null,
            CancellationToken cancellationToken = default)
        {
            ValidateKeySelector(keySelector);
            TRow[] rows = DeserializeArray<TRow>(bytes, profile, limits, cancellationToken);
            return BuildRows(
                rows,
                keySelector,
                new DataTableBuildContext(limits, cancellationToken),
                comparer);
        }

        /// <summary>
        /// Wraps an already materialized, caller-transferred row array as a table candidate.
        /// The array must not be mutated after this call.
        /// </summary>
        public static DataTable<TRow> BuildRows<TRow>(
            TRow[] ownedRows,
            DataTableLoadLimits limits)
            where TRow : IDataRow
        {
            return BuildRows(ownedRows, new DataTableBuildContext(limits));
        }

        public static DataTable<TRow> BuildRows<TRow>(
            TRow[] ownedRows,
            DataTableBuildContext context)
            where TRow : IDataRow
        {
            ValidateOwnedRows(ownedRows, context);
            if (ownedRows.Length == 0)
            {
                Diagnostics.TryWrite(
                    DataTableDiagnosticLevel.Warning,
                    $"Decoded DataTable<{typeof(TRow).Name}> is empty.");
            }

            DataTable<TRow> table = DataTable<TRow>.FromOwnedArray(ownedRows, context);
            Diagnostics.TryWrite(
                DataTableDiagnosticLevel.Info,
                $"Built DataTable<{typeof(TRow).Name}> candidate ({table.Count} rows).");
            return table;
        }

        /// <summary>
        /// Wraps arbitrary generated rows, including value-type rows, using an explicit stable key.
        /// </summary>
        public static DataTable<TKey, TRow> BuildRows<TKey, TRow>(
            TRow[] ownedRows,
            Func<TRow, TKey> keySelector,
            DataTableLoadLimits limits,
            IEqualityComparer<TKey> comparer = null)
        {
            return BuildRows(
                ownedRows,
                keySelector,
                new DataTableBuildContext(limits),
                comparer);
        }

        public static DataTable<TKey, TRow> BuildRows<TKey, TRow>(
            TRow[] ownedRows,
            Func<TRow, TKey> keySelector,
            DataTableBuildContext context,
            IEqualityComparer<TKey> comparer = null)
        {
            ValidateKeySelector(keySelector);
            ValidateOwnedRows(ownedRows, context);

            if (ownedRows.Length == 0)
            {
                Diagnostics.TryWrite(
                    DataTableDiagnosticLevel.Warning,
                    $"Decoded DataTable<{typeof(TRow).Name}> is empty.");
            }

            DataTable<TKey, TRow> table = DataTable<TKey, TRow>.FromOwnedArray(
                ownedRows,
                keySelector,
                context,
                comparer);
            Diagnostics.TryWrite(
                DataTableDiagnosticLevel.Info,
                $"Built DataTable<{typeof(TKey).Name}, {typeof(TRow).Name}> candidate ({table.Count} rows).");
            return table;
        }

        private static void ValidateArguments<TRow>(
            ReadOnlyMemory<byte> bytes,
            MessagePackDataTableProfile profile,
            DataTableLoadLimits limits)
        {
            if (bytes.IsEmpty)
            {
                throw new ArgumentException(
                    $"Bytes for DataTable<{typeof(TRow).Name}> are empty.",
                    nameof(bytes));
            }

            if (profile == null)
            {
                throw new ArgumentNullException(
                    nameof(profile),
                    "A MessagePack wire profile with an AOT-safe formatter chain is required.");
            }

            limits.EnsureValid(nameof(limits));
            if (profile.MaxBufferedMessageSize > limits.MaxBytesPerTable)
            {
                throw new ArgumentException(
                    "The MessagePack wire profile buffer limit cannot exceed the DataTable per-table byte limit.",
                    nameof(profile));
            }

            limits.ValidatePayloadLength(typeof(TRow).FullName, bytes.Length);
            limits.ValidateTotalBytes(bytes.Length);
        }

        private static TRow[] DeserializeArray<TRow>(
            ReadOnlyMemory<byte> bytes,
            MessagePackDataTableProfile profile,
            DataTableLoadLimits limits,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ValidateArguments<TRow>(bytes, profile, limits);
            ValidateArrayHeader(bytes, limits.MaxRowsPerTable);

            try
            {
                return profile.Deserialize<TRow[]>(bytes, cancellationToken) ?? Array.Empty<TRow>();
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (InvalidDataException)
            {
                throw;
            }
            catch (Exception exception) when (IsRecoverableException(exception))
            {
                throw new InvalidDataException(
                    $"Failed to deserialize MessagePack data for {typeof(TRow).Name}. " +
                    "The payload must be a TRow[] and options must include an AOT-safe project resolver.",
                    exception);
            }
        }

        private static void ValidateOwnedRows<TRow>(
            TRow[] ownedRows,
            DataTableBuildContext context)
        {
            if (ownedRows == null)
            {
                throw new ArgumentNullException(nameof(ownedRows));
            }

            context.EnsureValid(nameof(context));
            context.Limits.ValidateRowCount(typeof(TRow).FullName, ownedRows.Length);
            context.ThrowIfCancellationRequested(0);
        }

        private static void ValidateKeySelector<TKey, TRow>(Func<TRow, TKey> keySelector)
        {
            if (keySelector == null)
            {
                throw new ArgumentNullException(nameof(keySelector));
            }
        }

        private static void ValidateArrayHeader(
            ReadOnlyMemory<byte> bytes,
            int maxRowCount)
        {
            try
            {
                var reader = new MessagePackReader(bytes);
                int rowCount = reader.ReadArrayHeader();
                if (rowCount > maxRowCount)
                {
                    throw new InvalidDataException(
                        $"MessagePack payload declares {rowCount} rows; the configured limit is {maxRowCount}.");
                }
            }
            catch (InvalidDataException)
            {
                throw;
            }
            catch (Exception exception) when (IsRecoverableException(exception))
            {
                throw new InvalidDataException(
                    "MessagePack DataTable payload must start with a bounded array header.",
                    exception);
            }
        }

        private static bool IsRecoverableException(Exception exception)
        {
            return exception is not OutOfMemoryException &&
                   exception is not StackOverflowException &&
                   exception is not AccessViolationException &&
                   exception is not ThreadAbortException;
        }
    }
}
