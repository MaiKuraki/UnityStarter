using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public abstract class UIPresentationBackendConfig
        : ScriptableObject,
          IUIPresentationBackendConfig
    {
        public virtual UIPresentationResult Validate()
        {
            return UIPresentationResult.Success;
        }

        public virtual UIPresentationParameterSet CollectParameters()
        {
            return UIPresentationParameterSet.Empty;
        }
    }
}
