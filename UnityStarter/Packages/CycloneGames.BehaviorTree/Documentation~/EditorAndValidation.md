# Editor authoring and validation

[简体中文](EditorAndValidation.SCH.md)

This document covers the Unity editor workflow, runtime host modes, diagnostics, and the minimum validation record for `CycloneGames.BehaviorTree`.

## Editor assembly

`CycloneGames.BehaviorTree.Editor` is an Editor-only assembly. It provides the graph view, node inspectors, blackboard-schema editing, asset validation, and the benchmark window. Runtime assemblies do not reference it.

## Authoring an asset

1. Create a `BehaviorTree` asset in the project.
2. Add nodes in the graph editor and connect parent and child ports.
3. Assign a blackboard schema when key existence, type, defaults, or network scope must be enforced.
4. Point a `BTRunnerComponent` at the asset.
5. Select a tick mode in the Inspector.
6. Enter Play Mode and inspect node status, active child index, and elapsed time.

The editor stores authoring nodes in the asset. `BehaviorTree.Compile` creates runtime nodes when the tree starts. Compile and validation errors are reported before runtime execution.

## Runtime host modes

| Mode | Use when |
| --- | --- |
| `Self` | The component should tick once per `Update` |
| `Manual` | A gameplay framework owns the update clock |
| `Managed` | A shared round-robin manager should bound scans |
| `PriorityManaged` | Priority buckets and distance LOD should control cadence |

When a managed runner has no manager, it logs a warning and ticks locally. Mount or explicitly create the manager from the composition root to enable managed scheduling.

## Blackboard diagnostics

Use a strict schema while debugging a production tree. Schema violations identify unknown keys or type mismatches before they become silent default reads. Local-only object values never cross the network boundary.

For reevaluation defects, inspect the tree evaluation epoch, the composite mode, and the observed key. Event-driven nodes request reevaluation; polling remains available when the application cannot provide a reliable change signal.

## Benchmark window

Open `Tools > CycloneGames > Behavior Tree > Behavior Tree Benchmark`.

Start with a bounded smoke configuration before running matrices or soak tests. The window validates scalar fields, derived node counts, tracked-key totals, and total work before creating a scene or running synchronously.

Benchmark results describe the configured synthetic workload, Unity process, backend, hardware, and power state. They are regression evidence, not a platform certification. Measure release Player builds on target devices before setting production budgets.

## Test assemblies

| Platform | Assembly |
| --- | --- |
| EditMode | `CycloneGames.BehaviorTree.Tests.Editor` |
| EditMode, conditional | `CycloneGames.BehaviorTree.Runtime.DOD.Tests.Editor` |
| EditMode | `CycloneGames.BehaviorTree.Tests.Performance.Editor` |
| PlayMode | `CycloneGames.BehaviorTree.Tests.PlayMode` |

The separate integration and networking packages own their own test assemblies. Run them when a change crosses those package boundaries.

## Batch validation

```powershell
& '<UnityEditor>' -batchmode -nographics `
  -projectPath '<repo-root>/UnityStarter' `
  -runTests -testPlatform EditMode `
  -assemblyNames 'CycloneGames.BehaviorTree.Tests.Editor' `
  -testResults '<output>/behavior-tree-editmode.xml' `
  -logFile '<output>/behavior-tree-editmode.log'
```

Record the exit code, total/pass/fail/skip counts, Unity log, test XML, Unity version, backend, and any skipped conditional assembly. Do not infer a PlayMode or Player result from an EditMode run.

## Source checks

- No package-local compatibility namespace or task-review fixture vocabulary.
- Native ownership comments match scheduler and flat-tree disposal.
- Serialized fields, enum values, schema strings, and network message values match their baselines.
- Documentation links resolve and code examples reference current API names.

Return to the [package entry](../README.md).
