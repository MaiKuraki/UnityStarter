using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using Build.Pipeline.Integrations.Obfuz.Runtime;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Publishes one dynamic-key package file through the shared terminal build
    /// barrier. Only package hashes and non-secret identities are journaled.
    /// </summary>
    internal sealed class ObfuzDynamicKeyPackageTransaction
        : IBuildDeferredPublication
    {
        [Serializable]
        private sealed class Journal
        {
            public string documentType;
            public long sequence;
            public string transactionId;
            public string phase;
            public string projectRoot;
            public string targetRelativePath;
            public string targetPath;
            public string stagePath;
            public string backupPath;
            public bool initialExists;
            public long initialLength;
            public string initialSha256;
            public long packageLength;
            public string packageSha256;
            public string checksum;
        }

        internal const string PublicationId = "obfuz:dynamic-key-package";
        internal const string StateRelativePath =
            ".buildpipeline/transactions/obfuz-dynamic-key-package";

        private const string JournalDocumentType =
            "obfuz-dynamic-key-package-transaction";
        private const string LockFileName = "build.lock";
        private const string ActiveJournalFileName = "active.json";
        private const string JournalTemporaryFileName = "active.json.tmp";
        private const string PreparingPhase = "Preparing";
        private const string StagedPhase = "Staged";
        private const string PublishingPhase = "Publishing";
        private const string BackedUpPhase = "BackedUp";
        private const string PublishedPhase = "Published";
        private const string CommittedPhase = "Committed";
        private const int MaximumPackageBytes = 64 * 1024;
        private const int MaximumDeleteEntries = 16;
        private const long MaximumJournalBytes = 256L * 1024L;
        private const long MaximumJournalSequence = 16;

        private static readonly UTF8Encoding StrictUtf8 =
            new UTF8Encoding(false, true);

        private readonly string projectRoot;
        private readonly string stateRoot;
        private readonly string activeJournalPath;
        private readonly Journal journal;
        private readonly FileStream stateLock;
        private bool published;
        private bool completed;
        private bool preserveStateForRecovery;
        private bool disposed;

        private ObfuzDynamicKeyPackageTransaction(
            string projectRoot,
            string stateRoot,
            Journal journal,
            FileStream stateLock)
        {
            this.projectRoot = projectRoot;
            this.stateRoot = stateRoot;
            this.journal = journal;
            this.stateLock = stateLock;
            activeJournalPath =
                Path.Combine(stateRoot, ActiveJournalFileName);
        }

        public string Id => PublicationId;
        public string RecoveryStateRelativePath => StateRelativePath;

        internal static ObfuzDynamicKeyPackageTransaction Stage(
            string projectRoot,
            string targetRelativePath,
            byte[] packageBytes)
        {
            if (packageBytes == null
                || packageBytes.Length <= 0
                || packageBytes.Length > MaximumPackageBytes)
            {
                throw new ArgumentException(
                    $"Dynamic-key package must contain between 1 and " +
                    $"{MaximumPackageBytes} bytes.",
                    nameof(packageBytes));
            }

            string project = NormalizeProjectRoot(projectRoot);
            string normalizedRelativePath = ValidateTargetRelativePath(
                targetRelativePath);
            string targetPath = ResolveTargetPath(
                project,
                normalizedRelativePath);
            string state = PrepareStateRoot(project);
            FileStream stateLock = AcquireStateLock(state);
            try
            {
                EnsureNoPendingRecoveryUnderLock(state);
                EnsureNoDetachedState(state);
                string transactionId = Guid.NewGuid().ToString("N");
                bool initialExists = File.Exists(targetPath);
                var journal = new Journal
                {
                    documentType = JournalDocumentType,
                    transactionId = transactionId,
                    phase = PreparingPhase,
                    projectRoot = project,
                    targetRelativePath = normalizedRelativePath,
                    targetPath = targetPath,
                    stagePath = Path.Combine(
                        state,
                        "stage-" + transactionId + ".bin"),
                    backupPath = Path.Combine(
                        state,
                        "backup-" + transactionId + ".bin"),
                    initialExists = initialExists,
                    initialLength = initialExists
                        ? new FileInfo(targetPath).Length
                        : 0,
                    initialSha256 = initialExists
                        ? ComputeFileSha256(targetPath)
                        : string.Empty,
                    packageLength = packageBytes.Length,
                    packageSha256 = ComputeSha256(
                        packageBytes,
                        0,
                        packageBytes.Length),
                    checksum = string.Empty
                };
                ValidateJournalPaths(project, state, journal);
                string journalPath = Path.Combine(
                    state,
                    ActiveJournalFileName);
                PersistJournal(journal, journalPath, createNew: true);

                try
                {
                    WriteFileDurably(
                        journal.stagePath,
                        packageBytes,
                        createNew: true);
                    RequireFileIdentity(
                        journal.stagePath,
                        journal.packageLength,
                        journal.packageSha256,
                        "staged dynamic-key package");
                    journal.phase = StagedPhase;
                    PersistJournal(journal, journalPath, createNew: false);
                }
                catch (Exception stageFailure)
                {
                    Exception failure = stageFailure;
                    try
                    {
                        Rollback(journal, journalPath, state);
                    }
                    catch (Exception rollbackFailure)
                    {
                        failure = new AggregateException(
                            "Dynamic-key package staging failed and durable " +
                            "cleanup did not complete.",
                            stageFailure,
                            rollbackFailure);
                    }

                    ExceptionDispatchInfo.Capture(failure).Throw();
                }

                return new ObfuzDynamicKeyPackageTransaction(
                    project,
                    state,
                    journal,
                    stateLock);
            }
            catch
            {
                stateLock.Dispose();
                throw;
            }
        }

        internal static bool RecoverPending(string projectRoot)
        {
            string project = NormalizeProjectRoot(projectRoot);
            string state = GetStateRoot(project);
            EnsureStateRootIsSafe(project, state);
            if (!Directory.Exists(state))
            {
                return false;
            }

            using (FileStream stateLock = AcquireStateLock(state))
            {
                string journalPath = Path.Combine(
                    state,
                    ActiveJournalFileName);
                string temporaryPath = Path.Combine(
                    state,
                    JournalTemporaryFileName);
                DeleteFileIfPresent(temporaryPath);
                if (!File.Exists(journalPath))
                {
                    EnsureNoDetachedState(state);
                    return false;
                }

                Journal journal = ReadJournal(project, state, journalPath);
                BuildPublicationDecision decision =
                    BuildPublicationBarrier.GetDecision(
                        project,
                        PublicationId,
                        StateRelativePath);
                if (decision == BuildPublicationDecision.Commit)
                {
                    CompleteCommittedRecovery(journal, journalPath, state);
                }
                else
                {
                    Rollback(journal, journalPath, state);
                }

                EnsureNoDetachedState(state);
                return true;
            }
        }

        internal void CommitForTesting()
        {
            Publish();
            CompleteCore(requireTerminalDecision: false);
        }

        internal static string GetActiveJournalPathForTesting(
            string projectRoot)
        {
            return Path.Combine(
                GetStateRoot(NormalizeProjectRoot(projectRoot)),
                ActiveJournalFileName);
        }

        public void Publish()
        {
            ThrowIfUnavailable();
            if (published || completed || journal.phase != StagedPhase)
            {
                throw new InvalidOperationException(
                    "Dynamic-key package has already entered terminal publication.");
            }

            try
            {
                RequireFileIdentity(
                    journal.stagePath,
                    journal.packageLength,
                    journal.packageSha256,
                    "staged dynamic-key package");
                RequireTargetInitialIdentity(journal);
                journal.phase = PublishingPhase;
                PersistJournal(
                    journal,
                    activeJournalPath,
                    createNew: false);

                string parent = Path.GetDirectoryName(journal.targetPath);
                if (string.IsNullOrEmpty(parent))
                {
                    throw new InvalidOperationException(
                        "Dynamic-key package target requires a parent directory.");
                }

                Directory.CreateDirectory(parent);
                EnsureNoReparsePoints(projectRoot, journal.targetPath);
                if (File.Exists(journal.targetPath))
                {
                    if (File.Exists(journal.backupPath)
                        || Directory.Exists(journal.backupPath))
                    {
                        throw new IOException(
                            "Dynamic-key package backup already exists.");
                    }

                    File.Move(journal.targetPath, journal.backupPath);
                    journal.phase = BackedUpPhase;
                    PersistJournal(
                        journal,
                        activeJournalPath,
                        createNew: false);
                }

                if (File.Exists(journal.targetPath)
                    || Directory.Exists(journal.targetPath))
                {
                    throw new IOException(
                        "Dynamic-key package destination is occupied before installation.");
                }

                File.Move(journal.stagePath, journal.targetPath);
                RequireFileIdentity(
                    journal.targetPath,
                    journal.packageLength,
                    journal.packageSha256,
                    "published dynamic-key package");
                journal.phase = PublishedPhase;
                PersistJournal(
                    journal,
                    activeJournalPath,
                    createNew: false);
                published = true;
            }
            catch (Exception publishFailure)
            {
                try
                {
                    Rollback(
                        journal,
                        activeJournalPath,
                        stateRoot);
                    completed = true;
                }
                catch (Exception rollbackFailure)
                {
                    preserveStateForRecovery = true;
                    throw new AggregateException(
                        "Dynamic-key package publication failed and durable " +
                        "rollback did not complete.",
                        publishFailure,
                        rollbackFailure);
                }

                ExceptionDispatchInfo.Capture(publishFailure).Throw();
            }
        }

        public void Complete()
        {
            CompleteCore(requireTerminalDecision: true);
        }

        private void CompleteCore(bool requireTerminalDecision)
        {
            ThrowIfUnavailable();
            if (!published || completed || journal.phase != PublishedPhase)
            {
                throw new InvalidOperationException(
                    "Dynamic-key package must be published before terminal completion.");
            }

            if (requireTerminalDecision
                && BuildPublicationBarrier.GetDecision(
                    projectRoot,
                    PublicationId,
                    StateRelativePath)
                != BuildPublicationDecision.Commit)
            {
                throw new InvalidOperationException(
                    "Dynamic-key package cannot complete without the shared " +
                    "terminal commit decision.");
            }

            try
            {
                RequireFileIdentity(
                    journal.targetPath,
                    journal.packageLength,
                    journal.packageSha256,
                    "committed dynamic-key package");
                journal.phase = CommittedPhase;
                PersistJournal(
                    journal,
                    activeJournalPath,
                    createNew: false);
                CleanupCommitted(
                    journal,
                    activeJournalPath,
                    stateRoot);
                completed = true;
            }
            catch (Exception exception)
            {
                preserveStateForRecovery = true;
                throw new IOException(
                    "Dynamic-key package was selected by the terminal commit " +
                    "decision, but durable cleanup did not complete.",
                    exception);
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            Exception failure = null;
            try
            {
                if (!completed && !preserveStateForRecovery)
                {
                    BuildPublicationDecision decision = published
                        ? BuildPublicationBarrier.GetDecision(
                            projectRoot,
                            PublicationId,
                            StateRelativePath)
                        : BuildPublicationDecision.None;
                    if (decision == BuildPublicationDecision.Commit)
                    {
                        preserveStateForRecovery = true;
                    }
                    else
                    {
                        Rollback(
                            journal,
                            activeJournalPath,
                            stateRoot);
                        completed = true;
                    }
                }
            }
            catch (Exception exception)
            {
                preserveStateForRecovery = true;
                failure = exception;
            }
            finally
            {
                disposed = true;
                stateLock.Dispose();
            }

            if (failure != null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        private static void CompleteCommittedRecovery(
            Journal journal,
            string journalPath,
            string stateRoot)
        {
            if (!string.Equals(
                    journal.phase,
                    PublishedPhase,
                    StringComparison.Ordinal)
                && !string.Equals(
                    journal.phase,
                    CommittedPhase,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "Dynamic-key package has a commit decision before its " +
                    "package reached the published state.");
            }

            RequireFileIdentity(
                journal.targetPath,
                journal.packageLength,
                journal.packageSha256,
                "recovered committed dynamic-key package");
            if (!string.Equals(
                    journal.phase,
                    CommittedPhase,
                    StringComparison.Ordinal))
            {
                journal.phase = CommittedPhase;
                PersistJournal(
                    journal,
                    journalPath,
                    createNew: false);
            }

            CleanupCommitted(journal, journalPath, stateRoot);
        }

        private static void Rollback(
            Journal journal,
            string journalPath,
            string stateRoot)
        {
            if (File.Exists(journal.targetPath))
            {
                long length = new FileInfo(journal.targetPath).Length;
                string sha256 = ComputeFileSha256(journal.targetPath);
                bool targetIsPublishedPackage =
                    length == journal.packageLength
                    && string.Equals(
                        sha256,
                        journal.packageSha256,
                        StringComparison.Ordinal);
                bool targetIsInitial =
                    journal.initialExists
                    && length == journal.initialLength
                    && string.Equals(
                        sha256,
                        journal.initialSha256,
                        StringComparison.Ordinal);
                if (targetIsInitial)
                {
                    if (File.Exists(journal.backupPath))
                    {
                        File.Delete(journal.backupPath);
                    }
                }
                else if (targetIsPublishedPackage)
                {
                    File.Delete(journal.targetPath);
                }
                else if (!targetIsInitial)
                {
                    throw new InvalidOperationException(
                        "Dynamic-key package rollback found an untracked target file.");
                }
            }

            if (File.Exists(journal.backupPath))
            {
                if (!journal.initialExists)
                {
                    File.Delete(journal.backupPath);
                }
                else
                {
                    if (File.Exists(journal.targetPath))
                    {
                        throw new InvalidOperationException(
                            "Dynamic-key package rollback cannot restore a " +
                            "backup over an occupied target.");
                    }

                    File.Move(journal.backupPath, journal.targetPath);
                    RequireFileIdentity(
                        journal.targetPath,
                        journal.initialLength,
                        journal.initialSha256,
                        "restored dynamic-key package");
                }
            }
            else if (journal.initialExists
                     && !File.Exists(journal.targetPath))
            {
                if (File.Exists(journal.stagePath)
                    && new FileInfo(journal.stagePath).Length
                    == journal.initialLength
                    && string.Equals(
                        ComputeFileSha256(journal.stagePath),
                        journal.initialSha256,
                        StringComparison.Ordinal))
                {
                    File.Move(journal.stagePath, journal.targetPath);
                    RequireFileIdentity(
                        journal.targetPath,
                        journal.initialLength,
                        journal.initialSha256,
                        "recovered original dynamic-key package");
                }
                else
                {
                    throw new InvalidOperationException(
                        "Dynamic-key package rollback lost the original target file.");
                }
            }

            DeleteFileIfPresent(journal.stagePath);
            DeleteFileIfPresent(
                Path.Combine(stateRoot, JournalTemporaryFileName));
            DeleteFileIfPresent(journalPath);
            EnsureNoDetachedState(stateRoot);
        }

        private static void CleanupCommitted(
            Journal journal,
            string journalPath,
            string stateRoot)
        {
            DeleteFileIfPresent(journal.stagePath);
            DeleteFileIfPresent(journal.backupPath);
            DeleteFileIfPresent(
                Path.Combine(stateRoot, JournalTemporaryFileName));
            DeleteFileIfPresent(journalPath);
            EnsureNoDetachedState(stateRoot);
        }

        private static void RequireTargetInitialIdentity(Journal journal)
        {
            if (File.Exists(journal.targetPath))
            {
                if (!journal.initialExists)
                {
                    throw new InvalidOperationException(
                        "Dynamic-key package target appeared after staging.");
                }

                RequireFileIdentity(
                    journal.targetPath,
                    journal.initialLength,
                    journal.initialSha256,
                    "original dynamic-key package");
                return;
            }

            if (journal.initialExists)
            {
                throw new InvalidOperationException(
                    "Dynamic-key package target disappeared after staging.");
            }
        }

        private static Journal ReadJournal(
            string projectRoot,
            string stateRoot,
            string journalPath)
        {
            var info = new FileInfo(journalPath);
            if (info.Length <= 0 || info.Length > MaximumJournalBytes)
            {
                throw new InvalidDataException(
                    $"Dynamic-key package journal exceeds its " +
                    $"{MaximumJournalBytes}-byte budget.");
            }

            Journal journal;
            try
            {
                string json = File.ReadAllText(journalPath, StrictUtf8);
                BuildJsonDocumentContract.Validate<Journal>(
                    json,
                    JournalDocumentType,
                    "Dynamic-key package transaction journal");
                journal = JsonUtility.FromJson<Journal>(json);
            }
            catch (Exception exception)
            {
                throw new InvalidDataException(
                    "Dynamic-key package journal is invalid JSON.",
                    exception);
            }

            if (journal == null
                || !string.Equals(
                    journal.documentType,
                    JournalDocumentType,
                    StringComparison.Ordinal)
                || journal.sequence <= 0
                || journal.sequence > MaximumJournalSequence
                || string.IsNullOrWhiteSpace(journal.transactionId)
                || !IsKnownPhase(journal.phase))
            {
                throw new InvalidDataException(
                    "Dynamic-key package journal identity or phase is invalid.");
            }

            string checksum = RequireSha256(
                journal.checksum,
                "dynamic-key package journal checksum");
            if (!string.Equals(
                    checksum,
                    ComputeJournalChecksum(journal),
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "Dynamic-key package journal checksum does not match its content.");
            }

            ValidateJournalPaths(projectRoot, stateRoot, journal);
            return journal;
        }

        private static void PersistJournal(
            Journal journal,
            string journalPath,
            bool createNew)
        {
            if (journal.sequence >= MaximumJournalSequence)
            {
                throw new InvalidOperationException(
                    "Dynamic-key package journal exceeded its durable update budget.");
            }

            journal.sequence = checked(journal.sequence + 1);
            journal.checksum = ComputeJournalChecksum(journal);
            byte[] bytes = StrictUtf8.GetBytes(
                JsonUtility.ToJson(journal, true));
            if (bytes.Length <= 0 || bytes.Length > MaximumJournalBytes)
            {
                throw new InvalidOperationException(
                    "Dynamic-key package journal exceeds its byte budget.");
            }

            string temporaryPath = Path.Combine(
                Path.GetDirectoryName(journalPath),
                JournalTemporaryFileName);
            DeleteFileIfPresent(temporaryPath);
            WriteFileDurably(temporaryPath, bytes, createNew: true);
            if (createNew)
            {
                if (File.Exists(journalPath))
                {
                    throw new IOException(
                        "Dynamic-key package journal already exists.");
                }

                File.Move(temporaryPath, journalPath);
            }
            else
            {
                if (!File.Exists(journalPath))
                {
                    throw new FileNotFoundException(
                        "Dynamic-key package journal disappeared before an update.",
                        journalPath);
                }

                DurableFileReplacement.Replace(
                    temporaryPath,
                    journalPath,
                    "the dynamic-key package journal");
            }
        }

        private static string ComputeJournalChecksum(Journal journal)
        {
            string original = journal.checksum;
            try
            {
                journal.checksum = string.Empty;
                byte[] json = StrictUtf8.GetBytes(
                    JsonUtility.ToJson(journal, false));
                return ComputeSha256(
                    json,
                    0,
                    json.Length);
            }
            finally
            {
                journal.checksum = original;
            }
        }

        private static void ValidateJournalPaths(
            string projectRoot,
            string stateRoot,
            Journal journal)
        {
            string project = NormalizeProjectRoot(projectRoot);
            string expectedState = GetStateRoot(project);
            if (!PathsEqual(stateRoot, expectedState)
                || !PathsEqual(journal.projectRoot, project)
                || !PathsEqual(
                    journal.targetPath,
                    ResolveTargetPath(
                        project,
                        ValidateTargetRelativePath(
                            journal.targetRelativePath))))
            {
                throw new InvalidDataException(
                    "Dynamic-key package journal contains an unexpected path.");
            }

            string expectedStage = Path.Combine(
                stateRoot,
                "stage-" + journal.transactionId + ".bin");
            string expectedBackup = Path.Combine(
                stateRoot,
                "backup-" + journal.transactionId + ".bin");
            if (!PathsEqual(journal.stagePath, expectedStage)
                || !PathsEqual(journal.backupPath, expectedBackup)
                || journal.packageLength <= 0
                || journal.packageLength > MaximumPackageBytes)
            {
                throw new InvalidDataException(
                    "Dynamic-key package journal scratch paths or size are invalid.");
            }

            RequireSha256(
                journal.packageSha256,
                "dynamic-key package journal package hash");
            if (journal.initialExists)
            {
                if (journal.initialLength <= 0)
                {
                    throw new InvalidDataException(
                        "Dynamic-key package journal has an invalid original file length.");
                }

                RequireSha256(
                    journal.initialSha256,
                    "dynamic-key package journal original hash");
            }
            else if (journal.initialLength != 0
                     || !string.IsNullOrEmpty(journal.initialSha256))
            {
                throw new InvalidDataException(
                    "Dynamic-key package journal has inconsistent original-file evidence.");
            }
        }

        private static string ValidateTargetRelativePath(
            string targetRelativePath)
        {
            string normalized = targetRelativePath?
                .Trim()
                .Replace('\\', '/');
            if (string.IsNullOrEmpty(normalized)
                || !normalized.EndsWith(
                    ".bin",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    "Dynamic-key package target must be a project-relative .bin path.",
                    nameof(targetRelativePath));
            }

            BuildPathPolicy.ValidatePortableProjectRelativePath(
                normalized,
                "Obfuz dynamic-key package target");
            string firstSegment = normalized.Split('/')[0];
            if (string.Equals(firstSegment, "Assets", StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    firstSegment,
                    "ProjectSettings",
                    StringComparison.OrdinalIgnoreCase)
                || string.Equals(firstSegment, "Packages", StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    firstSegment,
                    ".buildpipeline",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    "Dynamic-key package target must remain outside Unity-owned " +
                    "asset, package, settings, and transaction directories.",
                    nameof(targetRelativePath));
            }

            return normalized;
        }

        private static string ResolveTargetPath(
            string projectRoot,
            string targetRelativePath)
        {
            string project = NormalizeProjectRoot(projectRoot);
            string target = Path.GetFullPath(Path.Combine(
                project,
                targetRelativePath.Replace(
                    '/',
                    Path.DirectorySeparatorChar)));
            if (!IsStrictDescendant(project, target))
            {
                throw new InvalidOperationException(
                    "Dynamic-key package target escaped the project root.");
            }

            EnsureNoReparsePoints(project, target);
            return BuildPathPolicy.EnsureWin32MaxPathBudget(
                target,
                "Obfuz dynamic-key package target");
        }

        private static string PrepareStateRoot(string projectRoot)
        {
            string stateRoot = GetStateRoot(projectRoot);
            EnsureStateRootIsSafe(projectRoot, stateRoot);
            Directory.CreateDirectory(stateRoot);
            EnsureStateRootIsSafe(projectRoot, stateRoot);
            return stateRoot;
        }

        private static string GetStateRoot(string projectRoot)
        {
            return Path.GetFullPath(Path.Combine(
                projectRoot,
                StateRelativePath.Replace(
                    '/',
                    Path.DirectorySeparatorChar)));
        }

        private static void EnsureStateRootIsSafe(
            string projectRoot,
            string stateRoot)
        {
            string expected = GetStateRoot(projectRoot);
            if (!PathsEqual(expected, stateRoot)
                || !IsStrictDescendant(projectRoot, stateRoot)
                || File.Exists(stateRoot))
            {
                throw new InvalidOperationException(
                    "Dynamic-key package state root is unsafe.");
            }

            EnsureNoReparsePoints(projectRoot, stateRoot);
        }

        private static void EnsureNoPendingRecoveryUnderLock(string stateRoot)
        {
            if (File.Exists(Path.Combine(
                    stateRoot,
                    ActiveJournalFileName)))
            {
                throw new InvalidOperationException(
                    "A dynamic-key package transaction requires explicit " +
                    "workspace recovery before another publication.");
            }

            DeleteFileIfPresent(Path.Combine(
                stateRoot,
                JournalTemporaryFileName));
        }

        private static void EnsureNoDetachedState(string stateRoot)
        {
            string[] entries = Directory.GetFileSystemEntries(
                stateRoot,
                "*",
                SearchOption.TopDirectoryOnly);
            if (entries.Length > MaximumDeleteEntries)
            {
                throw new InvalidDataException(
                    "Dynamic-key package state exceeds its entry budget.");
            }

            for (int index = 0; index < entries.Length; index++)
            {
                string name = Path.GetFileName(entries[index]);
                if (string.Equals(
                        name,
                        LockFileName,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                throw new InvalidDataException(
                    $"Dynamic-key package state contains detached evidence: " +
                    $"'{entries[index]}'.");
            }
        }

        private static FileStream AcquireStateLock(string stateRoot)
        {
            return new FileStream(
                Path.Combine(stateRoot, LockFileName),
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None,
                4096,
                FileOptions.WriteThrough);
        }

        private static void WriteFileDurably(
            string path,
            byte[] bytes,
            bool createNew)
        {
            using (var stream = new FileStream(
                       path,
                       createNew ? FileMode.CreateNew : FileMode.Create,
                       FileAccess.Write,
                       FileShare.None,
                       4096,
                       FileOptions.WriteThrough))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
        }

        private static void RequireFileIdentity(
            string path,
            long expectedLength,
            string expectedSha256,
            string displayName)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException(
                    $"{displayName} was not found.",
                    path);
            }

            var info = new FileInfo(path);
            string actualSha256 = ComputeFileSha256(path);
            if (info.Length != expectedLength
                || !string.Equals(
                    actualSha256,
                    expectedSha256,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"{displayName} identity changed.");
            }
        }

        private static string ComputeFileSha256(string path)
        {
            using (var stream = new FileStream(
                       path,
                       FileMode.Open,
                       FileAccess.Read,
                       FileShare.Read,
                       16 * 1024,
                       FileOptions.SequentialScan))
            using (IncrementalHash hash =
                   IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                byte[] buffer = new byte[16 * 1024];
                int count;
                while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    hash.AppendData(buffer, 0, count);
                }

                return ToHex(hash.GetHashAndReset());
            }
        }

        private static string ComputeSha256(
            byte[] bytes,
            int offset,
            int count)
        {
            using (IncrementalHash hash =
                   IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                hash.AppendData(bytes, offset, count);
                return ToHex(hash.GetHashAndReset());
            }
        }

        private static string RequireSha256(string value, string displayName)
        {
            if (value == null
                || value.Length != 64
                || !IsLowerHex(value))
            {
                throw new InvalidDataException(
                    $"{displayName} must be a lowercase SHA-256 value.");
            }

            return value;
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

        private static string ToHex(byte[] bytes)
        {
            var builder = new StringBuilder(bytes.Length * 2);
            for (int index = 0; index < bytes.Length; index++)
            {
                builder.Append(bytes[index].ToString(
                    "x2",
                    CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }

        private static void DeleteFileIfPresent(string path)
        {
            if (!File.Exists(path))
            {
                return;
            }

            FileAttributes attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException(
                    "Dynamic-key package cleanup refuses a reparse-point file.");
            }

            File.Delete(path);
        }

        private static void EnsureNoReparsePoints(
            string projectRoot,
            string candidate)
        {
            string project = NormalizeProjectRoot(projectRoot);
            string path = Path.GetFullPath(candidate);
            if (!IsStrictDescendant(project, path)
                && !PathsEqual(project, path))
            {
                throw new InvalidOperationException(
                    "Dynamic-key package path escaped the project root.");
            }

            string current = path;
            while (!string.IsNullOrEmpty(current)
                   && !PathsEqual(current, project))
            {
                if (File.Exists(current) || Directory.Exists(current))
                {
                    FileAttributes attributes =
                        File.GetAttributes(current);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        throw new InvalidOperationException(
                            "Dynamic-key package paths cannot traverse " +
                            "symbolic links or reparse points.");
                    }
                }

                current = Path.GetDirectoryName(current);
            }
        }

        private static bool IsStrictDescendant(
            string root,
            string candidate)
        {
            string prefix = NormalizeDirectoryPath(root)
                + Path.DirectorySeparatorChar;
            return NormalizeDirectoryPath(candidate)
                .StartsWith(prefix, PathComparison);
        }

        private static bool PathsEqual(string first, string second)
        {
            return string.Equals(
                NormalizeDirectoryPath(first),
                NormalizeDirectoryPath(second),
                PathComparison);
        }

        private static string NormalizeProjectRoot(string projectRoot)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                throw new ArgumentException(
                    "Unity project root is required.",
                    nameof(projectRoot));
            }

            string project = NormalizeDirectoryPath(projectRoot);
            if (!Directory.Exists(project))
            {
                throw new DirectoryNotFoundException(
                    $"Unity project root was not found: '{project}'.");
            }

            EnsureNoReparsePointsAtRootChain(project);
            return project;
        }

        private static void EnsureNoReparsePointsAtRootChain(string project)
        {
            string current = project;
            while (!string.IsNullOrEmpty(current))
            {
                if (Directory.Exists(current))
                {
                    FileAttributes attributes =
                        File.GetAttributes(current);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        throw new InvalidOperationException(
                            $"Project root path contains a reparse point: " +
                            $"'{current}'.");
                    }
                }

                current = Path.GetDirectoryName(current);
            }
        }

        private static string NormalizeDirectoryPath(string path)
        {
            return Path.GetFullPath(path).TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);
        }

        private static bool IsKnownPhase(string phase)
        {
            return phase == PreparingPhase
                || phase == StagedPhase
                || phase == PublishingPhase
                || phase == BackedUpPhase
                || phase == PublishedPhase
                || phase == CommittedPhase;
        }

        private void ThrowIfUnavailable()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(
                    nameof(ObfuzDynamicKeyPackageTransaction));
            }
        }

        private static StringComparison PathComparison =>
            Path.DirectorySeparatorChar == '\\'
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
    }

    [BuildRecoveryRegistration(ParticipantId, 95)]
    public sealed class ObfuzDynamicKeyPackageRecoveryParticipant
        : IBuildRecoveryParticipant
    {
        internal const string ParticipantId = "ObfuzDynamicKeyPackage";
        private static readonly string[] StatePaths =
        {
            ObfuzDynamicKeyPackageTransaction.StateRelativePath
        };

        public string Id => ParticipantId;
        public int Priority => 95;
        public IReadOnlyList<string> StateDirectoryRelativePaths =>
            StatePaths;

        public void Recover(string projectRoot)
        {
            ObfuzDynamicKeyPackageTransaction.RecoverPending(projectRoot);
        }
    }
}
