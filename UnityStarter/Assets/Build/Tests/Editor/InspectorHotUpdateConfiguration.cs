using Build.Pipeline.Editor;
using UnityEngine;

namespace Build.Pipeline.Tests.Editor
{
    public sealed class InspectorHotUpdateConfiguration :
        HotUpdateBuildConfiguration
    {
        [SerializeField] private string providerSpecificValue;

        [HideInInspector]
        [SerializeField]
        private string hiddenProviderValue;

        public override string ProviderId => "inspector-hot-update";
    }
}
