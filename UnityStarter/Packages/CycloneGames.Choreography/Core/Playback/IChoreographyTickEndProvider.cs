namespace CycloneGames.Choreography.Core
{
    /// <summary>Scheduler-authority clock observed at the end of one choreography tick.</summary>
    public readonly struct ChoreographyTickEnd
    {
        /// <summary>Authority tick index, or <see cref="ChoreographyTimelineStep.UnspecifiedTickIndex"/>.</summary>
        public readonly long TickIndex;

        /// <summary>
        /// Scheduler-level absolute time. Delta steps accumulate into this clock; absolute steps replace it.
        /// </summary>
        public readonly double TimelineTime;

        /// <summary>Authority that produced the tick.</summary>
        public readonly ChoreographyClockKind ClockKind;

        public ChoreographyTickEnd(
            long tickIndex,
            double timelineTime,
            ChoreographyClockKind clockKind)
        {
            TickIndex = tickIndex;
            TimelineTime = double.IsNaN(timelineTime) || double.IsInfinity(timelineTime)
                ? 0d
                : timelineTime;
            ClockKind = clockKind;
        }
    }

    /// <summary>
    /// Optional provider lifecycle for work that must happen after every sample resolved in a scheduler tick has
    /// been dispatched. Providers that do not need tick batching do not implement this interface.
    /// </summary>
    public interface IChoreographyTickEndProvider
    {
        void OnTickEnd(in ChoreographyTickEnd tickEnd);
    }
}
