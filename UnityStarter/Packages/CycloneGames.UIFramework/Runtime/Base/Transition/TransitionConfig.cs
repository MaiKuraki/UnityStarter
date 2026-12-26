using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CycloneGames.UIFramework.Runtime
{
    public enum SlideDirection
    {
        Left,
        Right,
        Top,
        Bottom
    }

    public abstract class TransitionConfigBase
    {
        public float Duration { get; }

        protected TransitionConfigBase(float duration = 0.25f)
        {
            if (float.IsNaN(duration) || float.IsInfinity(duration) || duration < 0f)
            {
                throw new System.ArgumentOutOfRangeException(nameof(duration));
            }

            Duration = duration;
        }
    }

    public sealed class FadeConfig : TransitionConfigBase
    {
        public static readonly FadeConfig Default = new FadeConfig();

        public FadeConfig(float duration = 0.25f) : base(duration) { }
    }

    public sealed class ScaleConfig : TransitionConfigBase
    {
        public float ScaleFrom { get; }

        public static readonly ScaleConfig Default = new ScaleConfig();

        public ScaleConfig(float scaleFrom = 0.8f, float duration = 0.25f) : base(duration)
        {
            if (float.IsNaN(scaleFrom) || float.IsInfinity(scaleFrom) || scaleFrom < 0f)
            {
                throw new System.ArgumentOutOfRangeException(nameof(scaleFrom));
            }

            ScaleFrom = scaleFrom;
        }
    }

    public sealed class SlideConfig : TransitionConfigBase
    {
        public SlideDirection Direction { get; }
        public float Offset { get; }

        public static readonly SlideConfig Left = new SlideConfig(SlideDirection.Left);
        public static readonly SlideConfig Right = new SlideConfig(SlideDirection.Right);
        public static readonly SlideConfig Top = new SlideConfig(SlideDirection.Top);
        public static readonly SlideConfig Bottom = new SlideConfig(SlideDirection.Bottom);

        public SlideConfig(
            SlideDirection direction = SlideDirection.Bottom,
            float offset = 1f,
            float duration = 0.3f) : base(duration)
        {
            if (float.IsNaN(offset) || float.IsInfinity(offset) || offset < 0f)
            {
                throw new System.ArgumentOutOfRangeException(nameof(offset));
            }

            Direction = direction;
            Offset = offset;
        }
    }

    public sealed class CompositeConfig : TransitionConfigBase
    {
        public bool UseFade { get; }
        public ScaleConfig Scale { get; }
        public SlideConfig Slide { get; }

        public static readonly CompositeConfig FadeScale = new CompositeConfig(
            fade: true,
            scale: new ScaleConfig(0.9f)
        );

        public static readonly CompositeConfig FadeSlideBottom = new CompositeConfig(
            fade: true,
            slide: new SlideConfig(SlideDirection.Bottom, 0.3f)
        );

        public CompositeConfig(
            bool fade = false,
            ScaleConfig scale = null,
            SlideConfig slide = null,
            float duration = 0.25f) : base(duration)
        {
            UseFade = fade;
            Scale = scale;
            Slide = slide;
        }
    }
}
