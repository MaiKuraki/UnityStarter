using System;
using System.Collections.Generic;
using System.Diagnostics;

using CycloneGames.DataTable;
using CycloneGames.GameplayTags.Core;
using CycloneGames.GameplayTags.Integrations.DataTable;
using NUnit.Framework;

namespace CycloneGames.GameplayTags.DataTable.Tests.Editor
{
    /// <summary>
    /// Verifies deterministic DataTable source builds, large-row resolution, and stable indices
    /// across a registry rebuild.
    /// </summary>
    public sealed class GameplayTagDataTableBuildDeterminismTests
    {
        [SetUp]
        public void SetUp()
        {
            GameplayTagManager.ResetForTests();
            GameplayTagRedirector.ClearAll();
            GameplayTagHost.Use(new GameplayTagDataTableTestPlatform());
        }

        [TearDown]
        public void TearDown()
        {
            GameplayTagManager.ResetForTests();
            GameplayTagRedirector.ClearAll();
            GameplayTagHost.ClearRegisteredProjectTagSources();
        }

        [Test]
        public void DataTableSource_TwoIndependentBuilds_ProduceIdenticalIndices()
        {
            const int rowCount = 512;
            DataTable<DataTableTagRow> table = BuildTable(rowCount);

            int[] firstBuild = BuildAndCaptureIndices(table, rowCount);

            // Fully reset, then rebuild from the same rows.
            GameplayTagManager.ResetForTests();
            GameplayTagRedirector.ClearAll();
            GameplayTagHost.ClearRegisteredProjectTagSources();
            GameplayTagHost.Use(new GameplayTagDataTableTestPlatform());

            int[] secondBuild = BuildAndCaptureIndices(table, rowCount);

            for (int i = 0; i < rowCount; i++)
            {
                Assert.That(secondBuild[i], Is.EqualTo(firstBuild[i]),
                    $"Index for row {i} diverged between two independent builds.");
            }

            System.Console.WriteLine($"[GameplayTags.DataTable] two independent builds of {rowCount} rows produced identical indices.");
        }

        [Test]
        public void DataTableSource_LargeRowSet_BuildsWithinBudgetAndKeepsStableIndices()
        {
            const int rowCount = 5000;
            DataTable<DataTableTagRow> table = BuildTable(rowCount);

            long before = GC.GetAllocatedBytesForCurrentThread();
            long startTimestamp = Stopwatch.GetTimestamp();
            RegisterTableSource(table);
            GameplayTagManager.InitializeIfNeeded();
            long buildTicks = Stopwatch.GetTimestamp() - startTimestamp;
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            double buildMs = buildTicks * 1000.0 / Stopwatch.Frequency;
            double perRowUs = buildMs * 1000.0 / rowCount;

            // The broad upper bound keeps this edit-mode test portable across CI machines.
            Assert.That(buildMs, Is.LessThan(10_000.0),
                $"Building {rowCount} rows must stay well within budget; measured {buildMs:F1}ms.");

            // Every row must resolve to a valid tag with the expected description.
            for (int i = 0; i < rowCount; i++)
            {
                Assert.That(GameplayTagManager.TryRequest(RowName(i), out GameplayTag tag), Is.True,
                    $"Row {i} failed to resolve.");
                Assert.That(tag.Description, Is.EqualTo(RowDescription(i)));
            }

            // Registry rebuilds must preserve DataTable tag indices.
            int indexBefore = GameplayTagManager.Request(RowName(rowCount / 2)).RuntimeIndex;
            GameplayTagManager.RegisterDynamicTags(new List<string> { RowName(0) }); // triggers a rebuild
            int indexAfter = GameplayTagManager.Request(RowName(rowCount / 2)).RuntimeIndex;
            Assert.That(indexAfter, Is.EqualTo(indexBefore),
                "Registry rebuild must preserve indices for DataTable-sourced tags.");

            System.Console.WriteLine(
                $"[GameplayTags.DataTable] rows={rowCount}: build={buildMs:F1}ms ({perRowUs:F1}us/row), " +
                $"buildAllocatedBytes={allocated}, TagCount={GameplayTagManager.TagCount}, rebuild stable=true");
        }

        private static DataTable<DataTableTagRow> BuildTable(int rowCount)
        {
            var rows = new DataTableTagRow[rowCount];
            for (int i = 0; i < rowCount; i++)
            {
                rows[i] = new DataTableTagRow(i, RowName(i), RowDescription(i), true);
            }
            return new DataTable<DataTableTagRow>(rows);
        }

        private static void RegisterTableSource(DataTable<DataTableTagRow> table)
        {
            GameplayTagHost.RegisterProjectTagSource(new GameplayTagDataTableSource<DataTableTagRow>(
                "GameplayTags.DataTable",
                table,
                static row => row.Name,
                static row => row.Description,
                static _ => GameplayTagFlags.None,
                static row => row.Enabled));
        }

        private static int[] BuildAndCaptureIndices(DataTable<DataTableTagRow> table, int rowCount)
        {
            RegisterTableSource(table);
            GameplayTagManager.InitializeIfNeeded();
            var indices = new int[rowCount];
            for (int i = 0; i < rowCount; i++)
            {
                Assert.That(GameplayTagManager.TryRequest(RowName(i), out GameplayTag tag), Is.True);
                indices[i] = tag.RuntimeIndex;
            }
            return indices;
        }

        private static string RowName(int i) => $"GameplayTags.DataTable.Tag{i:0000}";
        private static string RowDescription(int i) => $"DataTable row {i}";

        private sealed class DataTableTagRow : IDataRow
        {
            public DataTableTagRow(int id, string name, string description, bool enabled)
            {
                Id = id;
                Name = name;
                Description = description;
                Enabled = enabled;
            }

            public int Id { get; }
            public string Name { get; }
            public string Description { get; }
            public bool Enabled { get; }
        }
    }
}
