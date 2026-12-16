# Build Pipeline CI

English | [简体中文](CI.SCH.md)

Use this guide to run the Unity build pipeline from a local command or a CI
runner. The batch CI contract is the public
`BuildEntryPoints.RunCommandLine` method. A project or CI provider can wrap that
method, but the wrapper must keep the same profile, exit-code, evidence, and
publication rules.

## Process contract

Unity starts in batch mode and loads the target Unity project. Pass one
persistent Build Profile below `Assets/`, the requested Unity target, and the
project build options.

The entry point calls `EditorApplication.Exit` in batch mode. Do not add
`-quit`. A CI runner that automatically adds `-quit` must disable that option.
The pipeline returns the process exit code documented in
[README.md](README.md#outputs-and-evidence).

When the project contains more than one Build Profile, pass
`-pipelineProfile` explicitly. The resolver rejects an interactive or batch run
that cannot identify one profile.

## Direct command

Use the complete process command when the CI job step starts Unity directly:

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

Replace the target and profile values with the values owned by the consuming
project. The command must not include `-quit`.

## TeamCity Unity runner

The TeamCity Unity runner launches Unity and supplies the process arguments.
Configure the runner fields. Do not paste the complete direct command into its
additional-arguments field.

| Runner field | Configuration |
| --- | --- |
| Project path | The Unity project directory inside the checkout |
| Execute method | `Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine` |
| Build target | The requested Unity target, for example `StandaloneWindows64` |
| Do not initialize the graphics device | Enabled |
| Do not quit the Unity Editor after other commands have finished executing | Enabled |

Use only the pipeline-owned arguments in the runner's command-line field:

```text
-pipelineProfile "<Assets/Settings/Build/Release_FullPlayer.asset>" -pipelineScriptingBackend IL2CPP -pipelineCiProvider TeamCity -pipelineCiRunId "%teamcity.build.id%" -pipelineBuildNumber "%build.counter%" -pipelineContentVersion "<resource-version>"
```

Do not repeat runner-owned arguments such as `-batchmode`, `-projectPath`,
`-buildTarget`, `-executeMethod`, `-nographics`, or `-logFile`. Use a custom log
path only when the runner requires one.

### Artifact paths

TeamCity resolves artifact sources relative to the build checkout directory.
Listed paths are included by default; do not prefix them with a bare `+`. Use
`+:` and `-:` only when one configuration combines include and exclude rules.

The right side of `=>` is a target directory. If the source is one file, name
the target directory and let TeamCity preserve the source file name:

```text
<FILE_PATH> => <ARTIFACT_ROOT>/<CATEGORY>
```

Keep accumulated build history outside the artifact. Stage the current run's
evidence into a dedicated directory, then publish that directory:

```text
<STAGED_EVIDENCE_GLOB> => <ARTIFACT_ROOT>/evidence
```

If an artifact contains key material or another secret, do not publish it as an
ordinary build attachment. TeamCity
[roles and permissions](https://www.jetbrains.com/help/teamcity/managing-roles-and-permissions.html)
are assigned by project and inherited by subprojects. Members who can view a
build result can download its files from the Artifacts tab. Review project-group
and inherited parent-project permissions before publishing. The ordinary
development project group should not have view access to that build result;
keep sensitive files in a controlled secret store or another access-restricted
publication path.

## Jenkins pipeline template

This is a reference template for a Windows Jenkins agent. Run it on the target
agent before adopting it as a project preset.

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

Add one `string` binding for each environment variable required by the enabled
integrations. Set the agent label, Unity path, project folder, profile, target,
credential IDs, and artifact globs for the consuming project. Do not add `-quit`.

## GitLab CI template

This is a reference template for a Windows Shell runner configured to execute
PowerShell. Run it on the target runner before adopting it as a project preset.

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

Define the integration environment variables as protected and masked CI/CD
variables. Set the runner tags, Unity path, project folder, profile, target, and
artifact paths for the consuming project. Do not add `-quit`.

## Project CI adapters

A project may keep a thin adapter that maps project profile names, validates
project-specific secret inputs before Unity starts, supplies an optional local
default log path, and preserves the Unity process exit code.

The adapter may read machine-specific values from CI parameters or environment
variables. The Unity editor path, checkout root, output root, and log path belong
to the execution environment. The adapter must not hard-code a developer machine
path.

Project adapters stay in the consuming project repository. They must call the
shared entry point and must not execute build steps themselves. Project profile
names, product identifiers, capability IDs, project secret bindings, and
platform policy do not belong in this shared guide or in UnityStarter project
assets.

## Profile selection

Keep full Player and update build recipes in separate build profiles:

| Build recipe | Required outputs |
| --- | --- |
| Full Player | HotUpdate, content, Player, Release baseline |
| HotUpdate | HotUpdate only |
| Content | Atlas, validation, and asset content |
| Update Bundle | HotUpdate and content, without Player |

An update or content profile must not contain an enabled Player invocation. If
content shares an ordered dependency with HotUpdate, use `IfSelected`. A
`Required` edge pulls HotUpdate into a content-only run.

Use the same profile family and compatible provider configuration for a Full
Player and its later update. Provider-specific baseline rules are owned by the
matching integration README.

## CI parameters and content versions

Provide `-pipelineCiProvider` and `-pipelineCiRunId` together. Supply
`-pipelineBuildNumber` when the CI system owns the native build number.

`-pipelineBuildNumber` identifies the CI build. It does not change
`ContentVersion` or `PackageVersion`.

Batch-mode and Release builds require an explicit `-pipelineContentVersion`
allocated by CI as an immutable resource version (for example
`res-<major>.<minor>.<build>`). The pipeline no longer derives `ContentVersion`
from Git commit count or other VCS revisions. Detected provider metadata
(provider, revision, branch, commit count, commit date) stays in the terminal
evidence as source metadata: `contentVersion` is the resource version and
`effectiveIdentity.sourceRevision` is the source revision.

`PackageVersion` defaults to `ContentVersion`. Configure a per-package override
only when that content set has its own release cadence. YooAsset stores the
override on `YooAssetPackageProfile`; Addressables stores it on
`AddressablesBuildConfiguration`. The terminal Result Manifest records the
actual version for every content result.

Reusing one `ContentVersion` for the same bytes and Player identity is allowed;
reusing it for different bytes or identity is rejected by publication. The
HybridCLR Release Baseline checks Player and AOT compatibility. It does not
reject a later UpdateBundle because `ContentVersion` changed.

Batch-mode and Release builds always resolve
`BuildIdentityOrigin.ExplicitOverride`; the retired `VersionControl` origin
cannot be constructed, and terminal Result Manifest `identityOrigin` values are
validated fail-closed.

Interactive local iterations (non-batch `Development`,
`LocalReleasePreview`, and `LocalUpdatePreview`) use reserved sentinels
`9000001`, `9000002`, and `9000003`. An explicit `-pipelineContentVersion`
wins over the sentinel; local sentinel versions must never be published.
If VCS metadata is unavailable but explicit source overrides are supplied,
`-pipelineContentVersion` is required.

Source overrides are optional. Supply `-pipelineSourceProvider`,
`-pipelineSourceRevision`, and `-pipelineSourceBranch` together, or omit all
three. Values supplied together must agree with the detected VCS workspace.

CI provider, run ID, build number, content version, and source values are
written to terminal evidence. Keep them stable for the entire Unity process.

## Clean workspace

Batch and qualified Release builds require a verified-clean source workspace.
Preflight reads workspace evidence from the active VCS provider. The Git
provider checks tracked files, untracked files, submodules, and Git LFS state.

A persistent agent workspace can retain ignored build output, baselines, key
packages, or transaction state. Use a clean checkout or a new output root when a
Release requires empty build state.

Do not bypass the workspace policy by deleting evidence or editing a result
manifest.

## Secret inputs

Integrations that require secrets read them from the Unity process environment.
Use the CI provider's password or credential-binding facility and expose the
values only to the process that starts Unity.

Do not pass secret values as Unity command-line arguments. Do not write them to
a profile, source file, log, result manifest, or committed CI parameter.
Integration README files own the exact variable names, validation rules, and
rotation procedure.

## CI stage responsibilities

| Name | Responsibility |
| --- | --- |
| Validation | Checks configuration, workspace state, dependencies, and artifact conditions; decides whether the build may continue or publish |
| Build Evidence | Preserves the current run's Result Manifest, logs, input identities, and step states for release checks and diagnosis |
| Artifact Staging | Copies the current run's publishable outputs into a separate staging directory, excluding historical versions and temporary caches |
| Publication | Writes staged outputs to external storage and updates a channel or another client entry point after success |

Validation produces the pass or fail decision. Build Evidence records the facts
used for release checks and diagnosis.

## Artifact publication

Configure the CI job to publish artifacts only when the build status is
successful. A policy that publishes on failure can upload old files from a
persistent workspace.

Publish Full Player and Update Bundle with different rules:

| Output set | Required content |
| --- | --- |
| Full Player | Player executable and data, provider baselines and metadata, configured provider key artifacts, terminal evidence |
| Update Bundle | HotUpdate assemblies, provider AOT metadata, built content, configured provider key artifacts, terminal evidence |

The Update Bundle rule must not match the Player output directory. Use
project-relative source paths in the CI artifact rule and a stable destination
directory for each output set.

## Publication target validation

Build success and external publication are separate operations. CI must validate
the destination endpoint and credentials before uploading. A successful artifact
write does not prove that release storage, an artifact repository, a CDN origin,
or a network share can accept the new release.

Before publication:

- Use separate publication roots for public content and key material or other
  sensitive artifacts.
- Inject credentials through the CI secret store. Keep them out of command
  arguments, logs, and documentation.
- Probe authentication and write access with a unique directory or object, then
  remove it. A successful `GET` does not prove write permission.
- Use the target protocol's native write, overwrite, read, and delete operations
  to verify access.
- Verify the publishing account's directory ACL separately for a file share or
  UNC path.
- Store content under immutable versioned paths. Upload content and sensitive
  artifacts before updating a channel or another client entry point.

The publication integration defines the authentication, write, overwrite, read,
and delete operations required by the target protocol. Its documentation owns
the protocol status codes and recovery steps.

When any publication target fails, CI must not update the channel. Keep the
previous channel, correct the target configuration, and rerun the publish step.

## Publication checks

A successful result manifest is one input to publication validation. Inspect
the expected artifacts before releasing them:

1. Confirm the terminal result has `"succeeded": true`.
2. Confirm `partial` is `false` in the Result Manifest.
3. Confirm the Player or update output exists at the requested path.
4. Confirm every provider baseline, AOT, content, key, and other artifact
   declared by the artifact rule is present.
5. When the profile uses a Dynamic Key, confirm provider identities and key IDs
   match across the Player, baseline, update output, and evidence.
6. Confirm Workspace Health reports no pending transaction state.

Provider README files define the provider-specific artifact names and
compatibility checks.

## Failure handling

Exit code `1` means the build failed. Read the terminal evidence and Unity log
before retrying.

Exit code `2` means result evidence could not be written or confirmed. Preserve
the workspace and inspect disk capacity, path permissions, and the evidence
directory.

Exit code `3` means another build holds the workspace lease. Wait for the owner
or open **Build > Pipeline > Workspace Health**. Do not delete a live lease.

If the Unity process keeps running after the execute method returns, inspect the
runner's automatic quit behavior. The pipeline owns process termination in batch
mode.
