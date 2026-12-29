using System;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Persistent scene mode and persistent scene ID are one decision: only ProjectScene resolves an
    /// address, so any other mode that still carries an ID would leave the flow unable to tell which
    /// persistent scene it owns.
    /// </summary>
    public readonly struct SceneFlowOptions
    {
        public SceneFlowOptions(PersistentSceneMode persistentSceneMode, string persistentSceneID)
        {
            switch (persistentSceneMode)
            {
                case PersistentSceneMode.RuntimeEmpty:
                case PersistentSceneMode.AdoptActive:
                    if (!string.IsNullOrEmpty(persistentSceneID))
                    {
                        throw new ArgumentException(
                            "Only ProjectScene persistent scene mode may declare a persistent scene ID.",
                            nameof(persistentSceneID));
                    }

                    break;
                case PersistentSceneMode.ProjectScene:
                    if (string.IsNullOrWhiteSpace(persistentSceneID))
                    {
                        throw new ArgumentException(
                            "ProjectScene persistent scene mode requires a non-empty persistent scene ID.",
                            nameof(persistentSceneID));
                    }

                    break;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(persistentSceneMode),
                        "Unknown persistent scene mode.");
            }

            Mode = persistentSceneMode;
            PersistentSceneID = persistentSceneID;
        }

        public PersistentSceneMode Mode { get; }

        public string PersistentSceneID { get; }
    }
}
