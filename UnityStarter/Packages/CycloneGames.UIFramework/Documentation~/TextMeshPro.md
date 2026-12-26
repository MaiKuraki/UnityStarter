# TextMeshPro Support

English | [简体中文](TextMeshPro.SCH.md)

TextMeshPro is an optional capability for CycloneGames.UIFramework, not a package dependency. Editor tools use it when present for template title replacement; runtime window management does not require it.

## Capability symbol

Assemblies that contain TextMeshPro-specific code declare a positive capability symbol through asmdef `versionDefines` and consume it through `defineConstraints`:

```json
"versionDefines": [
    {
        "name": "com.unity.textmeshpro",
        "expression": "",
        "define": "CYCLONEGAMES_HAS_TEXTMESHPRO"
    },
    {
        "name": "com.unity.ugui",
        "expression": "2.0.0",
        "define": "CYCLONEGAMES_HAS_TEXTMESHPRO"
    }
]
```

The two rules cover the ways Unity distributes TextMeshPro:

- On Unity 2022 LTS the standalone `com.unity.textmeshpro` package is present, so the first rule matches any version.
- On newer Unity versions TextMeshPro ships inside `com.unity.ugui` 2.0.0 or later, so the second rule matches.

Unity evaluates each rule independently and defines the symbol when either rule matches; the rules are alternatives, not requirements. `defineConstraints` then includes the assembly only when the symbol exists. Do not add `CYCLONEGAMES_HAS_TEXTMESHPRO` to Player Settings: a manual symbol bypasses the package check and compiles against absent types.

The managed assembly name is `Unity.TextMeshPro` on both branches, so an asmdef reference stays valid. Missing assemblies are soft references in Unity and do not fail import.

## Editor text backend registry

Window Creator template title substitution and template preflight inspection do not hard-code TextMeshPro. They query `UITextBackendRegistry`, which holds an ordered list of `UITextBackend` descriptors. Each descriptor declares the base type of the text component, its serialized text field, and the GameObject names that identify a template title object.

| Backend | Base type | Text field | Title object |
| --- | --- | --- | --- |
| TextMeshPro (built in) | `TMPro.TMP_Text` | `m_text` | `Text (TMP)` |

Matching walks the inheritance chain, so `TextMeshProUGUI` matches `TMPro.TMP_Text`. The built-in TextMeshPro backend is always registered; on projects without the type, matching never succeeds.

Register additional text backends from an `[InitializeOnLoad]` static constructor:

```csharp
using CycloneGames.UIFramework.Editor;
using UnityEditor;

[InitializeOnLoad]
internal static class UniTextBackendRegistration
{
    static UniTextBackendRegistration()
    {
        UITextBackendRegistry.Register(new UITextBackend(
            id: "UniText",
            displayName: "UniText",
            baseTypeName: "<fully qualified base type>",
            textFieldName: "<serialized text field>",
            priority: UITextBackendRegistry.DefaultPriority,
            titleObjectNames: "Text (UniText)"));
    }
}
```

Replace the placeholder strings with the package's real type and field names; matching compares reflected names, so the registering assembly does not reference the text package.

Registration replaces a backend with the same ID, which makes repeated execution after domain reloads safe. Backends are consulted in descending `priority`, and assembly initialization order is not deterministic, so priority is the way to resolve competition for the same component type. Register above `DefaultPriority` to win a shared base type, or below it to act as a fallback. `Unregister(id)` removes a backend.

`Backends` returns an immutable snapshot that can be iterated without locking. Holders compare `Version` with the value read at snapshot time to detect later changes.

Because matching uses names, a stale `BaseTypeName` fails silently. Call `TryResolveBackendType(backend, out type)` for diagnostics; matching never depends on it. When the window creator finds no text component, it reports registered backends whose base type could not be resolved.

## When TextMeshPro is absent

- Assemblies gated by `defineConstraints` are excluded from compilation without errors.
- The core runtime and editor authoring still compile and operate.
- Template title replacement is skipped because no registered backend matches a text component.
- Text wrapped by a component from an excluded optional assembly cannot be inspected or replaced by the editor tools until the package is installed.
