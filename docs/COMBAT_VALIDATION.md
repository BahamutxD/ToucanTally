# Combat validation

## Current evidence

The 1.4.1.26 build and its regression suite succeeded. Version 1.4.1.27 includes synthetic stress tests and structured capture/report tooling; it requires a build. No actual parser parity or live stress measurement is claimed yet.

## Capture a short controlled encounter

1. Disable overlay preview. Open `/toucanex debug`, expand Logging, and enable the event log.
2. Enable **Capture structured combat events (built and displayed)**. Set the capture filter to `CombatCapture` to avoid unrelated log lines. The toggle is off by default at plugin load.
3. For longer sessions, enable **Mirror to Dalamud log (/xllog)**; the debug window holds only a limited number of recent lines. Alternatively, copy the log after each short test. Clear the event log before starting a new test, outside combat; wait for pending text to finish after the test.
4. Save the captured text. The new structured format does not include actor names, but other debug lines and the wider Dalamud log can contain names and other personal information. Share only relevant, reviewed lines.
5. Turn off capture after recording. Do not use overlay preview or test-event buttons in a comparison encounter.

A built record represents a combat event entering the overlay before user filters, shield pairing and aggregation. A displayed record represents an event routed to a scroll area after those operations. They represent different stages of the same stream and must not be summed together. Built records do not represent every native packet, and a displayed record is not proof every animation frame was visible. The time is the local monotonic clock in milliseconds, not a server timestamp. IDs may be zero when unavailable or mixed.

## Offline report

```sh
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release -- --capture-report capture.txt
```

The report groups by stage, event category and skill, preserving record counts, merged hits, raw amounts, overheal, attached shield amount and the count of estimate-marked labels. It does not recreate native packets or infer missing events. A separate normalized comparison command accepts aligned reference totals. A truncated capture may undercount totals; complete controlled encounters are needed.

## Replay and normalized reference comparison

```sh
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release -- --replay-capture capture.txt
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release -- --compare-reference capture.txt reference.tsv
```

Replay exercises the production Aggregator with built outgoing damage/heal impacts sorted by monotonic capture time, automatic merging enabled, no filters or shield pairing. It verifies conservation of hit count, raw amount, overheal and attached shield amount. It deliberately does not claim to reproduce the exact UI settings or packet-to-event attribution.

For comparison, export or normalize aligned reference-parser totals to tab-separated rows. Required header (literal tabs):

```tsv
Category	Skill	Hits	Amount	Overheal
OutgoingDamage	Example action	2	300	0
OutgoingHeal	Example heal	1	100	25
```

These example numbers are synthetic, not measured combat. Amount must be raw damage or raw healing (effective healing plus overheal); normalize skill/status aliases to matching capture labels. Comparison strips an estimate marker from capture labels but counts estimated records separately. It reports capture-only and reference-only skills as well as deltas; no automatic pass is inferred from incomplete or mismatched recordings. Shield gauge estimates are excluded from this reference comparison.

## Comparison scenarios

| Scenario | Evidence to examine |
|---|---|
| Solo direct damage and healing | Per-skill hit counts and amounts against the reference |
| Multi-target and delayed actions | Independent execution IDs; visible sums with filters disabled |
| Shared DoT/HoT status and combined ticks | Owned vs foreign attribution; marked estimates |
| Summons before and after despawn | Missing or duplicated impacts; exact observed source evidence |
| Indirect named or unnamed damage | Raw network and screen-log diagnostics for unresolved cases |
| Shield stacking and full/partial overheal | Estimated gauge change, direction and attached shield values |
| Filters and manual/automatic merging | Built vs displayed totals; expected deliberate omissions |
| Zone or character changes | No old actor correlation leaking into a new encounter |
| Busy alliance combat | Event loss, queue latency, frame time, allocations and hook errors |

For parser comparisons, record the same short encounter with the reference parser and align the same player, target set, time range and damage/healing semantics. Compare built outgoing damage/healing first, not filtered overlay numbers. Reference parsers may themselves estimate combined ticks. Do not treat shield gauge estimates as exact barrier amounts.

For unresolved cases, additionally record the relevant existing diagnostics (`Tick;Status;Net;Effect;Kind`) in a short session. These may contain names; inspect and remove unrelated private data before sharing.

## Synthetic stress and benchmarks

```sh
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release -- --benchmark
```

The manual workflow runs this command before building the plugin; results are in the job log. Synthetic component tests do not exercise the live hooks or rendering. Benchmark wall times on hosted runners are noisy, and selective eviction intentionally trades some CPU for retention. Do not compare timing across machines as if they were controlled measurements.

Full packet replay, synchronized reference-parser recordings and live performance validation remain open.
