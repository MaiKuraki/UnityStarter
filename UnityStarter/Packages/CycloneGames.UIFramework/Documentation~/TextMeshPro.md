# TextMeshPro and Text Backends

English | [简体中文](TextMeshPro.SCH.md)

TextMeshPro is optional for `CycloneGames.UIFramework` and is not listed in `package.json` dependencies. Runtime window lifecycle never depends on a text component. Only the Editor Window Creator's template title substitution and template prefab inspection use text backends, allowing them to work with more than one text component type.

## TextMeshPro conditional compilation

Assemblies that reference TextMeshPro types in source can declare `CYCLONEGAMES_HAS_TEXTMESHPRO` in `versionDefines` to detect both ways Unity distributes TextMeshPro:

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

- With the standalone `com.unity.textmeshpro` package installed (for example on Unity 2022 LTS), the first entry matches.
- When TextMeshPro is included in `com.unity.ugui` `2.0.0` or later, the second entry matches.
- Unity evaluates each `versionDefines` entry independently and defines the symbol if either matches. In both layouts the managed assembly name is `Unity.TextMeshPro`.
- Do not add `CYCLONEGAMES_HAS_TEXTMESHPRO` manually to Player Settings Scripting Define Symbols; a manual symbol bypasses package detection and compiles code that references types that may not be installed.

Choose how your assembly consumes the symbol based on its scope:

- For mixed code, keep the TMP reference and wrap the TMP calls in `#if CYCLONEGAMES_HAS_TEXTMESHPRO`. The Editor test assembly uses this layout. Verify import and compilation with and without TMP in each supported host.
- An entire assembly exists only for TMP integration: add `"CYCLONEGAMES_HAS_TEXTMESHPRO"` to `defineConstraints` alongside the `versionDefines` rules so Unity compiles that assembly only when TMP is installed. None of the package's core runtime or Editor assemblies use this `defineConstraints` gate.

Example of source-level guarding:

```csharp
using UnityEngine;

#if CYCLONEGAMES_HAS_TEXTMESHPRO
using TMPro;
#endif

public static class TmpProbe
{
    public static bool HasTextMeshProComponent(GameObject target)
    {
        if (target == null)
        {
            return false;
        }

#if CYCLONEGAMES_HAS_TEXTMESHPRO
        return target.GetComponent<TMP_Text>() != null;
#else
        return false;
#endif
    }
}
```

## Editor text backend registry

Window Creator queries `UITextBackendRegistry` (in the `CycloneGames.UIFramework.Editor` assembly) instead of hard-coding TMP types or field names. Each `UITextBackend` instance describes one text family:

- `Id` (`string`): unique identifier used for replacement and removal (`Ordinal` comparison).
- `DisplayName` (`string`): label used in diagnostics; defaults to `Id` if null or whitespace.
- `BaseTypeName` (`string`): full type name compared as a string against the component's inheritance chain (`type.FullName`), so registering an adapter does not require a compile-time reference to the text package.
- `TextFieldName` (`string`): serialized string field that stores the text (`m_text` on TMP components, `m_Text` on `UnityEngine.UI.Text`).
- `Priority` (`int`): higher values are matched first. The default constructor parameter is `0` (`UITextBackendRegistry.DefaultPriority`).
- `TitleObjectNames` (`params string[]`): preferred GameObject names for template title objects.

The registry always constructs one built-in backend in its static constructor and exposes it as `UITextBackendRegistry.TextMeshPro`: `Id` `"TextMeshPro"`, `BaseTypeName` `"TMPro.TMP_Text"`, `TextFieldName` `"m_text"`, `Priority` `0`, and `TitleObjectNames` containing `"Text (TMP)"`. No `UnityEngine.UI.Text` backend is registered by default. `UITextBackendRegistry` is process-wide static state in the Editor and serializes access with an internal lock.

To register uGUI `Text` (for example when using custom templates with `UnityEngine.UI.Text` labels), put an Editor-only script referencing `CycloneGames.UIFramework.Editor` in your project and register in an `[InitializeOnLoad]` static constructor:

```csharp
using CycloneGames.UIFramework.Editor;
using UnityEditor;

[InitializeOnLoad]
internal static class UguiTextBackendRegistration
{
    static UguiTextBackendRegistration()
    {
        UITextBackendRegistry.Register(new UITextBackend(
            id: "UGUI.Text",
            displayName: "UGUI Text",
            baseTypeName: "UnityEngine.UI.Text",
            textFieldName: "m_Text",
            priority: UITextBackendRegistry.DefaultPriority,
            titleObjectNames: "Text"));
    }
}
```

Registry rules to rely on:

- `Register(UITextBackend backend)` throws `ArgumentNullException` for `null`. It removes any existing entry with the same `Id` (`StringComparison.Ordinal`), then inserts the new backend ahead of entries with strictly lower `Priority`. Equal-priority entries keep their earlier registration order. Re-registering in a static constructor after a domain reload therefore does not accumulate duplicate entries. `UITextBackend` rejects null or whitespace `id`, `baseTypeName`, or `textFieldName` with `ArgumentException`.
- `Unregister(string id)` removes a registered entry and returns `true`, or returns `false` when `id` is `null`, empty, or not registered.
- `Backends` returns an array snapshot that callers can iterate without holding a lock. `ChangeCount` is a monotonic `long` counter that advances whenever the registry list changes (`Register` always advances it, including replacement by `Id`; `Unregister` advances it only when it removes an entry). Callers caching a snapshot compare `ChangeCount` to detect later changes.
- `TryMatch(Type componentType, out UITextBackend backend)` walks `componentType` and its base types and returns the first entry in `Priority` order whose `BaseTypeName` equals one of their `FullName` values. It does not resolve `BaseTypeName` as a `Type` and does not require that text package to be installed. Both matches and misses are cached until the next `Register` or successful `Unregister`, so a registration immediately clears negative cache entries for new types.
- `TryResolveBackendType(UITextBackend backend, out Type type)` is a separate diagnostic lookup: it searches currently loaded assemblies for `BaseTypeName` and caches the result (including unresolved misses) until the next registration change. Window Creator uses it to report unresolvable registered backend base types when a template has no matched text component.

How template title substitution picks and updates a component (`UIWindowTemplateProcessor`):

1. After removing the authoring-only `UIWindow` component from the unpacked prefab root, it scans all child components (active and inactive) and checks `UITextBackendRegistry.TryMatch`.
2. It remembers the first matched component as a fallback, and immediately picks the first component whose GameObject name matches one of its backend's `TitleObjectNames` (`StringComparison.Ordinal`). If no preferred name is found, the fallback is used.
3. It looks up `backend.TextFieldName` with `SerializedObject.FindProperty` and sets its string value to `UIWindowTitleFormatter.BuildTemplateTitleText(scriptName)`. That formatter strips a leading `UIWindow` or `UI` prefix and a trailing `Window` suffix, then inserts spaces between PascalCase words (for example `UIWindowPlayerProfile` becomes `Player Profile`).
4. If no component matches, or the matched component does not have the backend's `TextFieldName` serialized property, title substitution leaves the prefab text unchanged.

## Template behavior when TextMeshPro is absent

The built-in template `Editor/Templates/UI/UIWindow_TEMPLATED.prefab` contains a `Text (TMP)` object whose component is TMP `TextMeshProUGUI` (`TMP_Text` subclass), plus an authoring-only `UIWindow` component on the root.

- With TMP installed, `Text (TMP)` matches the built-in `TextMeshPro` backend (`TMP_Text` base type and preferred name), and its `m_text` field receives the formatted script title.
- Without TMP installed, the prefab's TMP script reference is missing in a project that has no TMP types. Prefab inspection finds `0` matching text components, so title substitution is skipped without modifying asset files.
- When inspection finds no matching text component (`TextCount == 0`), Window Creator shows an informational HelpBox stating that title substitution will be skipped. It then lists every registered backend whose `BaseTypeName` fails `TryResolveBackendType` (for example `TMPro.TMP_Text`), pointing out that the package providing that base type is absent or the configured name does not match a loaded type.
- For an isolated adapter, add `CYCLONEGAMES_HAS_TEXTMESHPRO` to `defineConstraints`. The host must also guard any reference to that adapter.
