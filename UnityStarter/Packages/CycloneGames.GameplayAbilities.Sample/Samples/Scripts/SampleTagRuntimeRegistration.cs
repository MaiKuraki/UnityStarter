using CycloneGames.GameplayTags.Core;
using CycloneGames.Logging;
using UnityEngine;

namespace CycloneGames.GameplayAbilities.Sample
{
    /// <summary>
    /// Registers the sample's code-defined tag catalog before scene load. Authored editor and Player tag
    /// catalogs are supplied by the hosting package.
    /// </summary>
    public static class SampleTagRuntimeRegistration
    {
        private static readonly LogChannel Log = GameplayAbilitiesSampleLog.Channel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void RegisterTags()
        {
            GameplayTagManager.RegisterCatalog(new GASSampleTags.Catalog());
            GameplayTagManager.InitializeIfNeeded();
            Log.Info("Sample gameplay tags registered; tag registry initialized.");
        }
    }
}
