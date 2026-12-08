using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Xml;

namespace Build.VersionControl.Editor
{
    internal sealed class VersionControlProviderSubversion :
        IVersionControlProvider,
        IVersionControlWorkspaceProvider
    {
        private const string SubversionExecutable = "svn";
        private const int ProcessTimeoutMilliseconds = 10000;
        private const int MaximumProcessOutputCharacters = 64 * 1024;

        private readonly string projectRoot;
        private readonly IVersionControlCommandRunner commandRunner;

        public VersionControlProviderSubversion(string projectRoot)
            : this(projectRoot, new VersionControlCommandRunner())
        {
        }

        internal VersionControlProviderSubversion(
            string projectRoot,
            IVersionControlCommandRunner commandRunner)
        {
            string normalizedRoot = Path.GetFullPath(
                projectRoot ?? throw new ArgumentNullException(nameof(projectRoot)));
            this.projectRoot = FindSubversionRoot(normalizedRoot)
                ?? throw new InvalidOperationException(
                    $"No Subversion working copy was found for '{normalizedRoot}'.");
            this.commandRunner = commandRunner
                ?? throw new ArgumentNullException(nameof(commandRunner));
        }

        internal static string FindSubversionRoot(string startDirectory)
        {
            string directory = Path.GetFullPath(startDirectory);
            string volumeRoot = Path.GetPathRoot(directory);
            while (directory != null && directory.Length >= volumeRoot.Length)
            {
                if (Directory.Exists(Path.Combine(directory, ".svn")))
                {
                    return directory;
                }

                directory = Path.GetDirectoryName(directory);
            }

            return null;
        }

        public VersionControlMetadata Capture()
        {
            string info = RunSubversionCommand("info --xml");
            if (!TryParseInfo(
                    info,
                    out string revision,
                    out string url,
                    out string revisionDate))
            {
                throw new InvalidOperationException(
                    "Subversion returned invalid working-copy metadata.");
            }

            return new VersionControlMetadata(
                "Subversion",
                revision,
                revision,
                url,
                revisionDate,
                CaptureWorkspace());
        }

        public VersionControlWorkspaceEvidence CaptureWorkspace()
        {
            return CaptureWorkspace(CancellationToken.None);
        }

        public VersionControlWorkspaceEvidence CaptureWorkspace(
            CancellationToken cancellationToken)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!TryRunSubversionCommand(
                        "status --xml --no-ignore",
                        cancellationToken,
                        out string firstStatus,
                        out string firstFailure))
                {
                    return CreateUnknownWorkspace(firstFailure);
                }

                if (!TryRunSubversionCommand(
                        "status --xml --no-ignore",
                        cancellationToken,
                        out string secondStatus,
                        out string secondFailure))
                {
                    return CreateUnknownWorkspace(secondFailure);
                }

                if (!string.Equals(firstStatus, secondStatus, StringComparison.Ordinal))
                {
                    return CreateUnknownWorkspace(
                        VersionControlWorkspaceEvidence.IncoherentSnapshot);
                }

                if (!TryParseWorkspaceStatus(
                        secondStatus,
                        out int trackedCount,
                        out int untrackedCount))
                {
                    return CreateUnknownWorkspace(
                        VersionControlWorkspaceEvidence.MalformedOutput);
                }

                var notApplicable = new VersionControlWorkspaceComponentEvidence(
                    VersionControlWorkspaceComponentStatus.NotApplicable,
                    0);
                return new VersionControlWorkspaceEvidence(
                    CreateCountedComponent(trackedCount),
                    CreateCountedComponent(untrackedCount),
                    notApplicable,
                    notApplicable);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return CreateUnknownWorkspace(
                    VersionControlWorkspaceEvidence.CommandFailed);
            }
        }

        internal static bool TryParseInfo(
            string xml,
            out string revision,
            out string url,
            out string revisionDate)
        {
            revision = string.Empty;
            url = string.Empty;
            revisionDate = string.Empty;
            XmlDocument document = LoadXml(xml);
            if (document == null)
            {
                return false;
            }

            XmlElement entry = document.SelectSingleNode("/info/entry") as XmlElement;
            XmlElement urlElement = document.SelectSingleNode("/info/entry/url") as XmlElement;
            XmlElement dateElement =
                document.SelectSingleNode("/info/entry/commit/date") as XmlElement;
            if (entry == null
                || urlElement == null
                || dateElement == null
                || !long.TryParse(
                    entry.GetAttribute("revision"),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out long revisionNumber)
                || revisionNumber <= 0)
            {
                return false;
            }

            string parsedUrl = urlElement.InnerText?.Trim();
            string parsedDate = dateElement.InnerText?.Trim();
            if (!TryValidateText(parsedUrl, 512)
                || !DateTimeOffset.TryParse(
                    parsedDate,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out DateTimeOffset parsedDateTime))
            {
                return false;
            }

            revision = revisionNumber.ToString(CultureInfo.InvariantCulture);
            url = parsedUrl;
            revisionDate = parsedDateTime.ToUniversalTime().ToString(
                "yyyy-MM-dd'T'HH:mm:ss'Z'",
                CultureInfo.InvariantCulture);
            return true;
        }

        internal static bool TryParseWorkspaceStatus(
            string xml,
            out int trackedCount,
            out int untrackedCount)
        {
            trackedCount = 0;
            untrackedCount = 0;
            XmlDocument document = LoadXml(xml);
            if (document == null)
            {
                return false;
            }

            XmlNodeList entries = document.SelectNodes("//entry");
            if (entries == null)
            {
                return false;
            }

            for (int index = 0; index < entries.Count; index++)
            {
                XmlElement entry = entries[index] as XmlElement;
                XmlElement status = entry?.SelectSingleNode("wc-status") as XmlElement;
                if (status == null)
                {
                    return false;
                }

                string item = status.GetAttribute("item");
                string props = status.GetAttribute("props");
                bool trackedDirty;
                switch (item)
                {
                    case "normal":
                    case "none":
                    case "ignored":
                        trackedDirty = false;
                        break;
                    case "unversioned":
                        untrackedCount++;
                        trackedDirty = false;
                        break;
                    case "added":
                    case "deleted":
                    case "replaced":
                    case "modified":
                    case "conflicted":
                    case "obstructed":
                    case "missing":
                    case "incomplete":
                    case "external":
                        trackedDirty = true;
                        break;
                    default:
                        return false;
                }

                if (trackedDirty
                    || string.Equals(props, "modified", StringComparison.Ordinal)
                    || string.Equals(props, "conflicted", StringComparison.Ordinal))
                {
                    trackedCount++;
                }
            }

            return true;
        }

        private static XmlDocument LoadXml(string xml)
        {
            if (string.IsNullOrWhiteSpace(xml))
            {
                return null;
            }

            try
            {
                var settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                };
                using (var textReader = new StringReader(xml))
                using (XmlReader reader = XmlReader.Create(textReader, settings))
                {
                    var document = new XmlDocument
                    {
                        XmlResolver = null
                    };
                    document.Load(reader);
                    return document;
                }
            }
            catch (XmlException)
            {
                return null;
            }
        }

        private static bool TryValidateText(string value, int maximumCharacters)
        {
            if (string.IsNullOrWhiteSpace(value)
                || value.Length > maximumCharacters
                || !string.Equals(value, value.Trim(), StringComparison.Ordinal))
            {
                return false;
            }

            for (int index = 0; index < value.Length; index++)
            {
                if (char.IsControl(value[index]))
                {
                    return false;
                }
            }

            return true;
        }

        private static VersionControlWorkspaceEvidence CreateUnknownWorkspace(
            string failureCode)
        {
            var unknown = new VersionControlWorkspaceComponentEvidence(
                VersionControlWorkspaceComponentStatus.Unknown);
            var notApplicable = new VersionControlWorkspaceComponentEvidence(
                VersionControlWorkspaceComponentStatus.NotApplicable,
                0);
            return new VersionControlWorkspaceEvidence(
                unknown,
                unknown,
                notApplicable,
                notApplicable,
                string.IsNullOrEmpty(failureCode)
                    ? VersionControlWorkspaceEvidence.CommandFailed
                    : failureCode);
        }

        private static VersionControlWorkspaceComponentEvidence CreateCountedComponent(
            int count)
        {
            return new VersionControlWorkspaceComponentEvidence(
                count == 0
                    ? VersionControlWorkspaceComponentStatus.Clean
                    : VersionControlWorkspaceComponentStatus.Dirty,
                count);
        }

        private string RunSubversionCommand(string arguments)
        {
            return commandRunner.Run(
                SubversionExecutable,
                arguments,
                projectRoot,
                environment: null,
                ProcessTimeoutMilliseconds,
                MaximumProcessOutputCharacters);
        }

        private bool TryRunSubversionCommand(
            string arguments,
            CancellationToken cancellationToken,
            out string output,
            out string failureCode)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (commandRunner is ICancellableVersionControlCommandRunner cancellable)
                {
                    output = cancellable.Run(
                        SubversionExecutable,
                        arguments,
                        projectRoot,
                        environment: null,
                        ProcessTimeoutMilliseconds,
                        MaximumProcessOutputCharacters,
                        allowExitCodeOne: false,
                        cancellationToken);
                }
                else
                {
                    output = RunSubversionCommand(arguments);
                    cancellationToken.ThrowIfCancellationRequested();
                }

                failureCode = null;
                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (VersionControlCommandException exception)
            {
                output = null;
                failureCode = exception.FailureCode;
                return false;
            }
            catch (Exception)
            {
                output = null;
                failureCode = VersionControlWorkspaceEvidence.CommandFailed;
                return false;
            }
        }
    }
}
