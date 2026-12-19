# Obfuz Build Integration

English | [简体中文](README.SCH.md)

`ObfuzPlayerBuildExtensionConfiguration` selects an `ObfuzBuildPolicy` for a
Player build. `HybridCLRObfuzBuildConfiguration` selects the policy for a
HotUpdate build. Preflight resolves either source, applies a run-scoped build
plan, and restores Obfuz settings and key files after the build.

The HotUpdate step handles HybridCLR or HybridCLR + Obfuz DLLs. The policy's
`HotUpdate Policy` validates the provider that the build selected. A
HotUpdate-only build does not require a Player invocation.

## Ownership

| Configuration | Responsibility |
| --- | --- |
| `ObfuzPlayerBuildExtensionConfiguration` | References one `ObfuzBuildPolicy` |
| `HybridCLRObfuzBuildConfiguration` | References one `ObfuzBuildPolicy` for the combined HotUpdate provider |
| `ObfuzBuildPolicy` | Player/HotUpdate scope, pass preset, release rules, provisioning |
| `ObfuzProvisioningProfile` | Environment variable names and activation rules |
| `ProjectSettings/Obfuz.asset` | Rules, explicit obfuscation and passthrough assembly lists, key paths, Encryption VM settings |

The runtime assembly `Build.Pipeline.Integrations.Obfuz.Runtime` owns the
dynamic-key package codec and resolver. It does not reference Obfuz package
types. A project adapter supplies `ObfuzRuntimeBootstrap.InitializeDynamicSecret`
or another implementation of the `Action<byte[]>` installation callback.

The Build module does not install Obfuz or generate the Encryption VM.

## Hot-update assembly separation

Hot-update membership and Obfuz obfuscation are separate sets. Active
`HybridCLRBuildConfiguration` assembly output groups resolve the complete
hot-update member set from their `HotUpdateAssemblySource` assets. The Obfuz
obfuscation set comes only from `ProjectSettings/Obfuz.asset`
(`assembliesToObfuscate`, plus `Obfuz.Runtime` when `Obfuscate Obfuz Runtime`
is enabled). The build never adds hot-update members to
`assembliesToObfuscate` and does not mutate Obfuz assembly settings.

Only hot-update members explicitly listed in that set are obfuscated. Other
members are emitted unobfuscated by Obfuz4HybridCLR and still enter staging and
`HotUpdate.bytes`. A hot-update member that is not obfuscated but directly
references an obfuscated assembly must be explicitly listed in
`nonObfuscatedButReferencingObfuscatedAssemblies`; preflight fails closed with
the member and referenced assembly names when the passthrough entry is missing.
MethodBridge, Reverse PInvoke Wrapper, and AOT Generic Reference generation
still cover the complete hot-update member set, selecting obfuscated or raw
inputs by the same explicit obfuscation set.

## Requirements

- Obfuz is installed and pinned in `Packages/manifest.json`.
- `ProjectSettings/Obfuz.asset` is saved.
- `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine` is compiled when
  Player or HotUpdate Obfuz is enabled.
- The VM source `SecretKey` and `OpCodeCount` headers match Obfuz settings.
- The project has its own `ObfuzBuildPolicy`.

## Authoring

### Player

1. Open the Player invocation.
2. Create or select a `PlayerBuildExtensionSelection`.
3. Add the **Obfuz** marker.
4. Assign the selection to the Player invocation.
5. Assign an `ObfuzBuildPolicy` to the marker.
6. Reference an `ObfuzProvisioningProfile` from the policy when environment
   provisioning is required.
7. Save the Build Profile, selection, marker, policy, and Obfuz settings.

### HotUpdate without a Player invocation

1. Select or create a `HybridCLRObfuzBuildConfiguration`.
2. Assign the `ObfuzBuildPolicy` in **Obfuz Build Policy**.
3. Assign the configuration to the `hot-update` invocation.
4. Save the asset and Build Profile.

When the build also selects the Player Obfuz extension, both configurations
must reference the same `ObfuzBuildPolicy` asset. Preflight fails when the two
sources differ or when an Obfuz source has no policy.

```mermaid
flowchart LR
    A["Player Invocation"] --> B["PlayerBuildExtensionSelection"]
    B --> C["Obfuz Marker"]
    C --> D["ObfuzBuildPolicy"]
    E["HybridCLR + Obfuz Configuration"] --> D
    D --> F["Effective Build Plan"]
```

The Player path applies Player assembly obfuscation. The HotUpdate path
obfuscates HotUpdate DLLs. Either path can resolve the policy without the other
invocation.

## Build policy

Create a policy with `Create > CycloneGames > Build > Obfuz > Build Policy`.

| Field | Purpose |
| --- | --- |
| `Policy ID` | Identity in logs and build evidence |
| `Player Obfuscation` | Enables Obfuz for Player assemblies |
| `HotUpdate Policy` | `Inherit`, `Required`, or `Forbidden` |
| `Pass Preset` | `VendorSettings`, `SymbolOnly`, `Standard`, or `Disabled` |
| `Provisioning Profile` | Optional environment-backed key provisioning |
| `Dynamic-Key Package` | Project-relative `.bin` publication path |
| `Eligible For Release` | Allows a Release build to use the policy |
| `Allow Release Without Obfuscation` | Allows Release with Player or HotUpdate Obfuz disabled |

The pass preset overrides Obfuz passes, encryption levels, call proxy mode, and
control-flow thresholds for the build process. `VendorSettings` uses the pass
configuration saved in `ProjectSettings/Obfuz.asset`.

Policy field examples:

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
3. Calls `AssetDatabase.ImportAsset` for the Static Key below `Assets`; a Dynamic Key outside `Assets` is not imported by AssetDatabase.
4. Encodes and stages the dynamic-key package when dynamic assemblies exist.
5. Runs the complete build.
6. Restores Obfuz memory settings and the original key file bytes.

The Static Key must be below `Assets`, use `.bytes`, and be committed with its
adjacent `.meta` file. Dynamic Key paths use `.bytes` by default, but the shared
code does not require that suffix. Only keys located below `Assets` require an
adjacent `.meta` file.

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
| Editor Development | Persisted development seed | Follows the Build Profile |
| Local Release Preview | Persisted development seed | Verified clean not required |
| Local Update Preview | Persisted development seed | Verified clean not required |
| Formal Release | Activated profile and required secrets | Verified clean required |
| Batch Mode | Same as the selected build purpose | Verified clean required |

`Local Update Preview` is available from the Inspector or menu:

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

Select a profile with no Player invocation and at least one Update or Content
invocation. This entry uses persisted development seeds, does not require
Release activation variables, and writes below
`Build/LocalPreview/UpdateBundle`. Incremental HotUpdate requires a compatible
HybridCLR Release Baseline. The entry consumes that Baseline and never publishes
or replaces it. Its output is local-only and is not a formal Release.

CI should:

1. Restore Unity, packages, VM source, the Static Key and its `.meta` file. For persisted local builds, also prepare the Dynamic Key file.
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

## Dynamic-key package

`ProjectSettings/Obfuz.asset` lists assemblies that use dynamic encryption in
`assembliesUsingDynamicSecretKeys`. When that list is not empty, the policy's
`Dynamic-Key Package` path must be outside `Assets`, `ProjectSettings`,
`Packages`, and `.buildpipeline`. The path uses the `.bin` extension.

Each project must configure two project-relative paths:

```text
<secrets-root>/<dynamic-secret-file>
<packages-root>/DynamicKeyPackage.bin
```

The project configures these paths in `ProjectSettings/Obfuz.asset` and
`ObfuzBuildPolicy`. The shared module does not require fixed directory names.
Keep the raw Dynamic Secret file outside `Assets` and exclude its directory in
the project `.gitignore`. Do not commit the raw key file. The project default
uses `.bytes`. Shared Build does not constrain the Dynamic Secret suffix:
`.bin`, `.key`, other safe file names, and extensionless names are supported.
The Static Key continues to use `.bytes`. Dynamic Secret paths still use the
portable file-name rules; invalid characters, Windows reserved device names,
leading or trailing spaces or periods, control characters, and `.`/`..` path
segments are rejected.

`<packages-root>/DynamicKeyPackage.bin` is the distributable Dynamic Key
Package, not the raw key file.

`ObfuzDynamicSecretKeyPackage.Create` encodes:

| Field | Content |
| --- | --- |
| Format | Magic bytes, version, reserved flags |
| Identity | Key ID, target, scripting backend |
| Scope | Sorted dynamic assembly names |
| Payload | One 1024-byte dynamic key |
| Integrity | SHA-256 over metadata and payload |

The key ID is the lowercase SHA-256 of the 1024-byte key. The package never
contains seeds, project paths, URLs, or log text.

`ObfuzDynamicKeyPackageTransaction` stages the file below
`.buildpipeline/transactions/obfuz-dynamic-key-package`. It records only package
length and SHA-256 in its journal. The Build Pipeline Publication Barrier
decides whether to commit or roll back the staged package.
`ObfuzDynamicKeyPackageRecoveryParticipant` resolves an interrupted transaction
before normal build work starts.

At runtime, create `ObfuzDynamicSecretKeyResolver` with one package source, the
expected key ID, target, backend, assembly scope, and installation callback.
`FileObfuzDynamicSecretKeyPackageSource` reads local packages.
`UnityWebRequestObfuzDynamicSecretKeyPackageSource` bounds retained response
data to the resolver budget.

Use `InitializeAndLoadAsync` for protected assemblies. The loader callback runs
only after package validation and key installation succeed. Failed checksum,
identity, size, cancellation, or installation stops before the callback.
Repeated calls share one instance initialization task.

## Lifecycle and logs

The provisioner applies the policy before the first invocation. When a Player
step is selected, the Player environment guard verifies the effective enable
value. Obfuz settings and key files are restored after all steps finish.

The build log should contain:

```text
[Obfuz] Effective plan '<policy>'. PlayerObfuscation=<bool>,
HotUpdateObfuscation=<bool>, PassPreset=<preset>,
EligibleForRelease=<bool>, Provisioning=<environment|persisted|manual>.
StaticKeyFingerprint=<16-hex|none>, DynamicKeyId=<64-hex|none>,
DynamicAssemblyCount=<count>.
```

The static fingerprint is the first eight bytes of the runtime key SHA-256.
The dynamic key ID is the complete SHA-256 key identity. Neither value exposes
the key bytes.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Preflight reports a missing `ObfuzBuildPolicy` | Assign a policy to the Obfuz Player marker or the HybridCLR + Obfuz configuration |
| HotUpdate-only preflight is blocked | Assign the policy on `HybridCLRObfuzBuildConfiguration` |
| Player and HotUpdate policies differ | Reference the same `ObfuzBuildPolicy` asset from both configurations |
| Policy and HotUpdate provider disagree | Check `HotUpdate Policy` and the HotUpdate step |
| Release policy is rejected | Check `Eligible For Release` and the full Obfuz scope |
| Encryption VM is unavailable | Run `Obfuz > GenerateEncryptionVM` and wait for compilation |
| VM source does not match settings | Regenerate the VM, then rebuild Player and HotUpdate |
| Release secrets are missing | Set `OBFUZ_KEY_PROFILE` and the required secret variables |
| Dynamic-key package path is rejected | Select a project-relative `.bin` path outside Unity-owned directories |
| Dynamic-key package validation fails | Regenerate the package from the current target, backend, key, and assembly scope |
| Protected assembly does not load | Check the download byte budget, checksum, key ID, target, backend, and assembly scope |
| Resolver returns a cached failure | Create a new resolver only after the package and expected identity inputs are corrected |
| Enable still differs after provisioning | Verify that the Obfuz provisioner ran before the first step |
| Player fingerprint differs from the build | Verify that Player and HotUpdate came from the same build |
| Hot-update DLL was obfuscated unexpectedly | Remove it from `ProjectSettings/Obfuz.asset` `assembliesToObfuscate`; hot-update membership does not add it |
| Unobfuscated hot-update DLL is missing from output | Verify it is an active hot-update member and not listed in `assembliesToObfuscate`; Obfuz4HybridCLR copies non-obfuscated hot-update members |
