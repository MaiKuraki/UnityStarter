# Build Pipeline CI

[简体中文](CI.SCH.md)

The canonical batch entry point is:

```text
Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine
```

Pass one persistent profile below `Assets/` and the requested Unity target:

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

Batch Release builds require a verified-clean source workspace. The entry point owns the process exit code; do not add `-quit`.

## Profile split

Keep full Player and update recipes in separate profiles:

| Recipe | Required outputs |
| --- | --- |
| Full Player | HotUpdate, content, Player, Release baseline |
| HotUpdate | HotUpdate only |
| Content | Atlas, validation, and asset content |
| Update Bundle | HotUpdate and content, without Player |

An update profile must not contain a Player invocation. If content shares an ordered dependency with HotUpdate, use `IfSelected`; a `Required` edge would pull HotUpdate into a content-only run.

## Secret inputs

Obfuz provisioning reads secret values from the Unity process environment. The build must not pass them as Unity arguments or write them to result evidence.

Use separate Static and Dynamic seed names. Rotate a Dynamic Key by changing only its protected seed, then rebuild the compatible Player baseline and the matching update output.

## Artifact split

Publish Full Player and Update Bundle with different artifact rules:

- Full Player: executable and data directory, Release baseline, Dynamic Key package, terminal evidence.
- Update Bundle: HotUpdate and AOT metadata, built asset content, Dynamic Key package, terminal evidence.

The Update Bundle rule must not match the Player output directory.

Provider validation runs before publication. A successful result manifest is not sufficient by itself; inspect the expected Player, baseline, HotUpdate, content, AOT, and Dynamic Key artifacts.
