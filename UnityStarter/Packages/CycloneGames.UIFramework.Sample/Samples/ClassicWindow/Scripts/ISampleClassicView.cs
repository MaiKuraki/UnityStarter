using CycloneGames.Logging;
using UnityEngine;
using CycloneGames.UIFramework.Runtime;

namespace CycloneGames.UIFramework.Samples.ClassicWindow
{
    public interface ISampleClassicView
    {
        void SetListener(ISampleClassicViewListener listener);
        void SetStatus(string status);
    }
}
