# Build 构建管线 CI

[English](CI.md)

规范的命令行入口是：

```text
Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine
```

传入 `Assets/` 下的一份持久化 Profile 和目标 Unity 平台：

```powershell
& "<UnityEditorPath>" `
  -batchmode `
  -nographics `
  -projectPath "<UnityProjectPath>" `
  -buildTarget Win64 `
  -executeMethod Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine `
  -pipelineProfile "<Assets/Profiles/FullPlayer.asset>" `
  -pipelineScriptingBackend IL2CPP `
  -pipelineCiProvider TeamCity `
  -pipelineCiRunId "%teamcity.build.id%" `
  -logFile "<RepositoryPath>/artifacts/unity-editor.log"
```

Release 构建要求在命令行入口执行源码清洁校验，并在失败时终止构建。入口点负责设置进程退出码；不要添加 `-quit`。

## Profile 拆分

将完整 Player 和更新 Recipe 放在不同 Profile 中：

| Recipe | 必需输出 |
| --- | --- |
| Full Player | HotUpdate、内容、Player、Release Baseline |
| HotUpdate | 仅 HotUpdate |
| Content | Atlas、校验和资源内容 |
| Update Bundle | HotUpdate 和内容，不含 Player |

更新 Profile 不得包含 Player Invocation。如果内容与 HotUpdate 共用有序依赖，使用 `IfSelected`；`Required` 边会把 HotUpdate 拉入仅内容构建。

## 密钥输入

Obfuz Provisioning 从 Unity 进程环境读取密钥值。构建不得通过 Unity 参数传递这些值，也不得将它们写入结果 Evidence。

Static 和 Dynamic seed 使用不同名称。轮换 Dynamic Key 时只更换对应的受保护 seed，然后重建兼容的 Player Baseline 和匹配的更新产物。

## 产物拆分

使用不同 Artifact Rule 发布 Full Player 和 Update Bundle：

- Full Player：可执行文件和数据目录、Release Baseline、Dynamic Key Package、终态 Evidence。
- Update Bundle：HotUpdate 和 AOT Metadata、构建后的资源内容、Dynamic Key Package、终态 Evidence。

Update Bundle Rule 不得匹配 Player 输出目录。

Provider 校验在发布前运行。成功的 Result Manifest 不能单独作为发布依据；应检查预期的 Player、Baseline、HotUpdate、内容、AOT 和 Dynamic Key 产物。
