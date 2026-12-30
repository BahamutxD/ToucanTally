# Troubleshooting and combat validation

The current release is intended for scrolling combat text, not exact combat-statistics reconstruction. Use diagnostics only when investigating a real symptom. Normal users do not need to record or profile every encounter.

## Quick checks

- Confirm the game/Dalamud version, plugin version, relevant event category and assigned scroll area.
- Check spell/status filters, minimum amounts, full-overheal hiding, and merge settings. Ability and spell cast notifications are independent and separate from buff/debuff gain/fade.
- Disable the original Toucan Tally and preview mode. Change experimental authority switches outside combat.
- If a native hook fails after a game update, report its debug status and avoid claiming unsupported output is complete.

## Capture a short encounter

Open `/toucanex debug`. In **Validation recording**, start fresh, reproduce the problem, allow queued output to settle, stop and copy the recording. The general event log can remain off. This capture records built and routed events, not necessarily every line actually drawn.

For periodic attribution problems, additionally start and stop **Alliance periodic diagnostics**, and copy its periodic observation. Record which grouped authorities are enabled. Do not toggle them during the recording. Validation buffer limits are 16,384 records or 4,194,304 characters; the periodic observation buffer allows 32,768 records or 8,388,608 characters. Incomplete recordings have an explicit marker; use a shorter reproduction instead of treating a truncated capture as complete.

Raw debug logs can include names and other personal information. Structured records include numeric entity IDs; review/redact unrelated information before sharing. Capture data is kept in memory and copied on request; optional mirroring to the Dalamud log is separate. Do not publish raw diagnostic logs in the repository.

## Diagnosing delayed text

Compare built and routed records by execution, target, amount and AtMs. If built is late, investigate packet/screen-log correlation; if routed is late, investigate shield pairing or aggregation; if routed is prompt but visible text is late, check static slot occupancy, duration and waiting queue. With automatic healing merge enabled, known single direct heals and uncorrelated direct heals should bypass the implicit heal merge window (unless explicitly throttled), and only confirmed heal-associated barrier observations should use the shield pair wait. Multi-impact casts release on completion, with bounded missing-impact fallback. Manual merge and HoT/support windows are intentional. See the [handoff](MAINTENANCE_HANDOFF.md#healing-latency-and-support-consolidation-latest) for expected timing and test cases.

## Development tools

Run from the repository root with .NET 10:

```powershell
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release -- --capture-report capture.txt
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release -- --periodic-report periodic.txt
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release -- --replay-capture capture.txt
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release -- --replay-correlation correlation.txt
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release -- --benchmark
```

Output replay tests automatic directional aggregation without reproducing all live filters, shield pairing or UI settings. Correlation replay reproduces cache operations and requires a complete session: enable the general log, arm the journal, start a fresh recording, change zone, reproduce, stop the journal before stopping the recording. Periodic replay checks allocator conservation and observation stages. Optional normalized TSV comparison (`--compare-reference capture.txt reference.tsv`) remains available for targeted research, not a release gate. See the [archived guide](archive/COMBAT_VALIDATION.md) for format details.

## Evidence and limits

The published 1.4.2.14 [workflow 52666654347](https://github.com/BahamutxD/ToucanTally/actions/runs/52666654347) passed regression, synthetic stress, benchmarks, compilation, package validation and publication. See [maintainer handoff](MAINTENANCE_HANDOFF.md) for the current focused live regression matrix; the .12 free-slot fix was confirmed by the maintainer, while .14 direct-heal timing and .11 icon cases still lack explicit post-fix live confirmation. Prior paired observations validated named periodic allocation, raw input conservation, selected delayed/triggered-event exclusions, and routing. The maintainer confirms normal live healing, grouping, summon and icon behavior and accepts the current performance. The source and test suite cannot establish exact native packet completeness, exact shield strength, per-status split accuracy or exhaustive job and encounter coverage. The detailed prior results are retained in the [historical roadmap](archive/ROADMAP.md) and [validation archive](archive/COMBAT_VALIDATION.md).

No mandatory repeated performance or external-parser comparison is required. Reopen specific checks when a reproducible issue warrants it.
