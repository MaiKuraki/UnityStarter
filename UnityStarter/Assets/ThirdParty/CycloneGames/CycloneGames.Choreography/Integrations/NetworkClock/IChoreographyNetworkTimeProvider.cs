namespace CycloneGames.Choreography.NetworkClock
{
    /// <summary>
    /// Supplies the authority-aligned clock. Implementations own clock estimation and smoothing.
    /// Returning false leaves the active section under its configured external-clock end policy.
    /// </summary>
    public interface IChoreographyNetworkTimeProvider
    {
        bool TryGetTime(out ChoreographyNetworkTime time);
    }
}
