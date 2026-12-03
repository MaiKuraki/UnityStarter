using Build.Pipeline.Editor;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class InspectorCryptographyConfiguration :
        YooAssetCryptographyConfiguration
    {
        [SerializeField] private string providerSpecificValue;

        public override string AdapterId => "inspector-cryptography";
    }
}
