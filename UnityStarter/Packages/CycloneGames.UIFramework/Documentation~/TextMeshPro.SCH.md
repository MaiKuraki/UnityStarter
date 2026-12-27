# TextMeshPro 与文本后端

[English](TextMeshPro.md) | 简体中文

TextMeshPro 对 `CycloneGames.UIFramework` 来说是可选包，不写在 `package.json` 的依赖里。运行期的窗口生命周期不依赖任何特定文本组件。只有 Editor 下 Window Creator 的模板标题替换和模板 Prefab 检查会使用文本后端，以便支持多种文本组件类型。

## TextMeshPro 条件编译

源码里直接引用 TextMeshPro 类型的程序集，可以在 `versionDefines` 中声明 `CYCLONEGAMES_HAS_TEXTMESHPRO`，同时覆盖 Unity 分发 TextMeshPro 的两种形式：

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

- 安装了独立的 `com.unity.textmeshpro` 包时（例如 Unity 2022 LTS），第一条规则命中。
- TextMeshPro 内建在 `com.unity.ugui` `2.0.0` 或更高版本里时，第二条规则命中。
- Unity 对每条 `versionDefines` 独立求值，任意一条命中就会定义符号。两种分发形式下的托管程序集名都是 `Unity.TextMeshPro`。
- 不要把 `CYCLONEGAMES_HAS_TEXTMESHPRO` 手工加进 Player Settings 的 Scripting Define Symbols。手工宏会绕过包检测，在类型并未安装的情况下强行编译相关代码。

根据使用范围选择消费这个宏的方式：

- 混合程序集保留 TMP 引用，用 `#if CYCLONEGAMES_HAS_TEXTMESHPRO` 包住使用 TMP 类型的代码。包内 Editor 测试采用此布局。请在支持的宿主中分别验证安装和未安装 TMP 时的导入与编译。
- 整个程序集只为 TMP 集成而存在：在配置 `versionDefines` 的同时，把 `"CYCLONEGAMES_HAS_TEXTMESHPRO"` 加进 `defineConstraints`，让 Unity 只在安装了 TMP 时编译该程序集。本包的核心运行时和 Editor 程序集都不使用这种 `defineConstraints` 门控。

下面示例展示源码级条件编译写法：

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

## 编辑器文本后端注册表

Window Creator 通过 `UITextBackendRegistry`（位于 `CycloneGames.UIFramework.Editor` 程序集）查询文本后端，而不是把 TMP 类型或字段名写死在处理逻辑里。每个 `UITextBackend` 实例描述一类文本组件：

- `Id`（`string`）：唯一标识，用于替换和移除（按 `Ordinal` 字符串比较）。
- `DisplayName`（`string`）：诊断信息里显示的名字，为 null 或空白时回退为 `Id`。
- `BaseTypeName`（`string`）：全限定类型名字符串，匹配时沿组件继承链比较 `type.FullName`。因此注册方不需要在编译期引用该文本包程序集。
- `TextFieldName`（`string`）：保存文本内容的序列化字符串字段名（TMP 组件上是 `m_text`，`UnityEngine.UI.Text` 上是 `m_Text`）。
- `Priority`（`int`）：数值越大越先匹配，构造函数默认参数为 `0`（`UITextBackendRegistry.DefaultPriority`）。
- `TitleObjectNames`（`params string[]`）：模板标题对象优先采用的 GameObject 名字列表。

注册表在静态构造函数中固定创建一个内置后端并通过 `UITextBackendRegistry.TextMeshPro` 暴露：`Id` 为 `"TextMeshPro"`，`BaseTypeName` 为 `"TMPro.TMP_Text"`，`TextFieldName` 为 `"m_text"`，`Priority` 为 `0`，`TitleObjectNames` 包含 `"Text (TMP)"`。包默认不注册 `UnityEngine.UI.Text` 后端。`UITextBackendRegistry` 在 Editor 内是进程级静态状态，内部用锁串行化访问。

要在项目里给 uGUI `Text` 注册后端（例如自定义模板里放的是 `UnityEngine.UI.Text` 标签），把一段只给 Editor 编译的脚本放进项目，并确保所在程序集引用 `CycloneGames.UIFramework.Editor`，然后在 `[InitializeOnLoad]` 静态构造函数里注册：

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

注册表的规则如下：

- `Register(UITextBackend backend)` 传入 `null` 时抛 `ArgumentNullException`。它会先移除 `Id` 相同（`StringComparison.Ordinal`）的旧条目，再把新后端插到所有 `Priority` 严格小于它的条目之前；`Priority` 相同的条目保持先注册先匹配。因此在域重载后的静态构造函数里重复注册不会叠加重复项。`UITextBackend` 构造函数在 `id`、`baseTypeName` 或 `textFieldName` 为 null 或空白时抛 `ArgumentException`。
- `Unregister(string id)` 移除指定条目并返回 `true`；当 `id` 为 null、空字符串或未注册时返回 `false`。
- `Backends` 返回数组快照，调用方不需要加锁就能遍历。`ChangeCount` 是一个单调递增的 `long` 计数器，注册列表发生变化时递增：`Register` 每次都递增（包括按 `Id` 替换已有项），`Unregister` 只在真正移除条目时递增。持有缓存快照的代码可以对比 `ChangeCount` 判断列表后来是否变过。
- `TryMatch(Type componentType, out UITextBackend backend)` 沿 `componentType` 及其基类向上遍历，按 `Priority` 顺序返回第一个 `BaseTypeName` 等于这些类型 `FullName` 的条目。它不会去把 `BaseTypeName` 解析成 `Type`，也不要求对应文本包已安装。匹配成功和匹配失败的结果都会缓存到下一次 `Register` 或成功的 `Unregister` 为止，因此新注册一个后端会立刻清掉之前缓存的“未匹配”结果。
- `TryResolveBackendType(UITextBackend backend, out Type type)` 是单独给诊断用的类型查找：在当前已加载的程序集里查找 `BaseTypeName`，结果（含未找到的 `null`）会缓存到下一次注册变动。Window Creator 在模板里没找到匹配文本组件时，用它列出哪些已注册后端的基类型在当前项目里解析不到。

模板标题替换挑选组件并写入文本的流程（`UIWindowTemplateProcessor`）：

1. 先从解包后的 Prefab 根节点移除仅供创作期占位的 `UIWindow` 组件，然后扫描全部子组件（含非激活对象），逐个调用 `UITextBackendRegistry.TryMatch`。
2. 第一个匹配上的组件记为兜底候选；如果某个组件的 GameObject 名字命中其后端 `TitleObjectNames` 中的任一项（`StringComparison.Ordinal`），立即选中该组件。没有任何组件命中优先名字时，使用兜底候选。
3. 用 `SerializedObject.FindProperty` 查找 `backend.TextFieldName`，把字符串值设为 `UIWindowTitleFormatter.BuildTemplateTitleText(scriptName)`。格式化器会去掉开头的 `UIWindow` 或 `UI` 前缀和结尾的 `Window` 后缀，再把 PascalCase 单词拆成空格分隔的文本（例如 `UIWindowPlayerProfile` 变成 `Player Profile`）。
4. 如果没有组件匹配，或匹配到的组件上没有后端声明的 `TextFieldName` 序列化属性，标题替换直接跳过，不改动 Prefab 文本。

## TextMeshPro 缺失时的模板行为

内置模板 `Editor/Templates/UI/UIWindow_TEMPLATED.prefab` 包含一个 `Text (TMP)` 子对象（挂的是 TMP `TextMeshProUGUI`，属于 `TMP_Text` 子类），根节点另挂了一个仅供创作期占位的 `UIWindow` 组件。

- 安装了 TMP 时，`Text (TMP)` 会命中内置 `TextMeshPro` 后端（基类型 `TMP_Text` 且名字在优先列表里），其 `m_text` 字段会被写成格式化后的脚本标题。
- 没安装 TMP 时，在不含 TMP 类型的项目里，模板上的 TMP 脚本引用处于缺失状态。模板预检找不到匹配文本组件，因此跳过标题替换，不改动资产文件。
- 当预检发现匹配文本组件数为 `0`（`TextCount == 0`）时，Window Creator 会显示一条提示框说明将跳过标题替换，并列出所有 `BaseTypeName` 无法通过 `TryResolveBackendType` 解析的已注册后端（例如 `TMPro.TMP_Text`），提示对应包未安装或配置的类型名与已加载类型对不上。
- 独立适配器在 `defineConstraints` 中声明 `CYCLONEGAMES_HAS_TEXTMESHPRO`，引用该适配器的宿主代码也需设置相应条件。
