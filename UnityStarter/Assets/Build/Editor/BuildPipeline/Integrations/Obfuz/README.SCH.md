# Obfuz 构建集成

[English](README.md) | 简体中文

`ObfuzPlayerBuildExtensionConfiguration` 为 Player Build 选择
`ObfuzBuildPolicy`，`HybridCLRObfuzBuildConfiguration` 为 HotUpdate Build
选择 Policy。Preflight 从任一来源解析 Policy，生成运行期 Build Plan，并在构建
结束后恢复 Obfuz Settings 和 Key 文件。

HotUpdate DLL 由独立的 HybridCLR 或 HybridCLR + Obfuz Step 处理。Policy 中的
`HotUpdate Policy` 用来校验实际选择的 Provider。HotUpdate-only Build 不需要
Player 构建节点。

## 职责边界

| 配置 | 负责内容 |
| --- | --- |
| `ObfuzPlayerBuildExtensionConfiguration` | 引用一份 `ObfuzBuildPolicy` |
| `HybridCLRObfuzBuildConfiguration` | 为 HybridCLR + Obfuz HotUpdate Provider 引用一份 `ObfuzBuildPolicy` |
| `ObfuzBuildPolicy` | Player/HotUpdate 范围、Pass Preset、Release 资格、Provisioning |
| `ObfuzProvisioningProfile` | 环境变量名和激活条件 |
| `ProjectSettings/Obfuz.asset` | Rule、显式混淆与 Passthrough Assembly 列表、Secret 输出路径、Encryption VM 设置 |

运行时程序集 `Build.Pipeline.Integrations.Obfuz.Runtime` 负责 Dynamic Key
Package 编解码和 Resolver。该程序集不引用 Obfuz Package 类型。项目 Adapter
传入 `ObfuzRuntimeBootstrap.InitializeDynamicSecret`，或提供其他
`Action<byte[]>` 安装回调。

Build 不负责生成 Encryption VM，也不安装 Obfuz Package。

## 热更程序集与混淆集合分离

热更成员集合与 Obfuz 混淆集合相互独立。启用的 `HybridCLRBuildConfiguration`
Assembly Output Groups 通过各自的 `HotUpdateAssemblySource` 解析完整的热更成员
集合。Obfuz 混淆集合只来自 `ProjectSettings/Obfuz.asset` 的
`assembliesToObfuscate`（开启 `Obfuscate Obfuz Runtime` 时还包括
`Obfuz.Runtime`）。构建不会把热更成员自动加入 `assembliesToObfuscate`，也不
修改 Obfuz Assembly 设置。

只有显式列入混淆集合的热更成员会被混淆。其余热更成员由 Obfuz4HybridCLR
原样输出，仍会进入暂存与 `HotUpdate.bytes`。未混淆但直接引用被混淆程序集的
活跃热更成员，必须显式登记在 `nonObfuscatedButReferencingObfuscatedAssemblies`；
缺少 Passthrough 条目时 Preflight 会报告成员与被引用程序集名称并失败关闭。
MethodBridge、Reverse PInvoke Wrapper 与 AOT Generic Reference 生成仍覆盖完整
热更成员集合，并按同一显式混淆集合选择被混淆或原始输入。

## 前置条件

- 已安装并在 `Packages/manifest.json` 中锁定 Obfuz Package。
- 已保存 `ProjectSettings/Obfuz.asset`。
- Player 或 HotUpdate 启用 Obfuz 时，已编译
  `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine`。
- VM Source 的 `SecretKey`、`OpCodeCount` Header 与当前 Obfuz Settings 一致。
- 项目已创建自己的 `ObfuzBuildPolicy`。

## 配置

### Player

1. 打开 Player 构建节点。
2. 创建或选择 `PlayerBuildExtensionSelection`。
3. 添加 **Obfuz** Marker。
4. 将 Selection 分配给 Player 构建节点。
5. 为 Marker 分配 `ObfuzBuildPolicy`。
6. 需要环境变量 Provisioning 时，在 Policy 中引用
   `ObfuzProvisioningProfile`。
7. 保存 Build Profile、Selection、Marker、Policy 和 Obfuz Settings。

### 无 Player 的 HotUpdate

1. 创建或选择 `HybridCLRObfuzBuildConfiguration`。
2. 在 **Obfuz Build Policy** 中分配 `ObfuzBuildPolicy`。
3. 将该配置分配给 `hot-update` 构建节点。
4. 保存配置资产和 Build Profile。

如果同一 Build 还选择了 Player Obfuz Extension，两个配置必须引用同一份
`ObfuzBuildPolicy` 资产。来源不一致，或 Obfuz 来源没有 Policy 时，Preflight
会失败。

```mermaid
flowchart LR
    A["Player 构建节点"] --> B["PlayerBuildExtensionSelection"]
    B --> C["Obfuz Marker"]
    C --> D["ObfuzBuildPolicy"]
    E["HybridCLR + Obfuz Configuration"] --> D
    D --> F["Effective Build Plan"]
```

Player 路径负责 Player 程序集混淆，HotUpdate 路径负责热更新 DLL 混淆。两个构建节点可以单独存在，也可以共同引用同一份 Policy。

## Build Policy

通过 `Create > CycloneGames > Build > Obfuz > Build Policy` 创建 Policy。

| 字段 | 作用 |
| --- | --- |
| `Policy ID` | 日志和 Build Evidence 中的标识 |
| `Player Obfuscation` | 是否混淆 Player 程序集 |
| `HotUpdate Policy` | `Inherit`、`Required` 或 `Forbidden` |
| `Pass Preset` | `VendorSettings`、`SymbolOnly`、`Standard` 或 `Disabled` |
| `Provisioning Profile` | 可选的 Key Provisioning Profile |
| `Dynamic-Key Package` | 项目相对路径下的 `.bin` 发布路径 |
| `Eligible For Release` | 是否允许 Release Build 使用该 Policy |
| `Allow Release Without Obfuscation` | 是否允许 Release 关闭 Player 或 HotUpdate Obfuz |

Pass Preset 在构建进程内覆盖 Obfuz Pass、加密等级、Call Proxy 和 Control Flow
阈值。`VendorSettings` 使用 `ProjectSettings/Obfuz.asset` 中的原始 Pass 配置。

字段组合示例：

| Policy | Player | HotUpdate | Preset | Provisioning | Release |
| --- | --- | --- | --- | --- | --- |
| Development | 关闭 | `Forbidden` | `Disabled` | 无 | 不允许 |
| Profiling | 开启 | `Inherit` | `SymbolOnly` | 无 | 不允许 |
| Release | 开启 | `Required` | `Standard` | Release Profile | 允许 |

## Provisioning Profile

通过 `Create > CycloneGames > Build > Obfuz > Provisioning Profile` 创建
Profile，然后将它引用到 `ObfuzBuildPolicy.Provisioning Profile`。

Profile 只保存环境变量名：

| 字段 | 默认值 |
| --- | --- |
| `Profile Id` | `release` |
| `Activation Environment Variable` | `OBFUZ_KEY_PROFILE` |
| `Activation Value` | `release` |
| `Static Secret Environment Variable` | `OBFUZ_STATIC_SECRET_SEED` |
| `Dynamic Secret Environment Variable` | `OBFUZ_DYNAMIC_SECRET_SEED` |
| `Require Dynamic Secret` | 关闭 |

激活值匹配且计划需要 Obfuz 时，Provisioner 会：

1. 在内存中替换 Obfuz Secret Seed。
2. 调用 `GenerateSecretKeyFile`。
3. 对 `Assets` 下的 Static Key 同步调用 `AssetDatabase.ImportAsset`；`Assets` 外的 Dynamic Key 不执行 AssetDatabase 导入。
4. 存在 Dynamic Assembly 时编码并暂存 Dynamic Key Package。
5. 执行完整 Build。
6. 恢复 Obfuz 内存设置和原始 Key 文件字节。

Static Key 必须位于 `Assets` 下、使用 `.bytes`，并与相邻 `.meta` 一起提交。
Dynamic Key 默认配置为 `.bytes`，但共享代码不强制该后缀。只有配置在 `Assets`
下的 Key 才需要相邻 `.meta`。

## Seed 生成

Static 和 Dynamic 必须使用不同的随机 Seed。Windows PowerShell 5.1 可生成
32 字节密码学随机数：

```powershell
$bytes = New-Object byte[] 32
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
try {
    $rng.GetBytes($bytes)
    ($bytes | ForEach-Object { $_.ToString("x2") }) -join ""
}
finally {
    $rng.Dispose()
}
```

将输出的 64 个十六进制字符直接写入密码参数，不要再次哈希。保存规则：

- TeamCity 使用 Password 参数或安全 Token。
- Jenkins 使用 Credentials Binding。
- 本地构建从 Secret Store 或密码管理器读取，并写入启动 Unity 的父进程环境。
- Seed 不写入 Profile、Obfuz Settings、源码、命令行、日志或文档。

## 本地与 CI

| 入口 | Secret 来源 | 工作区要求 |
| --- | --- | --- |
| Editor Development | 持久化开发 Seed | 遵循所选 Build Profile |
| Local Release Preview | 持久化开发 Seed | 不要求 Verified Clean |
| Local Update Preview | 持久化开发 Seed | 不要求 Verified Clean |
| Formal Release | Profile 激活值和必需 Secret | Verified Clean |
| Batch Mode | 与所选 Build Purpose 相同 | Verified Clean |

`Local Update Preview` 可从 Inspector 或菜单启动：

```text
Build Profile Inspector
  > Build Actions
  > Run Saved Recipe
  > Local Validation
  > Local Update Preview
```

```text
Build
  > Pipeline
  > Run Selected Recipe
  > Local Update Preview
```

选择没有 Player 节点、同时包含 Update 或 Content 节点的 Profile。该入口使用
持久化开发 Seed，不要求 Release 激活环境变量，输出到
`Build/LocalPreview/UpdateBundle`。当 HotUpdate 使用 Incremental 时，必须存在
兼容的 HybridCLR Release Baseline；该入口只消费 Baseline，不发布或覆盖它。
产物仅供本地验证，不能作为正式 Release。

CI 的通用流程：

1. 恢复 Unity、Packages、VM Source、Static Key 及其 `.meta`；本地持久化模式还要准备 Dynamic Key 文件。
2. 为 Release Policy 配置受保护环境变量。
3. 使用一次性工作区启动 Unity Batch Build。
4. 检查 Effective Plan 日志和 Key 指纹。

TeamCity：

| 参数 | 值 |
| --- | --- |
| `env.OBFUZ_KEY_PROFILE` | `release` |
| `env.OBFUZ_STATIC_SECRET_SEED` | Password 参数或安全 Token |

Jenkins：

```groovy
withCredentials([
    string(
        credentialsId: "obfuz-static-secret-seed",
        variable: "OBFUZ_STATIC_SECRET_SEED"
    )
]) {
    // 在这里启动 Unity Build。
}
```

动态 Scope 启用后，再添加
`OBFUZ_DYNAMIC_SECRET_SEED`，并在 Profile 中开启 `Require Dynamic Secret`。
不要通过 Unity 命令行参数传递 Seed。

## Dynamic Key Package

`ProjectSettings/Obfuz.asset` 的 `assembliesUsingDynamicSecretKeys` 保存使用
Dynamic 加密的程序集。该列表非空时，Policy 的 `Dynamic-Key Package` 路径必须
位于 `Assets`、`ProjectSettings`、`Packages` 和 `.buildpipeline` 之外，并使用
`.bin` 扩展名。

项目需要配置两个独立的项目相对路径：

```text
<secrets-root>/<dynamic-secret-file>
<packages-root>/DynamicKeyPackage.bin
```

路径由项目在 `ProjectSettings/Obfuz.asset` 和 `ObfuzBuildPolicy` 中配置。
共享模块不要求使用固定的目录名。项目应将原始 Dynamic Secret 文件放在
`Assets` 外，并确保项目 `.gitignore` 忽略该目录；不要提交原始 Key 文件。
项目的默认配置使用 `.bytes`。Shared Build 不限制 Dynamic Secret 的后缀，
`.bin`、`.key`、其他安全文件名和无后缀文件名都可使用。Static Key 固定使用
`.bytes`。Dynamic Secret 路径仍按可移植文件名规则校验，非法字符、Windows
保留设备名、首尾空格或句点、控制字符和 `.`/`..` 路径段都会被拒绝。

`<packages-root>/DynamicKeyPackage.bin` 是可分发的 Dynamic Key Package，不是
原始 Key 文件。

`ObfuzDynamicSecretKeyPackage.Create` 写入以下字段：

| 字段 | 内容 |
| --- | --- |
| Format | Magic Bytes、版本、保留标志 |
| Identity | Key ID、Target、Scripting Backend |
| Scope | 排序后的 Dynamic Assembly 名称 |
| Payload | 一个 1024 字节 Dynamic Key |
| Integrity | 覆盖 Metadata 和 Payload 的 SHA-256 |

Key ID 是 1024 字节 Key 的小写 SHA-256。Package 不包含 Seed、项目路径、URL
或日志文本。

`ObfuzDynamicKeyPackageTransaction` 将文件暂存在
`.buildpipeline/transactions/obfuz-dynamic-key-package`。Journal 只记录 Package
长度和 SHA-256。Build Pipeline 的发布屏障决定提交或回滚暂存
Package。`ObfuzDynamicKeyPackageRecoveryParticipant` 在正常 Build 开始前处理
中断事务。

运行时创建 `ObfuzDynamicSecretKeyResolver`，传入一个 Package Source、期望的
Key ID、Target、Backend、Assembly Scope 和安装回调。
`FileObfuzDynamicSecretKeyPackageSource` 读取本地 Package。
`UnityWebRequestObfuzDynamicSecretKeyPackageSource` 将保留的响应数据限制在
Resolver 上限内。

加载受保护程序集时使用 `InitializeAndLoadAsync`。Package 校验和 Key 安装都
成功后，Loader 回调才执行。Checksum、Identity、Size、Cancellation 或安装
失败都会在回调前停止。重复调用共享同一个实例初始化 Task。

## 生命周期与日志

Provisioner 在第一个构建节点前应用 Policy。选择 Player Step 时，Player
Environment Guard 随后校验 Effective Enable。全部 Step 完成后恢复 Obfuz
Settings 和 Key 文件。

构建日志应包含：

```text
[Obfuz] Effective plan '<policy>'. PlayerObfuscation=<bool>,
HotUpdateObfuscation=<bool>, PassPreset=<preset>,
EligibleForRelease=<bool>, Provisioning=<environment|persisted|manual>.
StaticKeyFingerprint=<16-hex|none>, DynamicKeyId=<64-hex|none>,
DynamicAssemblyCount=<count>.
```

Static 指纹是运行时 Key 的 SHA-256 前 8 字节。Dynamic Key ID 是完整的
SHA-256 Key 标识。两者都不输出 Key 字节。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Preflight 提示缺少 `ObfuzBuildPolicy` | 给 Obfuz Player Marker 或 HybridCLR + Obfuz Configuration 分配 Policy |
| HotUpdate-only Preflight 被阻止 | 在 `HybridCLRObfuzBuildConfiguration` 上分配 Policy |
| Player 与 HotUpdate Policy 不同 | 两个配置引用同一份 `ObfuzBuildPolicy` 资产 |
| Policy 与 HotUpdate Provider 不一致 | 检查 `HotUpdate Policy` 与 HotUpdate Step |
| Release Policy 被拒绝 | 检查 `Eligible For Release` 和完整混淆范围 |
| Encryption VM 不可用 | 执行 `Obfuz > GenerateEncryptionVM` 并等待编译 |
| VM Source 与 Settings 不一致 | 重新生成 VM，再构建 Player 和全部 HotUpdate |
| Release 缺少 Seed | 配置 `OBFUZ_KEY_PROFILE` 和所需 Secret 环境变量 |
| Dynamic Key Package 路径被拒绝 | 选择 Unity 管理目录之外的项目相对 `.bin` 路径 |
| Dynamic Key Package 校验失败 | 使用当前 Target、Backend、Key 和 Assembly Scope 重新生成 |
| 受保护程序集未加载 | 检查下载上限、Checksum、Key ID、Target、Backend 和 Assembly Scope |
| Resolver 返回缓存的失败结果 | 修正 Package 和期望 Identity 后创建新的 Resolver |
| Provisioner 后仍提示 Enable 不一致 | 检查首个 Step 前是否执行了 Obfuz Provisioner |
| Player 指纹与 Build 不同 | 检查是否使用了同一次构建的 Player 和 HotUpdate |
| HotUpdate DLL 被意外混淆 | 从 `ProjectSettings/Obfuz.asset` 的 `assembliesToObfuscate` 移除；热更成员身份不会自动加入混淆集合 |
| 未混淆 HotUpdate DLL 未出现在输出 | 确认它是活跃热更成员且不在 `assembliesToObfuscate`；Obfuz4HybridCLR 会复制未混淆热更成员 |
