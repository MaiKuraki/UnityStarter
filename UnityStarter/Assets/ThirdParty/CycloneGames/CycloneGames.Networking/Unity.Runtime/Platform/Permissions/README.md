# Network host permissions

English | [简体中文](README.SCH.md) | [Networking package](../../../README.md)

This folder provides Unity-facing helpers for LAN listen-server readiness. The API is independent of Mirror, Mirage, LiteNetLib, or a custom transport.

## Features and boundaries

- Report whether the current platform can reasonably host a LAN listen server.
- Request a Windows Defender Firewall inbound rule in the Windows Editor and standalone Player.
- Verify Windows firewall state asynchronously with UniTask and `CancellationToken`.
- List local IPv4 candidates for LAN room UI.
- Provide a `MonoBehaviour` probe and Editor diagnostics window.

The helpers do not configure routers, NAT, Wi-Fi permissions, or platform distribution policy. A successful firewall request does not prove that a peer can connect.

## Installation

Add an asmdef reference to `CycloneGames.Networking.Platform.Permissions`. The assembly requires `UniTask` and `CycloneGames.Logging.Core` and is auto-referenced by default.

## Quick start

Runtime permission check:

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

## Core concepts

| Type | Responsibility |
| --- | --- |
| `INetworkHostPermissionService` | Runtime permission contract |
| `NetworkHostPermissionServiceFactory` | Creates the platform default service |
| `WindowsNetworkHostPermissionService` | Requests and verifies Windows firewall state |
| `StaticNetworkHostPermissionService` | Returns guidance where automated changes are unavailable |
| `NetworkLocalAddressUtility` | Collects LAN IPv4 candidates |
| `NetworkHostPermissionProbe` | Optional scene or menu integration |

Windows supports automated requests. macOS and Linux use system-managed firewall behavior. Android and iOS depend on platform permissions and network policy. WebGL cannot host a normal LAN listen server.

## First workflow

On Windows, request the rule and then verify it without blocking the main thread:

```csharp
NetworkHostPermissionCheckResult verified =
    await service.RefreshStatusAsync(7777, NetworkTransportProtocol.Udp, ct);

if (verified.IsVerified && !verified.RequiresSystemConfiguration)
{
    // The local rule is present. Listener, routing, and peer reachability still need a connection test.
}
```

Enumerate local addresses for room UI:

```csharp
using System.Collections.Generic;
using CycloneGames.Networking.Platform;

List<string> addresses = new List<string>();
NetworkLocalAddressUtility.GetLanIPv4Addresses(addresses);
```

## Lifecycle and threading

`NetworkHostPermissionServiceFactory` stores no global mutable state. Inject a custom `INetworkHostPermissionService` into `NetworkHostPermissionProbe` when a platform needs native permission handling.

The service does not write `ProjectSettings`, `PlayerPrefs`, `EditorPrefs`, save files, or hidden global state. On Windows, an approved request creates or replaces an operating-system firewall rule named from the prefix, protocol, and port.

## Diagnostics and limits

`Launched` only means the operating-system request started. Check `RefreshStatusAsync` for verified rule state. A verified local rule still does not prove router forwarding, listener state, backend reachability, or peer connectivity.

## Validation

1. Open `Tools/CycloneGames/Networking/LAN Host Permission`.
2. Select the transport protocol and port.
3. Confirm Windows reports a rule after approval and verification.
4. Connect from another machine on the same LAN.
5. Build a Windows standalone Player and repeat the request so the rule targets the Player executable.

## Documentation

- [Networking package](../../../README.md)
- [Runtime contracts](../../../Documentation~/RuntimeContracts.md)
