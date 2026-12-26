using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationBackendConfig
    {
        UIPresentationResult Validate();

        UIPresentationParameterSet CollectParameters();
    }
}
