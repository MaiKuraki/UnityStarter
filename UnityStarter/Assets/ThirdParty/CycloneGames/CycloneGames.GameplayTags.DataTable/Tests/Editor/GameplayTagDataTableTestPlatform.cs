using CycloneGames.GameplayTags.Core;

namespace CycloneGames.GameplayTags.DataTable.Tests.Editor
{
    /// <summary>Editor test host for DataTable tag sources.</summary>
    /// <remarks>Supplies project sources without build data and reports a non-playing host state.</remarks>
    public sealed class GameplayTagDataTableTestPlatform : GameplayTagHostPlatformBase
    {
        public override string Name => "DataTable.Test";
    }
}
