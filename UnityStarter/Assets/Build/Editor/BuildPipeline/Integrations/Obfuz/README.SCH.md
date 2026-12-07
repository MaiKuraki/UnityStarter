# Obfuz Player 构建集成

[English](README.md)

`ObfuzPlayerBuildExtensionConfiguration` 为 Player Build 选择一份
`ObfuzBuildPolicy`。Preflight 根据 Policy 和当前 HotUpdate Provider 生成运行期
Build Plan，并在构建结束后恢复 Obfuz Settings 和 Key 文件。

HotUpdate DLL 由独立的 HybridCLR 或 HybridCLR + Obfuz Step 处理。Policy 中的
`HotUpdate Policy` 用来校验实际选择的 Provider。

## 职责边界

| 配置 | 负责内容 |
| --- | --- |
| `ObfuzPlayerBuildExtensionConfiguration` | 引用一份 `ObfuzBuildPolicy` |
| `ObfuzBuildPolicy` | Player/HotUpdate 范围、Pass Preset、Release 资格、Provisioning |
| `ObfuzProvisioningProfile` | 环境变量名和激活条件 |
| `ProjectSettings/Obfuz.asset` | Rule、Assembly、Secret 输出路径、Encryption VM 设置 |

Build 不负责生成 Encryption VM，也不安装 Obfuz Package。

## 前置条件

- 已安装并在 `Packages/manifest.json` 中锁定 Obfuz Package。
- 已保存 `ProjectSettings/Obfuz.asset`。
- Player 或 HotUpdate 启用 Obfuz 时，已编译
  `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine`。
- VM Source 的 `SecretKey`、`OpCodeCount` Header 与当前 Obfuz Settings 一致。
- 项目已创建自己的 `ObfuzBuildPolicy`。

## 配置 Player 构建

1. 打开 Player Invocation。
2. 创建或选择 `PlayerBuildExtensionSelection`。
3. 添加 **Obfuz** Marker。
4. 将 Selection 分配给 Player Invocation。
5. 为 Marker 分配 `ObfuzBuildPolicy`。
6. 需要环境变量 Provisioning 时，在 Policy 中引用
   `ObfuzProvisioningProfile`。
7. 保存 BuildData、Selection、Marker、Policy 和 Obfuz Settings。

```mermaid
flowchart LR
    A["Player Invocation"] --> B["PlayerBuildExtensionSelection"]
    B --> C["Obfuz Marker"]
    C --> D["ObfuzBuildPolicy"]
    D --> E["Effective Build Plan"]
    E --> F["BuildPlayer"]
```

Marker 必须引用 Policy。HybridCLR + Obfuz HotUpdate 也必须存在这份 Policy；
否则 Preflight 会阻止构建。

## Build Policy

通过 `Create > CycloneGames > Build > Obfuz > Build Policy` 创建 Policy。

| 字段 | 作用 |
| --- | --- |
| `Policy ID` | 日志和 Build Evidence 中的标识 |
| `Player Obfuscation` | 是否混淆 Player 程序集 |
| `HotUpdate Policy` | `Inherit`、`Required` 或 `Forbidden` |
| `Pass Preset` | `VendorSettings`、`SymbolOnly`、`Standard` 或 `Disabled` |
| `Provisioning Profile` | 可选的 Key Provisioning Profile |
| `Eligible For Release` | 是否允许 Release Build 使用该 Policy |
| `Allow Release Without Obfuscation` | 是否允许 Release 关闭 Player 或 HotUpdate Obfuz |

Pass Preset 在构建进程内覆盖 Obfuz Pass、加密等级、Call Proxy 和 Control Flow
阈值。`VendorSettings` 使用 `ProjectSettings/Obfuz.asset` 中的原始 Pass 配置。

推荐策略：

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
3. 同步导入生成的 `.bytes` 文件。
4. 执行完整 Build。
5. 恢复 Obfuz 内存设置和原始 Key 文件字节。

Key 输出目录、`.bytes` 文件和相邻 `.meta` 必须已在版本控制中。缺少文件时会
直接阻止构建，避免 AssetDatabase 自动修复工作区。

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
| Editor Development | 持久化开发 Seed | 遵循所选 BuildData |
| Local Release Preview | 持久化开发 Seed | 不要求 Verified Clean |
| Formal Release | Profile 激活值和必需 Secret | Verified Clean |
| Batch Mode | 与所选 Build Purpose 相同 | Verified Clean |

CI 的通用流程：

1. 恢复 Unity、Packages、VM Source、Key 目录及其 `.meta`。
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

## 生命周期与日志

Provisioner 在第一个 Invocation 前应用 Policy。Player Environment Guard 随后
校验 Effective Enable。全部 Step 完成后恢复 Obfuz Settings 和 Key 文件。

构建日志应包含：

```text
[Obfuz] Effective plan '<policy>'. PlayerObfuscation=<bool>,
HotUpdateObfuscation=<bool>, PassPreset=<preset>,
EligibleForRelease=<bool>, Provisioning=<environment|persisted|manual>.
StaticKeyFingerprint=<16-hex|none>, DynamicKeyFingerprint=<16-hex|none>.
```

指纹是运行时 Key 的 SHA-256 前 8 字节。Player Bootstrap 使用相同算法输出
指纹，即可核对 Build 与运行时 Key，不需要输出 Seed。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Preflight 提示缺少 `ObfuzBuildPolicy` | 给 Obfuz Marker 分配 Policy |
| HotUpdate 使用 Obfuz 但 Build 被阻止 | 在 Player Selection 中添加 Obfuz Marker 和 Policy |
| Policy 与 HotUpdate Provider 不一致 | 检查 `HotUpdate Policy` 与 HotUpdate Step |
| Release Policy 被拒绝 | 检查 `Eligible For Release` 和完整混淆范围 |
| Encryption VM 不可用 | 执行 `Obfuz > GenerateEncryptionVM` 并等待编译 |
| VM Source 与 Settings 不一致 | 重新生成 VM，再构建 Player 和全部 HotUpdate |
| Release 缺少 Seed | 配置 `OBFUZ_KEY_PROFILE` 和所需 Secret 环境变量 |
| Provisioner 后仍提示 Enable 不一致 | 检查首个 Step 前是否执行了 Obfuz Provisioner |
| Player 指纹与 Build 不同 | 检查是否使用了同一次构建的 Player 和 HotUpdate |
