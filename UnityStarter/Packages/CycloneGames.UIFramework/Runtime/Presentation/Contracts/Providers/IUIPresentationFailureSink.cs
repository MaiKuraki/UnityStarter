using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationFailureSink
    {
        void Report(in UIPresentationFailureReport report);
    }
}
