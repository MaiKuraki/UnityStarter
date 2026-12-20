# BehaviorTree test guide

English | [简体中文](README.SCH.md)

This guide covers functional validation and bounded benchmark runs for `CycloneGames.BehaviorTree`.

## Features

- Functional and evidence test assembly map.
- Five-minute EditMode and PlayMode verification.
- Bounded benchmark smoke workflow.
- Reproducible batchmode commands and evidence fields.

## Installation and dependencies

The test assemblies are part of the package tree and use Unity Test Framework. They are not runtime dependencies. Run them from the project's Test Runner or from batchmode.

## Core concepts: test assemblies

| Platform | Assembly | Covers |
| --- | --- | --- |
| EditMode | `CycloneGames.BehaviorTree.Tests.Editor` | Code-first trees, compiler and authoring validation, blackboard, scheduling, Editor safety, source integrity |
| EditMode, conditional | `CycloneGames.BehaviorTree.Runtime.DOD.Tests.Editor` | Flat-tree ownership, jobs, handles, native state, deterministic hashes |
| EditMode | `CycloneGames.BehaviorTree.Tests.Performance.Editor` | Allocation guards and benchmark session utilities |
| PlayMode | `CycloneGames.BehaviorTree.Tests.PlayMode` | Runner lifecycle, scene registration, PlayMode benchmark paths |

The test assemblies are `autoReferenced: false`. The DOD test assembly appears only when Burst, Collections, and Mathematics capability symbols are active.

Integration packages own their test assemblies:

- `CycloneGames.BehaviorTree.Integrations.EnvQuery.Tests.Editor`
- `CycloneGames.BehaviorTree.Integrations.Perception.Tests.Editor`
- `CycloneGames.BehaviorTree.Integrations.Spatial.Tests.Editor`
- `CycloneGames.BehaviorTree.Networking.Tests.Editor`
- `CycloneGames.BehaviorTree.Integrations.DeterministicMath.Tests.Editor`

Run them when the change crosses that package boundary.

## Quick start and workflow

1. Open `<repo-root>/UnityStarter`.
2. Open `Window > General > Test Runner`.
3. Run the base EditMode assembly.
4. Run the conditional DOD and Performance EditMode assemblies.
5. Run the PlayMode assembly.
6. Run integration and networking assemblies affected by the change.

For allocation-sensitive changes, run the focused allocation tests after warmup. For compiler or runtime changes, run the complete base EditMode assembly.

## Benchmark smoke test

Open `Tools > CycloneGames > Behavior Tree > Behavior Tree Benchmark`.

Start with `64` agents, `2` leaves, one read, one write, no decorator layers, four tracked keys, eight warmup frames, sixty measurement frames, and one tick per frame. Verify a valid result and CSV/JSON export before running a matrix or soak.

The benchmark uses a synthetic workload. It does not include rendering, gameplay systems, transport, asset streaming, or platform services from a shipping game.

## Validation commands

Replace the executable and output paths with paths valid for the current machine:

```powershell
& '<UnityEditor>' -batchmode -nographics `
  -projectPath '<repo-root>/UnityStarter' `
  -runTests -testPlatform EditMode `
  -assemblyNames 'CycloneGames.BehaviorTree.Tests.Editor' `
  -testResults '<output>/behavior-tree-editmode.xml' `
  -logFile '<output>/behavior-tree-editmode.log'
```

```powershell
& '<UnityEditor>' -batchmode -nographics `
  -projectPath '<repo-root>/UnityStarter' `
  -runTests -testPlatform PlayMode `
  -assemblyNames 'CycloneGames.BehaviorTree.Tests.PlayMode' `
  -testResults '<output>/behavior-tree-playmode.xml' `
  -logFile '<output>/behavior-tree-playmode.log'
```

Run each optional assembly with its declared assembly name. Record exit code, test counts, XML, log, project-setting changes, Unity version, and skipped conditional assemblies.

## Reading results

| Field | Meaning |
| --- | --- |
| `PotentialTicks` | Ticks if every synthetic agent were eligible |
| `ExecutedTicks` | Ticks after the selected scheduling profile |
| `AverageFrameMilliseconds` | Measured benchmark loop time, not complete rendered frame time |
| `ManagedMemoryDeltaBytes` | Sampled managed heap difference |
| `PeakManagedMemoryBytes` | Sampled managed heap peak, excluding native and GPU memory |
| `ProductionBudgetPassed` | Result against configured thresholds, not platform certification |

Compare results only when revision, Unity version, backend, hardware, power state, workload, and background activity are recorded. Release Player measurements on target devices are required for production budgets.

## Adding tests

- Put pure runtime, compiler, blackboard, and scheduler contracts in the closest EditMode fixture.
- Put scene, component lifecycle, and frame progression in PlayMode.
- Put native handle, job ownership, and stale request behavior in the DOD assembly.
- Assert both rejection and absence of partial mutation for transactional paths.
- Dispose trees, blackboards, schedulers, native owners, and subscriptions in `finally` or teardown.
- Keep correctness assertions separate from noisy wall-clock budgets.

## Validation

Accept a change only after the affected base, conditional, PlayMode, and integration assemblies report their exit codes and test counts. Record any assembly that could not run.
