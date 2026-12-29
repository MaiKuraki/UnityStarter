namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Receives transition progress. The value is passed by reference so reporting stays allocation free.
    /// </summary>
    public interface ISceneTransitionProgressSink
    {
        void Report(in SceneTransitionProgress progress);
    }
}
