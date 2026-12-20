# CycloneGames.GameplayAbilities.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.GameplayAbilities`. The package ID is
`com.cyclone-games.gameplay-abilities.sample`; its version matches the core package.

## Contents

- `Samples/SampleScene.unity` - playable scene with Player, Enemy, input, combat log, and configured sample assets.
- `Samples/Scripts/CycloneGames.GameplayAbilities.Sample.asmdef` - runtime sample assembly covering characters, attributes, abilities, effects, targeting, setup helpers, and the sample UI log writer.
- `Samples/Editor/CycloneGames.GameplayAbilities.Samples.Editor.asmdef` - Editor sample assembly with the ASC holder Inspector and sample tag bootstrap.
- `Samples/Scripts/Integrate/DI/VContainer/CycloneGames.GameplayAbilities.Sample.Integrations.VContainer.asmdef` - optional VContainer composition assembly.
- `Samples/Prefabs/`, `Samples/Materials/`, `Samples/ScriptableObjects/` - sample actors, material, and ability, effect, cue, execution, and level data assets.
- `Samples/README.md` - setup steps, controls, and script walkthrough.

## Dependencies

- `com.cyclone-games.gameplay-abilities`
- `com.cyclone-games.gameplay-tags`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

The VContainer sample requires `jp.hadashikick.vcontainer`.

## Usage

Add explicit references to `CycloneGames.GameplayAbilities.Sample`, and to
`CycloneGames.GameplayAbilities.Samples.Editor` for Editor tooling, from the consuming assembly. See
[Samples/README.md](Samples/README.md) for the scene walkthrough and the
[GameplayAbilities README](../CycloneGames.GameplayAbilities/README.md) for core API details.
