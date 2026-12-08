# DataTable validation

English | [简体中文](README.SCH.md)

The optional `data-table-validation` step runs the DataTable pipeline `check`
command before dependent content or Player steps. It rejects a build when the
generated tables do not match the workbooks, schema, toolchain, or generation
receipt behind them.

This step does not generate DataTable output. Run the DataTable pipeline
`generate` command before starting a build that needs new generated tables. The
DataTable repository owns the launcher command reference.

## Requirements

- The DataTable pipeline launcher must exist below the Unity project root or a
  reachable sibling directory.
- The selected profile must contain a completed generation receipt.
- The launcher must support the `check --profile <name>` command.
- Both `.bat` and `.sh` launchers should be present when the project builds on
  Windows and macOS or Linux hosts.

## Configuration asset

Create the optional asset from:

```text
CycloneGames/Build/Validation/Data Table
```

An enabled invocation may use an empty configuration. The step then uses these
defaults:

| Field | Default | Rule |
| --- | --- | --- |
| `Profile` | `client` | Passed to `check --profile` |
| `Launcher Relative Path` | `../DataTable/Luban/gen_code_bin_to_project_lazyload` | Relative to the Unity project root, without `.bat` or `.sh` |
| `Timeout Seconds` | `600` | Values below one use the default |

The Inspector resolves both platform launchers. A missing current-platform
launcher blocks the build. A missing launcher for the other platform produces a
warning.

## Invocation wiring

1. Add a `data-table-validation` invocation to the profile.
2. Create or assign `DataTableValidationConfiguration` when the defaults do not
   match the project layout.
3. Add a `Required` dependency from `asset-content` to the DataTable invocation.
4. Keep the existing content-to-Player dependency when the build includes a
   Player.

The resulting order places DataTable validation before content collection:

```text
data-table-validation
asset-content
player
```

Content-only and Full Player builds can use the same validation invocation.

## Execution

The step resolves the launcher for the current host and appends the platform
extension. It then runs:

```text
<launcher>.bat check --profile <profile>   # Windows
<launcher>.sh check --profile <profile>    # macOS or Linux
```

The process working directory is the launcher directory. The step reads stdout
and stderr concurrently and applies `Timeout Seconds`. A timeout stops the child
process and fails validation.

## Success and failure

The step succeeds when the launcher exits with code `0` before the timeout.
`check` does not modify generated output.

The build fails when:

- the current-platform launcher is missing;
- the launcher path is absolute or includes `.bat` or `.sh`;
- the process does not finish before the timeout;
- `check` returns a non-zero exit code; or
- the child process cannot start.

The failure message includes captured stdout and stderr. A stale generated state
requires `pipeline generate --profile <name>` before the next build.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Launcher missing | Set `Launcher Relative Path` to the project-relative launcher without an extension |
| Current host blocked | Restore the `.bat` or `.sh` launcher used by the build host |
| Other-host warning | Restore the missing launcher before building on that host |
| Timeout | Increase `Timeout Seconds` or inspect the DataTable pipeline command |
| `check` exits non-zero | Read the captured output, regenerate the profile, then rerun the build |
| Generated tables changed after the receipt | Run `generate`, commit the generated outputs and metadata, then build |
