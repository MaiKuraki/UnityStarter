using CycloneGames.UIFramework.Presentation;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    public interface IStagePreviewControlSurface
    {
        Transform VisualAnchor { get; }

        float SpinSpeedDegreesPerSecond { get; }

        UIPresentationResult SetSpinSpeed(float degreesPerSecond);

        void Advance(float deltaTimeSeconds);
    }
}
