namespace CycloneGames.Choreography.NetworkClock
{
    /// <summary>
    /// Controls how the source reacts when the estimated authority clock moves behind the playhead.
    /// </summary>
    public enum ChoreographyNetworkClockRewindPolicy : byte
    {
        /// <summary>Hold the playhead at the current section-local time until the authority clock catches up.</summary>
        Clamp = 0,

        /// <summary>
        /// Pass the rewind through within the active section. ChoreographyPlayer resets its cursors and
        /// re-dispatches timeline events, so earlier sections replay as well.
        /// </summary>
        Rewind = 1
    }
}
