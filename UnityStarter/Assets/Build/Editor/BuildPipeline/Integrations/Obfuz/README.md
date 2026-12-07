# Obfuz Player Build Integration

[简体中文](README.SCH.md)

`ObfuzPlayerBuildExtensionConfiguration` selects an `ObfuzBuildPolicy` for a
Player build. Preflight combines the policy with the selected HotUpdate
provider, applies a run-scoped build plan, and restores Obfuz settings and key
files after the build.

The HotUpdate step handles HybridCLR or HybridCLR + Obfuz DLLs. The policy's
`HotUpdate Policy` validates which provider the build actually selected.

## Ownership

| Configuration | Responsibility |
| --- | --- |
| `ObfuzPlayerBuildExtensionConfiguration` | References one `ObfuzBuildPolicy` |
| `ObfuzBuildPolicy` | Player/HotUpdate scope, pass preset, release rules, provisioning |
| `ObfuzProvisioningProfile` | Environment variable names and activation rules |
| `ProjectSettings/Obfuz.asset` | Rules, assemblies, key paths, Encryption VM settings |

The Build module does not install Obfuz or generate the Encryption VM.

## Requirements

- Obfuz is installed and pinned in `Packages/manifest.json`.
- `ProjectSettings/Obfuz.asset` is saved.
- `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine` is compiled when
  Player or HotUpdate Obfuz is enabled.
- The VM source `SecretKey` and `OpCodeCount` headers match Obfuz settings.
- The project has its own `ObfuzBuildPolicy`.

## Authoring

1. Open the Player invocation.
2. Create or select a `PlayerBuildExtensionSelection`.
3. Add the **Obfuz** marker.
4. Assign the selection to the Player invocation.
5. Assign an `ObfuzBuildPolicy` to the marker.
6. Reference an `ObfuzProvisioningProfile` from the policy when environment
   provisioning is required.
7. Save the BuildData, selection, marker, policy, and Obfuz settings.

```mermaid
flowchart LR
    A["Player Invocation"] --> B["PlayerBuildExtensionSelection"]
    B --> C["Obfuz Marker"]
    C --> D["ObfuzBuildPolicy"]
    D --> E["Effective Build Plan"]
    E --> F["BuildPlayer"]
```

The marker must reference a policy. A HybridCLR + Obfuz HotUpdate step also
requires that policy, so preflight blocks Obfuz without one.

## Build policy

Create a policy with `Create > CycloneGames > Build > Obfuz > Build Policy`.

| Field | Purpose |
| --- | --- |
| `Policy ID` | Identity in logs and build evidence |
| `Player Obfuscation` | Enables Obfuz for Player assemblies |
| `HotUpdate Policy` | `Inherit`, `Required`, or `Forbidden` |
| `Pass Preset` | `VendorSettings`, `SymbolOnly`, `Standard`, or `Disabled` |
| `Provisioning Profile` | Optional environment-backed key provisioning |
| `Eligible For Release` | Allows a Release build to use the policy |
| `Allow Release Without Obfuscation` | Allows Release with Player or HotUpdate Obfuz disabled |

The pass preset overrides Obfuz passes, encryption levels, call proxy mode, and
control-flow thresholds for the build process. `VendorSettings` uses the pass
configuration saved in `ProjectSettings/Obfuz.asset`.

Recommended policies:

| Policy | Player | HotUpdate | Preset | Provisioning | Release |
| --- | --- | --- | --- | --- | --- |
| Development | Off | `Forbidden` | `Disabled` | None | Not allowed |
| Profiling | On | `Inherit` | `SymbolOnly` | None | Not allowed |
| Release | On | `Required` | `Standard` | Release profile | Allowed |

## Provisioning profile

Create a profile with
`Create > CycloneGames > Build > Obfuz > Provisioning Profile`, then reference
it from `ObfuzBuildPolicy.Provisioning Profile`.

The profile stores environment variable names:

| Field | Default |
| --- | --- |
| `Profile Id` | `release` |
| `Activation Environment Variable` | `OBFUZ_KEY_PROFILE` |
| `Activation Value` | `release` |
| `Static Secret Environment Variable` | `OBFUZ_STATIC_SECRET_SEED` |
| `Dynamic Secret Environment Variable` | `OBFUZ_DYNAMIC_SECRET_SEED` |
| `Require Dynamic Secret` | Off |

When activation matches and the plan needs Obfuz, the provisioner:

1. Replaces Obfuz secret seeds in memory.
2. Calls `GenerateSecretKeyFile`.
3. Imports the generated `.bytes` files.
4. Runs the complete build.
5. Restores Obfuz memory settings and the original key file bytes.

Key output directories, `.bytes` files, and adjacent `.meta` files must be
source-controlled. Missing files block the build instead of allowing
AssetDatabase repairs to modify the workspace.

## Generate seeds

Use different random seeds for Static and Dynamic scopes. This Windows
PowerShell 5.1 command generates 32 cryptographically random bytes:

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

Store the 64 hexadecimal characters directly in a password parameter. Do not
hash them again.

- TeamCity: Password parameter or secure token.
- Jenkins: Credentials Binding.
- Local builds: read from a secret store or password manager, then set the
  variable in the parent process that launches Unity.
- Never write seeds into the profile, Obfuz settings, source, command line,
  logs, or documentation.

## Local and CI builds

| Route | Secret source | Workspace |
| --- | --- | --- |
| Editor Development | Persisted development seed | Follows BuildData |
| Local Release Preview | Persisted development seed | Verified clean not required |
| Formal Release | Activated profile and required secrets | Verified clean required |
| Batch Mode | Same as the selected build purpose | Verified clean required |

CI should:

1. Restore Unity, packages, VM source, key directories, and `.meta` files.
2. Configure protected environment variables for the Release policy.
3. Start a Unity batch build in an ephemeral workspace.
4. Check the effective plan and key fingerprints in the log.

TeamCity:

| Parameter | Value |
| --- | --- |
| `env.OBFUZ_KEY_PROFILE` | `release` |
| `env.OBFUZ_STATIC_SECRET_SEED` | Password parameter or secure token |

Jenkins:

```groovy
withCredentials([
    string(
        credentialsId: "obfuz-static-secret-seed",
        variable: "OBFUZ_STATIC_SECRET_SEED"
    )
]) {
    // Start the Unity build here.
}
```

When dynamic scope is enabled, add `OBFUZ_DYNAMIC_SECRET_SEED` and enable
`Require Dynamic Secret`. Do not pass seeds as Unity command-line arguments.

## Lifecycle and logs

The provisioner applies the policy before the first invocation. The Player
environment guard verifies the effective enable value. Obfuz settings and key
files are restored after all steps finish.

The build log should contain:

```text
[Obfuz] Effective plan '<policy>'. PlayerObfuscation=<bool>,
HotUpdateObfuscation=<bool>, PassPreset=<preset>,
EligibleForRelease=<bool>, Provisioning=<environment|persisted|manual>.
StaticKeyFingerprint=<16-hex|none>, DynamicKeyFingerprint=<16-hex|none>.
```

Fingerprints are the first eight bytes of the runtime key SHA-256. The Player
bootstrap can emit the same value without exposing seeds.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Preflight reports a missing `ObfuzBuildPolicy` | Assign a policy to the Obfuz marker |
| Obfuz HotUpdate is blocked | Add an Obfuz marker and policy to the Player selection |
| Policy and HotUpdate provider disagree | Check `HotUpdate Policy` and the HotUpdate step |
| Release policy is rejected | Check `Eligible For Release` and the full Obfuz scope |
| Encryption VM is unavailable | Run `Obfuz > GenerateEncryptionVM` and wait for compilation |
| VM source does not match settings | Regenerate the VM, then rebuild Player and HotUpdate |
| Release secrets are missing | Set `OBFUZ_KEY_PROFILE` and the required secret variables |
| Enable still differs after provisioning | Verify that the Obfuz provisioner ran before the first step |
| Player fingerprint differs from the build | Verify that Player and HotUpdate came from the same build |
