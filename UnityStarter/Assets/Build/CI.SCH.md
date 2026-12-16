# Build 构建管线 CI

[English](CI.md) | 简体中文

本文说明如何从本地命令或 CI Runner 执行 Unity 构建管线。Batch CI 的构建契约是
公开入口 `BuildEntryPoints.RunCommandLine`。项目或 CI Provider 可以增加包装器，
但包装器必须保持相同的 Profile、退出码、Evidence 和发布规则。

## 进程契约

Unity 以 Batch Mode 启动并加载目标 Unity 项目。调用方传入 `Assets/` 下的一份
持久化 Build Profile、目标 Unity 平台和项目构建参数。

入口点在 Batch Mode 下调用 `EditorApplication.Exit`。不要添加 `-quit`。如果 CI
Runner 自动添加 `-quit`，应关闭该 Runner 选项。管线返回的进程退出码见
[README.SCH.md](README.SCH.md#输出与证据)。

项目包含多个 Build Profile 时，必须显式传入 `-pipelineProfile`。无法确定唯一
Profile 时，Profile Resolver 会拒绝交互或 Batch 构建。

## 直接命令

CI Job 中的命令步骤直接启动 Unity 时，使用完整的进程命令：

```powershell
& "<UnityEditorPath>" `
  -batchmode `
  -nographics `
  -projectPath "<UnityProjectPath>" `
  -buildTarget Win64 `
  -executeMethod Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine `
  -pipelineProfile "<Assets/Settings/Build/Release_FullPlayer.asset>" `
  -pipelineScriptingBackend IL2CPP `
  -pipelineCiProvider TeamCity `
  -pipelineCiRunId "%teamcity.build.id%" `
  -pipelineBuildNumber "%build.counter%" `
  -pipelineContentVersion "<resource-version>" `
  -logFile "<RepositoryPath>/artifacts/unity-editor.log"
```

目标平台和 Profile 值由接入项目配置。命令中不得包含 `-quit`。

## TeamCity Unity Runner

TeamCity Unity Runner 负责启动 Unity 并生成基础进程参数。配置 Runner 字段；
不要把完整进程命令粘贴到附加参数输入框。

| Runner 字段 | 配置 |
| --- | --- |
| Project path | Checkout 内的 Unity 项目目录 |
| Execute method | `Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine` |
| Build target | 目标 Unity 平台，例如 `StandaloneWindows64` |
| Do not initialize the graphics device | 勾选 |
| Do not quit the Unity Editor after other commands have finished executing | 勾选 |

Runner 的 Command line arguments 只填写管线自有参数：

```text
-pipelineProfile "<Assets/Settings/Build/Release_FullPlayer.asset>" -pipelineScriptingBackend IL2CPP -pipelineCiProvider TeamCity -pipelineCiRunId "%teamcity.build.id%" -pipelineBuildNumber "%build.counter%" -pipelineContentVersion "<resource-version>"
```

不要重复填写 Runner 已管理的参数，例如 `-batchmode`、`-projectPath`、
`-buildTarget`、`-executeMethod`、`-nographics` 或 `-logFile`。仅当 Runner
要求自定义日志路径时设置 Custom log path。

### Artifact Paths

TeamCity 按 Build Checkout 根目录解析 Artifact 源路径。列出的路径默认就是
包含规则，不要添加裸 `+`。只有同一配置同时使用包含与排除规则时，才使用
`+:` 和 `-:`。

`=>` 右侧是目标目录。源为单个文件时，右侧填写目标目录，由 TeamCity 保留源
文件名：

```text
<FILE_PATH> => <ARTIFACT_ROOT>/<CATEGORY>
```

不要把长期累积的构建历史放进 Artifact。先把当前 Run 的 Evidence 收集到独立
目录，再发布该目录：

```text
<STAGED_EVIDENCE_GLOB> => <ARTIFACT_ROOT>/evidence
```

Artifact 含密钥或其他 Secret 时，不要作为普通构建附件发布。TeamCity 的
[项目角色和权限](https://www.jetbrains.com/help/teamcity/managing-roles-and-permissions.html)
按项目分配并继承到子项目；拥有构建结果查看权限的成员可以在 Artifacts 页下载
文件。发布前核对项目组和父项目继承权限；普通开发项目组不应取得该构建结果的
查看权限，并应把敏感文件放入受控 Secret Store 或其他受限发布通道。

## Jenkins Pipeline 模板

以下是 Windows Jenkins Agent 的参考模板。接入项目应在目标 Agent 上执行验证，
再把它作为项目 Preset。

```groovy
pipeline {
  agent { label '<windows-unity-agent-label>' }

  environment {
    UNITY_EDITOR_PATH = '<absolute-unity-editor-path-on-agent>'
    UNITY_PROJECT_PATH = "${WORKSPACE}\\<UnityProjectFolder>"
    PIPELINE_PROFILE = '<Assets/Settings/Build/Release_FullPlayer.asset>'
    PIPELINE_BUILD_TARGET = '<buildTarget>'
  }

  stages {
    stage('Unity build') {
      steps {
        withCredentials([
          string(credentialsId: '<credential-id>', variable: '<ENV_NAME>')
        ]) {
          bat '''
            "%UNITY_EDITOR_PATH%" -batchmode -nographics ^
              -projectPath "%UNITY_PROJECT_PATH%" ^
              -buildTarget "%PIPELINE_BUILD_TARGET%" ^
              -executeMethod Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine ^
              -pipelineProfile "%PIPELINE_PROFILE%" ^
              -pipelineScriptingBackend IL2CPP ^
              -pipelineCiProvider Jenkins ^
              -pipelineCiRunId "%BUILD_TAG%" ^
              -pipelineBuildNumber "%BUILD_NUMBER%"
          '''
        }
      }
    }
  }

  post {
    success {
      archiveArtifacts artifacts: '<ARTIFACT_GLOB>', fingerprint: true
    }
  }
}
```

为每个启用的集成环境变量添加一个 `string` Binding。接入项目需要替换 Agent
Label、Unity 路径、项目目录、Profile、Target、Credential ID 和 Artifact Glob。
不要添加 `-quit`。

## GitLab CI 模板

以下是使用 PowerShell 的 Windows Shell Runner 参考模板。接入项目应在目标
Runner 上执行验证，再把它作为项目 Preset。

```yaml
windows_full_player:
  stage: build
  tags:
    - <windows-runner-tag>
    - <unity-runner-tag>
  variables:
    UNITY_EDITOR_PATH: "<absolute-unity-editor-path-on-agent>"
    UNITY_PROJECT_PATH: "$CI_PROJECT_DIR/<UnityProjectFolder>"
    PIPELINE_PROFILE: "<Assets/Settings/Build/Release_FullPlayer.asset>"
    PIPELINE_BUILD_TARGET: "<buildTarget>"
  script:
    - >
      & "$env:UNITY_EDITOR_PATH"
      -batchmode -nographics
      -projectPath "$env:UNITY_PROJECT_PATH"
      -buildTarget "$env:PIPELINE_BUILD_TARGET"
      -executeMethod Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine
      -pipelineProfile "$env:PIPELINE_PROFILE"
      -pipelineScriptingBackend IL2CPP
      -pipelineCiProvider GitLab
      -pipelineCiRunId "$env:CI_PIPELINE_ID"
      -pipelineBuildNumber "$env:CI_PIPELINE_IID"
  artifacts:
    when: on_success
    paths:
      - "<ARTIFACT_GLOB>"
      - "<EVIDENCE_GLOB>"
```

把集成所需环境变量配置为 Protected 且 Masked 的 CI/CD Variable。接入项目需要
替换 Runner Tag、Unity 路径、项目目录、Profile、Target 和 Artifact 路径。
不要添加 `-quit`。

## 项目 CI Adapter

项目可以保留一个薄 Adapter，用于映射项目 Profile 名称、在 Unity 启动前校验
项目 Secret、提供本地默认日志路径，并原样传递 Unity 进程退出码。

Adapter 可以从 CI 参数或环境变量读取机器相关值。Unity Editor 路径、Checkout
根目录、Output Root 和日志路径属于执行环境。Adapter 不得硬编码开发机路径。

项目 Adapter 保存在接入项目仓库。它必须调用共享入口，不得自行执行 Build Step。
项目 Profile 名称、产品标识、Capability ID、项目 Secret 绑定和平台策略不进入
本文或 UnityStarter 项目资产。

## Profile 选择

将完整 Player 和更新构建定义放在不同 Profile 中：

| 构建定义 | 必需输出 |
| --- | --- |
| Full Player | HotUpdate、内容、Player、Release Baseline |
| HotUpdate | 仅 HotUpdate |
| Content | Atlas、校验和资源内容 |
| Update Bundle | HotUpdate 和内容，不含 Player |

更新或内容 Profile 不得包含启用的 Player 构建节点。内容与 HotUpdate 共用有序
依赖时使用 `IfSelected`。`Required` 边会把 HotUpdate 拉入仅内容构建。

Full Player 与后续更新应使用同一组 Profile 和兼容的 Provider 配置。
Provider 专用 Baseline 规则由对应集成 README 定义。

## CI 参数与内容版本

本文中的 `ContentVersion` 指内容基线版本，`PackageVersion` 指内容包版本。

同时提供 `-pipelineCiProvider` 和 `-pipelineCiRunId`。CI 系统维护原生应用
构建号时，再传入 `-pipelineBuildNumber`。

`-pipelineBuildNumber` 标识 CI 构建，不改变 `ContentVersion` 或
`PackageVersion`。

Batch 模式与 Release 构建必须显式传入由 CI 分配的不可变资源版本
`-pipelineContentVersion`（例如 `res-<major>.<minor>.<build>`）。构建管线
不再根据 Git 提交数或其他版本控制系统修订号推导 `ContentVersion`。检测到的
Provider、修订号、分支、提交数与提交日期作为源码元数据保留在终态证据中：
`contentVersion` 表示资源版本，`effectiveIdentity.sourceRevision` 表示源修订号。

`PackageVersion` 默认继承 `ContentVersion`。只有当某个内容包独立维护版本号时，
才需要覆盖该内容包的版本。YooAsset 将覆盖值保存在
`YooAssetPackageProfile` 中；Addressables 将覆盖值保存在
`AddressablesBuildConfiguration` 中。终态构建结果清单会记录每个内容包
实际使用的版本。

相同字节与 Player 身份可以复用同一个 `ContentVersion`；不同字节或身份复用
同一版本会在发布阶段被拒绝。HybridCLR 发布基线只检查 Player 与 AOT 兼容性。
后续 UpdateBundle 的 `ContentVersion` 发生变化，不会单独导致基线校验失败。

Batch/Release 构建始终解析为 `BuildIdentityOrigin.ExplicitOverride`；退役的
`VersionControl` 来源无法再构造，终态 Result Manifest 的 `identityOrigin` 序列化值
会校验失败并 fail-closed。

非 Batch 的本地迭代构建（`Development`、`LocalReleasePreview`、
`LocalUpdatePreview`）使用保留哨兵号 `9000001`、`9000002`、`9000003`；
显式传入 `-pipelineContentVersion` 时优先于哨兵号，本地哨兵版本绝不可发布。
版本控制元数据不可用，但提供显式源码覆盖值时，必须传入
`-pipelineContentVersion`。

源码覆盖值可选。`-pipelineSourceProvider`、`-pipelineSourceRevision` 和
`-pipelineSourceBranch` 必须三项同时提供或全部省略。提供的值必须与检测到的
版本控制工作区一致。

CI Provider、构建 ID、构建号、内容基线版本和源码值会写入终态构建证据。
在 Unity 进程运行期间，这些值必须保持不变。

## Clean Workspace

Batch 和 Qualified Release 构建要求经过验证的 Clean Source Workspace。Preflight
读取当前 VCS Provider 的 Workspace Evidence；Git Provider 检查 tracked、
untracked、submodule 和 Git LFS 状态。

持久 Agent Workspace 可能保留被忽略的 Build Output、Baseline、Key Package 或
Transaction State。Release 需要空 Build State 时，使用 Clean Checkout 或新的
Output Root。

不得通过删除 Evidence 或修改 Result Manifest 绕过 Workspace Policy。

## Secret 输入

需要 Secret 的集成从 Unity 进程环境读取值。使用 CI Provider 的 Password 或
Credential Binding，把值只暴露给启动 Unity 的进程。

不得通过 Unity 命令行参数传递 Secret。不得把 Secret 写入 Profile、源码、日志、
Result Manifest 或提交到源码的 CI 参数。变量名称、校验规则和轮换流程由对应
集成 README 定义。

## CI 阶段职责

| 名称 | 职责 |
| --- | --- |
| Validation | 检查配置、源码状态、依赖和产物条件，决定构建是否继续或发布是否允许 |
| Build Evidence | 保存当前 Run 的 Result Manifest、日志、输入身份和 Step 状态，供发布检查和故障定位 |
| Artifact Staging | 把当前 Run 需要发布的产物复制到独立暂存目录，排除历史版本和临时缓存 |
| Publication | 把暂存产物写入外部存储，并在成功后更新 Channel 或其他客户端入口 |

Validation 产生通过或失败结论。Build Evidence 保存产生结论的事实，供发布检查
和故障定位。

## Artifact 发布

CI Job 只在构建状态成功时发布 Artifact。失败时发布会从持久 Workspace 上传旧文件。

Full Player 和 Update Bundle 使用不同规则：

| 输出集 | 必需内容 |
| --- | --- |
| Full Player | Player 可执行文件和数据目录、Provider Baseline 与 Metadata、已配置的 Provider Key Artifact、终态 Evidence |
| Update Bundle | HotUpdate Assembly、Provider AOT Metadata、构建后的内容、已配置的 Provider Key Artifact、终态 Evidence |

Update Bundle Rule 不得匹配 Player 输出目录。Artifact Rule 的 Source 使用
Checkout 相对路径，并为每类输出设置稳定目标目录。

## 发布目标验证

构建成功和外部发布是两次独立操作。CI 在上传前应验证目标端点和凭据；构建
Artifact 写入成功不能证明 Release Storage、Artifact Repository、CDN Origin
或网络共享可以接收新版本。

发布前检查：

- 公共内容与密钥等敏感产物使用不同的发布根。
- 凭据从 CI Secret Store 注入进程环境，不写入命令行、日志或文档。
- 使用唯一探测目录或对象验证认证和写入，完成后删除；`GET` 成功不能证明写入权限。
- 使用目标协议的原生写入、覆盖、读取和删除操作验证权限。
- 对文件共享或 UNC 路径，单独验证发布账号的目录 ACL。
- 内容对象使用不可变版本路径。内容、敏感产物上传成功后再更新 Channel 或其他
  客户端入口。

目标协议需要的认证、写入、覆盖、读取和删除操作由对应发布集成定义。协议状态码
和处理方式记录在该发布工具的文档中。

任一发布目标失败时，CI 不应更新 Channel。保留旧 Channel，修复目标配置后重跑
发布步骤。

## 发布检查

成功的 Result Manifest 只是发布校验的一项输入。发布前检查预期产物：

1. Terminal Result 中 `"succeeded": true`。
2. Result Manifest 中的 `partial` 为 `false`。
3. Player 或 Update 输出存在于请求路径。
4. Artifact Rule 声明的 Provider Baseline、AOT、内容、Key 和其他产物全部存在。
5. 当 Profile 使用 Dynamic Key 时，Player、Baseline、Update Output 和 Evidence
   中的 Provider Identity 与 Key ID 一致。
6. Workspace Health 未报告待恢复的 Transaction State。

Provider 专用 Artifact 名称和兼容性检查由对应集成 README 定义。

## 失败处理

退出码 `1` 表示构建失败。重试前读取终态 Evidence 和 Unity 日志。

退出码 `2` 表示 Result Evidence 无法写入或确认。保留 Workspace，并检查磁盘
容量、路径权限和 Evidence 目录。

退出码 `3` 表示另一个构建持有 Workspace Lease。等待 Owner，或打开
**Build > Pipeline > Workspace Health**。不要删除活动 Lease。

Execute Method 返回后 Unity 进程仍不退出时，检查 Runner 的自动退出设置。Batch
Mode 下的进程退出由管线负责。
