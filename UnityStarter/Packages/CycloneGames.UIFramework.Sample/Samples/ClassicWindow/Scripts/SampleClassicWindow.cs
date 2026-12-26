using CycloneGames.Logging;
using CycloneGames.UIFramework.Samples;
using UnityEngine;
using CycloneGames.UIFramework.Runtime;

namespace CycloneGames.UIFramework.Samples.ClassicWindow
{
    public sealed class SampleClassicWindow : UIWindow, ISampleClassicView
    {
        private static readonly LogChannel Log = UIFrameworkSamplesLog.Channel;

        private ISampleClassicViewListener _listener;

        public void SetListener(ISampleClassicViewListener listener)
        {
            _listener = listener;
        }

        public void SetStatus(string status)
        {
            Log.Info(
                status,
                static (value, builder) => builder
                    .Append("[UIFrameworkSamples] ")
                    .Append(value));
        }

        public void UICmd_PrimaryAction()
        {
            _listener?.OnPrimaryAction();
        }

        protected override void OnDestroy()
        {
            _listener = null;
            base.OnDestroy();
        }
    }
}
