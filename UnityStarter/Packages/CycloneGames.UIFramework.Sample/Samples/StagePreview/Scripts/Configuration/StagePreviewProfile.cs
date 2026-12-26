using CycloneGames.UIFramework.Presentation;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    [CreateAssetMenu(
        menuName = "CycloneGames/UI/Stage Preview Profile",
        fileName = "StagePreviewProfile")]
    public class StagePreviewProfile : UIPresentationProfile
    {
        private const int MaximumDisplayTitleLength = 128;
        private const string InvalidDisplayTitleDetail =
            "Display title must be non-empty trimmed text of at most 128 characters.";

        [SerializeField] private string displayTitle = "Stage Preview 3D Demo";

        public string DisplayTitle => displayTitle ?? string.Empty;

        public override UIPresentationResult Validate()
        {
            UIPresentationResult baseResult = base.Validate();
            if (!baseResult.Succeeded)
            {
                return baseResult;
            }

            string title = displayTitle ?? string.Empty;
            if (title.Length == 0
                || title.Length > MaximumDisplayTitleLength
                || char.IsWhiteSpace(title[0])
                || char.IsWhiteSpace(title[title.Length - 1]))
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    InvalidDisplayTitleDetail);
            }

            return UIPresentationResult.Success;
        }
    }
}
