using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.Composition
{
    [CreateAssetMenu(
        menuName = "CycloneGames/UI/Presentation Composition Config",
        fileName = "UIPresentationCompositionConfig")]
    public class UIPresentationCompositionConfig : UIPresentationBackendConfig
    {
        private const int MaximumResourceBindingIdLength = 128;
        private const string InvalidBindingIdDetail =
            "Resource binding id must be trimmed and at most 128 characters.";

        [SerializeField]
        [Tooltip("Provider-neutral binding selector forwarded to IUIPresentationResourceProvider. Empty selects the provider default binding; providers define their own mapping and may interpret it as a catalog id, pack location, or addressable name rather than a Unity asset reference.")]
        private string resourceBindingId = string.Empty;

        public string ResourceBindingId => resourceBindingId ?? string.Empty;

        public override UIPresentationResult Validate()
        {
            if (!IsValidResourceBindingId(resourceBindingId))
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    InvalidBindingIdDetail);
            }

            return UIPresentationResult.Success;
        }

        private static bool IsValidResourceBindingId(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return true;
            }

            if (value.Length > MaximumResourceBindingIdLength)
            {
                return false;
            }

            return !char.IsWhiteSpace(value[0])
                && !char.IsWhiteSpace(value[value.Length - 1]);
        }
    }
}
