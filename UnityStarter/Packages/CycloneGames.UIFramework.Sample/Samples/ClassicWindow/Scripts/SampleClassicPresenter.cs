using CycloneGames.Logging;
using UnityEngine;
using CycloneGames.UIFramework.Runtime;

namespace CycloneGames.UIFramework.Samples.ClassicWindow
{
    public sealed class SampleClassicPresenter : UIPresenter<ISampleClassicView>, ISampleClassicViewListener
    {
        protected override void OnViewBound()
        {
            View.SetListener(this);
        }

        public override void OnViewOpened()
        {
            View.SetStatus("MVP presenter is ready.");
        }

        public void OnPrimaryAction()
        {
            View.SetStatus("Primary action handled by the presenter.");
        }

        public override void Dispose()
        {
            View?.SetListener(null);
            base.Dispose();
        }
    }
}
