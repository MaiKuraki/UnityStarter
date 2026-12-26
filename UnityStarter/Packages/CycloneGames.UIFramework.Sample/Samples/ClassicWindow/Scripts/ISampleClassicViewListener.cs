using CycloneGames.Logging;
using UnityEngine;
using CycloneGames.UIFramework.Runtime;

namespace CycloneGames.UIFramework.Samples.ClassicWindow
{
    public interface ISampleClassicViewListener : IUIViewListener
    {
        void OnPrimaryAction();
    }
}
