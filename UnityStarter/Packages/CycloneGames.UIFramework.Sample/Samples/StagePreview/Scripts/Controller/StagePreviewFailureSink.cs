using CycloneGames.Logging;
using CycloneGames.UIFramework.Samples;
using CycloneGames.UIFramework.Presentation;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    internal sealed class StagePreviewFailureSink : IUIPresentationFailureSink
    {
        private static readonly LogChannel Log = UIFrameworkSamplesLog.Channel;

        public void Report(in UIPresentationFailureReport report)
        {
            UIPresentationFailure failure = report.Failure;
            Log.Error(
                report,
                static (value, builder) => builder
                    .Append("[UIFrameworkSamples] Presentation failed: profile='")
                    .Append(value.ProfileId)
                    .Append("' backend='")
                    .Append(value.BackendKey.Value)
                    .Append("' slot='")
                    .Append(value.SlotId)
                    .Append("' error='")
                    .Append(value.Failure.IsFailure
                        ? value.Failure.ErrorKey.Value
                        : string.Empty)
                    .Append("' detail='")
                    .Append(value.Failure.Detail)
                    .Append("'."));
        }
    }
}
