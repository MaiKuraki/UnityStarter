# Atlas Pipeline Integration

`Build.Pipeline.Integrations.AtlasPipeline.Editor` registers the `cyclonegames-atlas-pipeline` build step. Add that invocation as a prerequisite of `asset-content`.

## Assembly gate

| Installation | Symbol source | Result |
| --- | --- | --- |
| UPM package | `versionDefines` in the asmdef | Step is compiled when the package is present |
| Embedded package below `Packages/` | `versionDefines` in the asmdef | Same behavior as a registry package |
| Folder below `Assets/` | Manual `BUILD_PIPELINE_HAS_ATLAS_PIPELINE` define | Project must define the symbol |
| Package absent | None | Integration assembly is excluded |

Use one installation form only. Duplicate Atlas Pipeline asmdefs in `Assets/` and `Packages/` produce duplicate assembly names.

After changing the installation form or define, wait for Unity to recompile before editing the recipe.
