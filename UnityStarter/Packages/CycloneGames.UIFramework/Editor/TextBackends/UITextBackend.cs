using System;
using System.Collections.Generic;

namespace CycloneGames.UIFramework.Editor
{
    public sealed class UITextBackend
    {
        private readonly string[] _titleObjectNames;

        public UITextBackend(
            string id,
            string displayName,
            string baseTypeName,
            string textFieldName,
            int priority = 0,
            params string[] titleObjectNames)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A text backend id is required.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(baseTypeName))
            {
                throw new ArgumentException("A text backend base type name is required.", nameof(baseTypeName));
            }

            if (string.IsNullOrWhiteSpace(textFieldName))
            {
                throw new ArgumentException("A text backend text field name is required.", nameof(textFieldName));
            }

            Id = id;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? id : displayName;
            BaseTypeName = baseTypeName;
            TextFieldName = textFieldName;
            Priority = priority;
            _titleObjectNames = titleObjectNames ?? Array.Empty<string>();
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string BaseTypeName { get; }
        public string TextFieldName { get; }

        public int Priority { get; }

        public IReadOnlyList<string> TitleObjectNames => _titleObjectNames;

        public bool Matches(Type componentType)
        {
            for (Type type = componentType; type != null; type = type.BaseType)
            {
                if (string.Equals(type.FullName, BaseTypeName, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public override string ToString() => DisplayName;
    }
}
