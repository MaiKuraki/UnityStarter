namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationTargetLabelResolver
    {
        bool TryResolveTargetLabel(
            in UIPresentationTargetToken token,
            out string label);
    }
}
