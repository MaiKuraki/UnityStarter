namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationSurfaceFactory
    {
        UIPresentationSurfaceResult CreateSurface(
            in UIPresentationSurfaceSpec spec);

        UIPresentationResult ActivateSurface(
            in UIPresentationSurfaceSpec spec,
            IUIPresentationSurface surface);
    }
}
