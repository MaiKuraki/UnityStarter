using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Runtime
{
    [Serializable]
    public struct UIAssetReference : IEquatable<UIAssetReference>
    {
        [SerializeField] private string location;

        [SerializeField] private string editorGuid;

        public UIAssetReference(string location, string editorGuid = null)
        {
            this.location = location;
            this.editorGuid = editorGuid;
        }

        public string Location => location ?? string.Empty;
        public string EditorGuid => editorGuid ?? string.Empty;
        public bool IsValid => !string.IsNullOrWhiteSpace(location);

        public bool Equals(UIAssetReference other)
        {
            return string.Equals(location, other.location, StringComparison.Ordinal);
        }

        public override bool Equals(object obj) => obj is UIAssetReference other && Equals(other);

        public override int GetHashCode()
        {
            return location != null ? StringComparer.Ordinal.GetHashCode(location) : 0;
        }

        public static bool operator ==(UIAssetReference left, UIAssetReference right) => left.Equals(right);
        public static bool operator !=(UIAssetReference left, UIAssetReference right) => !left.Equals(right);
    }
}
