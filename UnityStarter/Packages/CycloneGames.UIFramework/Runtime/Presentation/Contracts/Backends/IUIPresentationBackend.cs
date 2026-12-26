using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public interface IUIPresentationBackend
    {
        UIPresentationKey BackendKey { get; }

        UIPresentationKeySet DeclaredCapabilities { get; }

        UIPresentationResult ValidateConfiguration(
            in UIPresentationRequest request,
            IUIPresentationBackendConfig config);

        UIPresentationSurfaceResult CreateSurface(
            in UIPresentationRequest request,
            IUIPresentationBackendConfig config);
    }
}
