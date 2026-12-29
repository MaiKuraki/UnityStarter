using System;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Bucket, tag and owner stay opaque provider metadata that the flow never interprets. The request
    /// deliberately carries no load mode: every provider must load additively.
    /// </summary>
    public readonly struct SceneLoadRequest
    {
        public SceneLoadRequest(string sceneID, string bucket = null, string tag = null, string owner = null)
        {
            if (string.IsNullOrWhiteSpace(sceneID))
            {
                throw new ArgumentException(
                    "Scene ID must not be null, empty or whitespace.",
                    nameof(sceneID));
            }

            SceneID = sceneID;
            Bucket = bucket;
            Tag = tag;
            Owner = owner;
        }

        public string SceneID { get; }

        public string Bucket { get; }

        public string Tag { get; }

        public string Owner { get; }
    }
}
