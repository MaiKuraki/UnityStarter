# TextMeshPro 支持

[English](TextMeshPro.md) | 简体中文

TextMeshPro 是 CycloneGames.UIFramework 的可选能力，不是包依赖。编辑器工具在它存在时用它处理模板标题替换；运行期窗口管理不依赖 TextMeshPro。

## 能力符号

包含 TextMeshPro 专用代码的程序集通过 asmdef 的 `versionDefines` 声明正向能力符号，再由 `defineConstraints` 消费：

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

两条规则对应 Unity 的两种分发方式：

- Unity 2022 LTS 安装独立的 `com.unity.textmeshpro` 包，第一条规则匹配任意版本。
- 更新的 Unity 版本把 TextMeshPro 内建在 `com.unity.ugui` 2.0.0 或更高版本中，由第二条规则匹配。

Unity 独立求值每条规则，任意一条命中即定义符号；两条规则是并列覆盖，不是同时要求。随后 `defineConstraints` 只在符号存在时编译该程序集。不要把 `CYCLONEGAMES_HAS_TEXTMESHPRO` 加入 Player Settings：手工符号会绕过包检查，在缺少对应类型时强行编译。

两条分支上的托管程序集名都是 `Unity.TextMeshPro`，asmdef 引用可以保持不变。Unity 将缺失的程序集引用当作软引用，不会导致导入失败。

## 编辑器文本后端注册表

Window Creator 的模板标题替换与模板预检不硬编码 TextMeshPro，而是查询 `UITextBackendRegistry`。注册表保存有序的 `UITextBackend` 描述符，每个描述符声明文本组件的基类型、保存文本的序列化字段，以及用于识别模板标题对象的 GameObject 名称。

| 后端 | 基类型 | 文本字段 | 标题对象 |
| --- | --- | --- | --- |
| TextMeshPro（内置） | `TMPro.TMP_Text` | `m_text` | `Text (TMP)` |

匹配会沿继承链进行，因此 `TextMeshProUGUI` 能命中 `TMPro.TMP_Text`。内置 TextMeshPro 后端始终处于注册状态；项目没有该类型时，匹配只是不会成功。

可在带 `[InitializeOnLoad]` 的静态构造函数中注册其他文本后端：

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
            baseTypeName: "<full base type name>",
            textFieldName: "<serialized text field>",
            priority: UITextBackendRegistry.DefaultPriority,
            titleObjectNames: "Text (UniText)"));
    }
}
```

上面的占位字符串要替换为实际类型名与字段名。匹配基于反射名称，因此注册方程序集不需要引用该文本包。

相同 ID 的再次注册会替换原后端，所以域重载后重复执行是安全的。后端按 `priority` 降序参与匹配，而程序集初始化顺序并不确定，因此当多个后端竞争同一组件类型时，用优先级决定胜出者：高于 `DefaultPriority` 用于抢占共用基类型，低于它则作为兜底。`Unregister(id)` 可移除后端。

`Backends` 返回不可变快照，可在不加锁的情况下遍历。持有快照的一方比较 `Version` 与读取快照时的值，即可判断之后是否发生变化。

由于匹配按名称进行，过期的 `BaseTypeName` 会静默失效。可通过 `TryResolveBackendType(backend, out type)` 做诊断，匹配本身不依赖它。Window Creator 找不到文本组件时，会列出无法解析基类型的已注册后端。

## TextMeshPro 缺失时的行为

- 由 `defineConstraints` 门控的程序集不参与编译，且不会报错。
- 核心运行时与编辑器创作工具仍可正常编译和运行。
- 没有注册后端能匹配文本组件时，模板标题替换会被跳过。
- 被排除的可选程序集所包装的文本，在安装对应包之前无法由编辑器工具检查或替换。
