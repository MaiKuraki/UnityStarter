# CycloneGames.FontAssets

[English](README.md) | [简体中文](README.SCH.md)

`CycloneGames.FontAssets` 提供用于构建有界 TextMeshPro 字体 atlas 的文本资产。
本包没有 C# assembly，也不会在 Runtime 创建或持有字体资产。

## 特性（Features）

`CharacterCollection/` 包含拉丁、简体中文、繁体中文、日文和韩文文本文件。

| 文件 | 覆盖范围 |
| --- | --- |
| `latin.txt` | 拉丁字母、数字和常用标点 |
| `chinese_amount_3500_with_symbols.txt` | 常用简体中文文本 |
| `chinese_amount_7000_with_symbols.txt` | 更广的简体中文覆盖 |
| `chinese_all_with_symbols.txt` | 包内最大的简体中文集合 |
| `chinese-traditional.txt` | 繁体中文覆盖 |
| `ja.txt` | 日文覆盖 |
| `ko.txt` | 韩文覆盖 |

文件均不带 BOM。多数文件保存为一行，`ja.txt` 包含换行。这些文件是经过筛选的
输入数据，不覆盖完整 Unicode 数据库。

## 安装（Installation）

包名为 `com.cyclone-games.fontassets`，版本为 `1.0.0`。可以按本地 UPM 包安装，
也可以保留在 Unity 项目的 `Assets/` 下。

本包没有 asmdef，不需要添加程序集引用。打开 TextMeshPro Font Asset Creator 前，
先完成包导入。

## 快速开始（Quick start）

1. 在 Unity `2022.3.62f3` 中打开 **Window > TextMeshPro > Font Asset Creator**。
2. 将 **Source Font File** 设为已导入且包含目标文字的 OTF 或 TTF。
3. 将 **Character Set** 设为 **Characters from File**。
4. 将 **Character File** 设为一个 `CharacterCollection/` 文件。
5. 设置 atlas 参数，生成并检查缺字结果，然后保存 `TMP_FontAsset`。

源字体与生成的字体资产归项目所有。本包只提供字符文件。

## 核心概念（Core concepts）

### 源字体

源字体决定能够光栅化哪些字形。字符集不能弥补源字体缺失的字形。构建前应确认
字体许可证和目标语言覆盖。

### 字符集

字符集限制 atlas 要处理哪些输入字符。它不会规范化文本、替换游戏文本，也不保证
玩家输入的每个字符都已覆盖。

需要自定义文本时，把字符集复制到项目自有路径，追加所需字符，并纳入项目的资产
审查。

### Atlas 填充

静态 atlas 在制作阶段加入字形。动态 atlas 可以从源字体按需加入字形。两者的
Runtime 加载和内存行为不同，应以目标 Unity 构建中的实际资产测量结果为准，不能用
文本文件大小推算 atlas 内存。

## 第一个工作流：创建本地化字体资产（Workflow）

英文 UI 可从 `latin.txt` 开始。简体中文应选择能覆盖已审查游戏文本的最小字符集。
需要共享字体度量的语言资产应使用相同源字体和采样设置。

生成后：

1. 确认预览包含目标文字。
2. 检查 TextMeshPro 输出的缺失字符。
3. 将资产保存到项目自有目录。
4. 把它赋给对应 UI 上下文的 `TMP_FontAsset` 字段。
5. 在 Play Mode 中检查长文本、标点和玩家输入。

## 渐进工作流

### 添加项目专用字符

把最接近的字符集复制到项目自有目录，追加所需字符，重新生成字体资产，并增加包含
这些字符的回归文本。

### 合并字符集

多语言 atlas 可以从项目自有的合并文件生成。在 Editor 工作流中用
`HashSet<char>` 合并字符，再根据实际字体和目标平台选择 atlas 大小。合并 atlas
没有明确收益时，应继续按语言拆分资产。

### 校验游戏文本

收集功能使用的全部本地化字符串，并与生成的字体资产比较字符覆盖。缺字应作为制作
错误处理。Play Mode 中的 TextMeshPro 警告只能作为最后检查，不能代替覆盖校验。

## 生命周期与线程

字体资产创建是 Editor 工作流。本包不在 Runtime 读取文件、创建纹理或修改资产。
导入、资产序列化、atlas texture 及其生命周期由 Unity 管理。

## 诊断与限制

| 现象 | 检查项 |
| --- | --- |
| 出现缺字警告 | 源字体或所选字符集没有该字符 |
| Atlas 生成不完整 | Atlas 大小、采样大小、padding 或 multi-atlas 设置不足 |
| 字形错误或缺失 | 所选源字体没有覆盖目标文字 |
| Build 与 Editor 不一致 | 生成资产位置、导入设置或加载 owner 不一致 |

本包不提供 Runtime loader、字体回退链、文本表或自动 atlas 重建。

## 验证（Validation）

对于纯数据包：

1. 确认所有 `CharacterCollection/*.txt` 文件存在并作为 `TextAsset` 导入。
2. 确认包内没有 C# 或 asmdef，因此没有 EditMode 测试 assembly。
3. 用 Font Asset Creator 打开每组目标字符集并检查缺字输出。
4. 运行仓库质量审查中的 Markdown 链接、代码围栏和包路径检查。

## 参考

- [TextMeshPro 文档](https://docs.unity3d.com/Packages/com.unity.textmeshpro@3.0/manual/index.html)
