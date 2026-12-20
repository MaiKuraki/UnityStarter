# Network host permissions

[English](README.md) | 简体中文 | [Networking 包](../../../README.SCH.md)

本目录提供 Unity Runtime 使用的 LAN listen-server 就绪判断工具。API 与 Mirror、Mirage、LiteNetLib 或自定义 transport 无关。

## 功能与边界

- 判断当前平台是否适合作为 LAN listen server。
- 在 Windows Editor 与 standalone Player 中请求 Windows Defender Firewall 入站规则。
- 使用 UniTask 与 `CancellationToken` 异步校验 Windows 防火墙状态。
- 枚举 LAN room UI 可展示的本地 IPv4 地址。
- 提供 `MonoBehaviour` probe 与 Editor 诊断窗口。

这些 helper 不配置 router、NAT、Wi-Fi 权限或平台分发策略。Firewall request 成功也不证明 peer 能建立连接。

## 安装与依赖

添加 `CycloneGames.Networking.Platform.Permissions` asmdef 引用。该 assembly 依赖 `UniTask` 与 `CycloneGames.Logging.Core`，默认自动引用。

## 快速开始

Runtime 权限检查：

```csharp
using CycloneGames.Networking.Platform;

INetworkHostPermissionService service =
    NetworkHostPermissionServiceFactory.CreateDefault("My Game LAN Host");

NetworkHostPermissionCheckResult status =
    service.GetStatus(7777, NetworkTransportProtocol.Udp);

if (status.CanRequestAutomatically)
{
    NetworkHostPermissionRequestResult request =
        service.RequestSystemConfiguration(7777, NetworkTransportProtocol.Udp);
    // Launched means the OS request started. Verify the live rule separately.
}
```

## 核心概念

| 类型 | 职责 |
| --- | --- |
| `INetworkHostPermissionService` | Runtime 权限契约 |
| `NetworkHostPermissionServiceFactory` | 创建平台默认 service |
| `WindowsNetworkHostPermissionService` | 请求并校验 Windows firewall 状态 |
| `StaticNetworkHostPermissionService` | 无法自动修改系统配置时返回说明 |
| `NetworkLocalAddressUtility` | 收集 LAN IPv4 候选地址 |
| `NetworkHostPermissionProbe` | 可选的 scene 或 menu 集成组件 |

Windows 支持自动请求。macOS 与 Linux 使用系统管理的 firewall 行为。Android 与 iOS 取决于平台权限和网络策略。WebGL 不能作为普通 LAN listen server。

## 第一个工作流

Windows 上请求规则后，不阻塞主线程地校验：

```csharp
NetworkHostPermissionCheckResult verified =
    await service.RefreshStatusAsync(7777, NetworkTransportProtocol.Udp, ct);

if (verified.IsVerified && !verified.RequiresSystemConfiguration)
{
    // The local rule is present. Listener, routing, and peer reachability still need a connection test.
}
```

为 room UI 枚举本地地址：

```csharp
using System.Collections.Generic;
using CycloneGames.Networking.Platform;

List<string> addresses = new List<string>();
NetworkLocalAddressUtility.GetLanIPv4Addresses(addresses);
```

## 生命周期与线程

`NetworkHostPermissionServiceFactory` 不保存全局可变状态。平台需要原生权限流程时，将自定义 `INetworkHostPermissionService` 注入 `NetworkHostPermissionProbe`。

Service 不写 `ProjectSettings`、`PlayerPrefs`、`EditorPrefs`、save file 或隐藏全局状态。Windows 上获得批准的请求会创建或替换一条操作系统 firewall 规则，名称由 prefix、protocol 和 port 组成。

## 诊断与限制

`Launched` 只表示操作系统请求已启动。实际状态要通过 `RefreshStatusAsync` 确认。本地规则通过也不证明 router forwarding、listener 状态、backend 可达性或 peer 连通性。

## 验证

1. 打开 `Tools/CycloneGames/Networking/LAN Host Permission`。
2. 选择实际 transport 使用的 protocol 和 port。
3. 确认批准后 Windows 能校验到规则。
4. 从同一 LAN 的另一台机器连接。
5. 构建 Windows standalone Player 后重复请求，使规则指向 Player executable。

## 文档

- [Networking 包](../../../README.SCH.md)
- [Runtime 契约](../../../Documentation~/RuntimeContracts.SCH.md)
