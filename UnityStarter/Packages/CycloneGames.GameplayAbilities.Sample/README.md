# CycloneGames.GameplayAbilities.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.GameplayAbilities`. Package ID: `com.cyclone-games.gameplay-abilities.sample`.

## Contents

- `Samples/SampleScene.unity` - playable scene with Player, Enemy, input, combat log, and sample assets.
- `Samples/Scripts/CycloneGames.GameplayAbilities.Sample.asmdef` - runtime sample assembly.
- `Samples/Editor/CycloneGames.GameplayAbilities.Samples.Editor.asmdef` - Editor sample assembly with the ASC holder Inspector and sample tag bootstrap.
- `Samples/Scripts/Integrate/DI/VContainer/CycloneGames.GameplayAbilities.Sample.Integrations.VContainer.asmdef` - optional VContainer composition assembly.
- `Samples/Prefabs/`, `Samples/Materials/`, `Samples/ScriptableObjects/` - sample actors, materials, and ability, effect, cue, execution, and level assets.
- `Samples/README.md` - scene setup, controls, and script overview.

## Dependencies

- `com.cyclone-games.gameplay-abilities`
- `com.cyclone-games.gameplay-tags`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

The VContainer sample requires `jp.hadashikick.vcontainer`.

## Usage

Add explicit references to `CycloneGames.GameplayAbilities.Sample` and, for Editor tooling, `CycloneGames.GameplayAbilities.Samples.Editor`. See [Samples/README.md](Samples/README.md) for the scene walkthrough and the [GameplayAbilities README](../CycloneGames.GameplayAbilities/README.md) for core API details.
