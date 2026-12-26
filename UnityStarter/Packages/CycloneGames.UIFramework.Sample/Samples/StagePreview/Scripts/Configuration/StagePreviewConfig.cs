using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.Composition;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    [CreateAssetMenu(
        menuName = "CycloneGames/UI/Stage Preview Config",
        fileName = "StagePreviewConfig")]
    public class StagePreviewConfig : UIPresentationCompositionConfig
    {
        private const float MaximumSpinSpeedDegrees = 1440f;
        private const float MinimumFieldOfView = 10f;
        private const float MaximumFieldOfView = 120f;
        private const string InvalidSpinSpeedDetail =
            "Spin speed must be finite and within 0..1440 degrees per second.";
        private const string InvalidBackgroundColorDetail =
            "Background color channels must be finite values within 0..1.";
        private const string InvalidFieldOfViewDetail =
            "Field of view must be finite and within 10..120 degrees.";

        [SerializeField] private float spinSpeedDegreesPerSecond = 45f;
        [SerializeField] private Color backgroundColor =
            new Color(0.05f, 0.07f, 0.12f, 1f);
        [SerializeField] private float fieldOfView = 35f;

        public float SpinSpeedDegreesPerSecond => spinSpeedDegreesPerSecond;

        public Color BackgroundColor => backgroundColor;

        public float FieldOfView => fieldOfView;

        public override UIPresentationResult Validate()
        {
            UIPresentationResult baseResult = base.Validate();
            if (!baseResult.Succeeded)
            {
                return baseResult;
            }

            if (!IsFinite(spinSpeedDegreesPerSecond)
                || spinSpeedDegreesPerSecond < 0f
                || spinSpeedDegreesPerSecond > MaximumSpinSpeedDegrees)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    InvalidSpinSpeedDetail);
            }

            if (!IsValidChannel(backgroundColor.r)
                || !IsValidChannel(backgroundColor.g)
                || !IsValidChannel(backgroundColor.b)
                || !IsValidChannel(backgroundColor.a))
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    InvalidBackgroundColorDetail);
            }

            if (!IsFinite(fieldOfView)
                || fieldOfView < MinimumFieldOfView
                || fieldOfView > MaximumFieldOfView)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    InvalidFieldOfViewDetail);
            }

            return UIPresentationResult.Success;
        }

        public override UIPresentationParameterSet CollectParameters()
        {
            UIPresentationParameterSet baseParameters =
                base.CollectParameters();
            var entries =
                new UIPresentationParameterEntry[baseParameters.Count + 3];
            int index = 0;
            for (int baseIndex = 0;
                 baseIndex < baseParameters.Count;
                 baseIndex++)
            {
                baseParameters.TryGetEntry(baseIndex, out entries[index]);
                index++;
            }

            entries[index++] = new UIPresentationParameterEntry(
                StagePreviewKeys.SpinSpeed,
                UIPresentationParameterValue.FromFloat(
                    spinSpeedDegreesPerSecond));
            entries[index++] = new UIPresentationParameterEntry(
                StagePreviewKeys.BackgroundColor,
                UIPresentationParameterValue.FromColor(backgroundColor));
            entries[index] = new UIPresentationParameterEntry(
                StagePreviewKeys.FieldOfView,
                UIPresentationParameterValue.FromFloat(fieldOfView));
            return UIPresentationParameterSet.Create(entries);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsValidChannel(float value)
        {
            return IsFinite(value) && value >= 0f && value <= 1f;
        }
    }
}
