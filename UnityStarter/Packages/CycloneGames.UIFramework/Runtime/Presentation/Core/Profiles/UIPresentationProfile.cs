using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    [CreateAssetMenu(
        menuName = "CycloneGames/UI/Presentation Profile",
        fileName = "UIPresentationProfile")]
    public class UIPresentationProfile : ScriptableObject
    {
        private const int MaximumProfileIdLength = 128;
        private const string InvalidProfileIdDetail =
            "Profile id must be a non-empty trimmed identifier of at most 128 characters.";
        private const string InvalidBackendKeyDetail =
            "Backend key must be a canonical presentation key.";
        private const string OverlappingCapabilityDetail =
            "Required and opt-in capability keys must be disjoint.";

        [SerializeField] private string profileId = string.Empty;
        [SerializeField] private string backendKey = string.Empty;
        [SerializeField] private string[] requiredCapabilityKeys =
            Array.Empty<string>();
        [SerializeField] private string[] optInCapabilityKeys =
            Array.Empty<string>();
        [SerializeField] private UIPresentationBackendConfig backendConfig;

        public string ProfileId => profileId;

        public string BackendKey => backendKey;

        public string[] RequiredCapabilityKeys =>
            requiredCapabilityKeys ?? Array.Empty<string>();

        public string[] OptInCapabilityKeys =>
            optInCapabilityKeys ?? Array.Empty<string>();

        public UIPresentationBackendConfig BackendConfig => backendConfig;

        public bool TryGetBackendKey(out UIPresentationKey key)
        {
            return UIPresentationKey.TryCreate(backendKey, out key);
        }

        public bool TryGetCapabilitySets(
            out UIPresentationKeySet required,
            out UIPresentationKeySet optIn)
        {
            if (!UIPresentationKeySet.TryParse(
                    requiredCapabilityKeys,
                    out required,
                    out _))
            {
                required = UIPresentationKeySet.Empty;
                optIn = UIPresentationKeySet.Empty;
                return false;
            }

            if (!UIPresentationKeySet.TryParse(
                    optInCapabilityKeys,
                    out optIn,
                    out _))
            {
                required = UIPresentationKeySet.Empty;
                optIn = UIPresentationKeySet.Empty;
                return false;
            }

            return true;
        }

        public virtual UIPresentationResult Validate()
        {
            if (!IsValidProfileId(profileId))
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    InvalidProfileIdDetail);
            }

            if (!UIPresentationKey.TryCreate(backendKey, out _))
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidKey,
                    InvalidBackendKeyDetail);
            }

            if (!UIPresentationKeySet.TryParse(
                    requiredCapabilityKeys,
                    out UIPresentationKeySet required,
                    out UIPresentationFailure requiredFailure))
            {
                return UIPresentationResult.Fail(requiredFailure);
            }

            if (!UIPresentationKeySet.TryParse(
                    optInCapabilityKeys,
                    out UIPresentationKeySet optIn,
                    out UIPresentationFailure optInFailure))
            {
                return UIPresentationResult.Fail(optInFailure);
            }

            for (int index = 0; index < optIn.Count; index++)
            {
                if (required.Contains(optIn[index]))
                {
                    return UIPresentationResult.Fail(
                        UIPresentationErrorKeys.InvalidConfiguration,
                        OverlappingCapabilityDetail);
                }
            }

            if (backendConfig != null)
            {
                UIPresentationResult configuration = backendConfig.Validate();
                if (!configuration.Succeeded)
                {
                    UIPresentationFailure failure = configuration.Failure;
                    return UIPresentationResult.Fail(
                        new UIPresentationFailure(
                            failure.ErrorKey,
                            string.IsNullOrEmpty(failure.Detail)
                                ? "Backend configuration reference is invalid."
                                : failure.Detail,
                            failure.Context));
                }
            }

            return UIPresentationResult.Success;
        }

        private static bool IsValidProfileId(string value)
        {
            if (string.IsNullOrEmpty(value)
                || value.Length > MaximumProfileIdLength)
            {
                return false;
            }

            return !char.IsWhiteSpace(value[0])
                && !char.IsWhiteSpace(value[value.Length - 1]);
        }
    }
}
