# Build and release guide

## Supported build path

The project targets `net10.0-windows` (x64) and uses Dalamud.NET.Sdk 15.0.0. The source manifest is `ToucanTally/ToucanTallyExtended.json`. The plugin identity is `ToucanTallyExtended`; preserve it and the custom repository URL to keep existing installations and settings compatible.

For local development with an appropriate installed Dalamud SDK:

```powershell
dotnet build ToucanTally/ToucanTally.csproj -c Release
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release -- --benchmark
```

Use the [Build and publish Extended workflow](https://github.com/BahamutxD/ToucanTally/actions/workflows/release.yml) on main for the supported package build. It fetches the current Dalamud SDK, runs the standalone tests, compiles, checks the package and creates the custom repository entry. The SDK download and hosted runner are not pinned to immutable images; a future game/API change can require compatibility work.

## Release checklist

1. Review the current main commit, release notes, manifest, attribution and version in `ToucanTally/ToucanTally.csproj`. Do not hand-edit the published catalogue for an unpublished version.
2. Run the workflow with **publish = false** for a package-only smoke build. Verify the build log, regression suite and artifact; check `latest.zip` contains the DLL, manifest, license, source pointer and icon. The published 1.4.2.14 [workflow](https://github.com/BahamutxD/ToucanTally/actions/runs/52666654347) passed; apply this check to subsequent runtime releases.
3. When satisfied, dispatch a fresh workflow on main with **publish = true**. The workflow publishes a versioned release and then updates `repo.json`. Never rerun an old failed SHA after correcting main.
4. Confirm the new release tag, asset and catalogue AssemblyVersion/download URLs agree. Check the plugin installer reports the new version without changing the installation identity.

The publication path never replaces an existing published version. If a release was created but the catalogue update failed, do not delete or overwrite the asset casually: inspect its tag, SHA, manifest and asset, then reconcile the catalogue from that verified release before resuming. If the build fails before publication, correct main and retain the unpublished version.

## Distribution and provenance

Maintain the original creator's credit, the AGPL license, complete corresponding source and Git history. Published release tags point to the source used for the package. Keep AI assistance disclosure truthful and distinct from the upstream author's statement. This workflow publishes to a custom repository, not the official Dalamud repository. If pursuing official submission, read the current [submission requirements](https://dalamud.dev/plugin-publishing/) and prepare your own human-written AI disclosure.

See [maintainer handoff](MAINTENANCE_HANDOFF.md) for the current baseline and verification. Documentation-only contributions do not need a runtime version bump or package publication.

Do not change the GitHub fork relationship, repository URL, internal name or configuration location without a separate migration plan and maintainer approval.
