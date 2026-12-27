using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Stage3D
{
    [Serializable]
    public struct UI3DStageLightingSettings
    {
        public bool applyToKeyLight;
        public Color keyLightColor;
        public float keyLightIntensity;
        public Vector3 keyLightEulerAngles;
        public LightShadows keyLightShadows;
    }
}
