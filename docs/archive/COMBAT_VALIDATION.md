# Combat validation

## Current evidence

The published 1.4.1.27 build ([workflow 47849429888](https://github.com/BahamutxD/ToucanTally/actions/runs/47849429888), code `24073fd`) passed all automated validation, with zero build warnings/errors. Initial maintainer testing reports normal operation. No actual parser parity or live stress measurement is claimed yet.

### Measured component baseline (2026-12-07)

| Benchmark | Original | Optimized |
|---|---:|---:|
| Decorated short formatting, 200,000 calls | 37.58 ms; 93.14 B/op | 30.32 ms; 37.14 B/op |
| Text run splitting, 500,000 calls | 213.89 ms; 256 B/op | 111.98 ms; 0 B/op |
| Ownership insertion at capacity, 200,000 calls | 11.22 ms; 56.1 ns/op | 201.46 ms; 1,007.3 ns/op |
| Recent entities retained after churn | 144/256 | 256/256 |

Matching formatter and text-splitting checksums were reported. The synthetic stress suite passed 38,400 cast impacts, 38,400 periodic ticks, 19,200 heals and 4,096 overflow inserts in 68.7 ms (assertions included). The selective ownership eviction deliberately trades insertion speed under sustained saturation for retention. These are single hosted-runner component measurements, not controlled live frame-time or end-to-end accuracy measurements.

### Verified 1.4.1.28 follow-up

[Workflow 47854994263](https://github.com/BahamutxD/ToucanTally/actions/runs/47854994263) passed all automated checks, zero compilation warnings/errors, and published successfully. Initial user testing reports normal operation.

| Ownership benchmark | Original | 1.4.1.27 scan | 1.4.1.28 ordered |
|---|---:|---:|---:|
| 200,000 sustained insertions | 13.21 ms | 209.33 ms | 72.40 ms |
| Per insertion | 66.1 ns | 1,046.7 ns | 362.0 ns |
| Recent entities retained | 80/256 | 256/256 | 256/256 |
| Refresh and lookup, 200,000 calls | Not measured | 5.91 ms | 54.60 ms |
| Per refresh/lookup | Not measured | 29.6 ns | 273.0 ns |

All measured cache workloads reported zero recurring allocations after warmup. The ordered cache reduces sustained churn cost by 65.4% against the scan cache, but increases common refresh cost. This is a trade-off, not proof of overall performance improvement. The 30,000 mixed-operation ownership parity tests, correlation-journal fixtures and 100,096-operation synthetic stress suite passed. Live captures remain outstanding.

## Quick recording (available in 1.4.1.29)

For a short combat-output comparison, open `/toucanex debug`, expand **Validation recording**, select **Start fresh recording**, close the window and play a short encounter. Wait for pending combat text to finish, reopen the window, select **Stop recording** and **Copy recording**. Paste the result into a text file. No general logging or manual capture filter is required.

The recorder keeps a separate in-memory buffer capped at 16,384 records or 4,194,304 UTF-16 characters. It stops with an explicit incomplete-recording warning if either limit would be exceeded or structured serialization fails; it does not overwrite the start. Copied incomplete recordings include a marker that the offline report and replay tools reject. Restart with a shorter encounter if that happens. Copying is enabled only when recording is stopped. Starting fresh replaces the previous recording. No files are automatically written, and raw debug lines are excluded.

This collects built/displayed output, not raw packets. If the optional correlation journal is also active, its structured records are included; start the recorder before entering the zone where the journal begins, then finish the journal before stopping the recorder. Correlation replay still requires a complete session. Keep preview disabled and do not use synthetic test events. These controls passed automated tests in 1.4.1.29 and the maintainer screenshot confirms initial live collection.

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

## Replay and optional normalized reference comparison

Scope update (2026-12-11): ACT/IINACT or other external-parser parity is not required for project completion. The existing comparison command is retained as an optional research tool; prioritize internal captures, conservation and targeted live behavior. Output replay still does not prove complete native event coverage.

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

The offline comparison now uses player-oriented totals: in addition to outgoing heals to other recipients, it includes incoming heals on the local player when source evidence identifies them as the player's own. Direct self-heals require nonzero action and execution IDs; self-sourced periodic ticks use the recorded packet source; an owned summoned entity's heal on the player requires a matching outgoing source/action/execution. Uncorrelated apparent self-heals and unknown sources are reported separately instead of assumed owned. Other-source heals without matching execution evidence are excluded. Mixed incoming recipient IDs are rejected. Normalize reference data to the same player, including self-healing; compare unresolved attribution and skill aliases before interpreting differences. This changes only the standalone comparison command, not the plugin's display or capture format.

## Correlation-operation replay (available in 1.4.1.28)

This opt-in journal records normalized operations at the three production cache boundaries, including exact/recovered cast matches, periodic FIFO and ownership snapshots, direct-heal ambiguity and overheal. It records numeric identifiers and amounts rather than character names or arbitrary raw network messages.

1. In debug Logging, enable the event log, set the filter to `CorrelationCapture;CombatCapture`, and enable mirroring to the Dalamud log. Enable **Capture correlation operations (start at next zone/login)**.
2. Change zone to start a fresh session after the correlation caches are cleared. Do not change the capture filter, clear the log, or disable logging mid-session. Record a short encounter. Stop by unchecking the correlation capture box; a zone transition also ends an active session.
3. Save the complete session from the mirrored log, including its Start and End records. Review unrelated log lines before sharing. The rolling debug window may truncate the beginning.
4. Replay the saved text with:

```sh
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release -- --replay-correlation correlation.txt
```

Replay rejects missing start/end markers, sequence gaps, mixed sessions, backward timestamps and differing correlation results. A complete log proves reproducibility of the observed cache operations, not correctness of the original attribution. It does not replay native hook entry points, packet decoding, live status/actor queries, HP gauges or screen rendering. Indirect cast recovery is recorded as its actual exact and missing-source cache operations. Keep captures short; this mode serializes diagnostics only when explicitly armed and active.

## Live overlay profiling (available in 1.4.1.29)

In `/toucanex debug`, expand **Overlay performance**. Turn off event logging and preview, select **Start fresh measurement**, and close the debug window. Play normally through one busy encounter, then reopen the window, select **Stop measurement**, and **Copy performance summary**. A second idle measurement with identical settings can establish a baseline.

The profiler reports sampled frame interval (whole game/UI, not just this plugin), elapsed CPU wall time for routing and the overlay draw callback, totals of dequeued events and routed lines, and the number of waiting lines evicted by the existing per-stream capacity limit. It also reports sampled peak queue depth, pending batches/shield pairs, waiting lines and active animation lines. Routed lines include lines later evicted before drawing; no loss-free rendering guarantee is implied. Queue peaks are frame-boundary observations, not the true maximum between frames. Capacity eviction counts do not include intentional filtering, removed areas or configuration resets.

Profiling is off by default, uses bounded counters rather than per-frame log records, and does not change filtering, merging or animation policy. It excludes time spent in native hooks, game simulation and GPU rendering; its own timer/counter overhead is not zero. Do not compare logged/captured sessions directly with uninstrumented normal play. The profiler passed automated checks in 1.4.1.29. Busy-encounter live stress remains unverified.

### Preliminary live observation — 1.4.1.29

Build [47857374806](https://github.com/BahamutxD/ToucanTally/actions/runs/47857374806) passed all automated checks with zero build warnings/errors. The maintainer supplied an in-game screenshot showing the following active measurement:

| Metric | Observed value |
|---|---:|
| Frames / sampled interval | 628 / 12.36 s |
| Game/UI frame interval mean / max | 19.689 / 74.841 ms |
| Routing CPU mean / max | 0.002 / 0.042 ms |
| Overlay CPU mean / max | 0.023 / 2.353 ms |
| Overlay frames above 1 / 5 ms | 1 / 0 |
| Dequeued events / routed lines | 8 / 5 |
| Capacity-evicted waiting lines | 0 |
| Sampled peak event queue | 1 |
| Peak pending batches / shield pairs | 0 / 0 |
| Peak waiting / active lines | 0 / 3 |
| Active validation recording | 6 records; 1,905 characters |

The screenshot confirms preliminary functionality, not a full accuracy or stress test. The debug window and recording were active in this snapshot; only eight events were dequeued. The copied recording has not been supplied, so its contents and completeness are unverified. Collect a separate longer busy-encounter performance measurement without recording, plus a short copied combat recording for offline analysis.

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

### Follow-up live evidence — 1.4.1.29

Maintainer supplied a performance summary and combat-output recording. Their sampling windows are not assumed identical. Only aggregate observations are retained here, not raw entity identifiers or original capture.

| Metric | Observation |
|---|---:|
| Frames / sampled interval | 3,279 / 54.87 s |
| Game/UI frame interval mean / max | 16.733 / 77.864 ms |
| Routing CPU mean / max | 0.002 / 0.153 ms |
| Overlay CPU mean / max | 0.023 / 2.039 ms |
| Overlay frames above 1 / 5 ms | 2 / 0 |
| Dequeued events / routed lines | 57 / 23 |
| Capacity-evicted waiting lines | 0 |
| Sampled peak queue / pending batches / shield pairs | 3 / 1 / 2 |
| Sampled peak waiting / active lines | 0 / 4 |

The combat recording has 94 records spanning 111.593 seconds between first and last events. Offline output analysis:

| Category | Built records | Routed records | Built amount | Routed amount |
|---|---:|---:|---:|---:|
| Outgoing damage | 35 | 35 | 1,646,072 | 1,646,072 |
| Outgoing healing | 2 | 2 | 111,818 | 111,818 |
| Incoming damage | 2 | 2 | 135,231 | 135,231 |
| Incoming healing | 14 | 2 | 209,639 | 76,710 |

All recorded outgoing damage and healing amounts are preserved through routing. Eleven unrouted heals were full overheals; the final effective Regen tick (13,630) may have been pending when recording stopped. This sample is not a native packet replay or an independent accuracy comparison; it has no outgoing periodic, shield or summon validation. The performance sample is low-density and does not include native hook or GPU cost. Next: a short Scholar encounter with fairy heals, DoTs, shields and multi-target actions; allow pending text to flush before stopping. Reference comparison and real correlation-journal replay remain outstanding.

### Sustained live overlay measurement — 1.4.1.29

Maintainer supplied a stopped performance summary for 46,727 frames over 863.56 sampled seconds. Encounter/job, settings, and recording state were not specified for this sample.

| Metric | Observation |
|---|---:|
| Frames / sampled interval | 46,727 / 863.56 s |
| Game/UI frame interval mean / max | 18.481 / 270.220 ms |
| Routing elapsed mean / max | 0.001 / 0.701 ms |
| Overlay elapsed mean / max | 0.009 / 2.819 ms |
| Overlay frames above 1 / 5 ms | 3 / 0 |
| Dequeued events / routed lines | 510 / 196 |
| Capacity-evicted waiting lines | 0 |
| Sampled peak queue / pending batches / shield pairs | 6 / 4 / 8 |
| Sampled peak waiting / active lines | 0 / 8 |

Average reported overlay elapsed time is approximately 0.049% of the average game/UI frame interval (ratio of rounded means). No capacity evictions were observed; this does not establish that all native combat events were received or all routed lines were rendered. The 270.220 ms game/UI frame maximum cannot be attributed to the overlay from separate maxima. Native hook/GPU costs and extreme burst workloads are unmeasured. Sustained ordinary-play overlay validation is encouraging; prioritize remaining attribution evidence rather than speculative performance changes.

### Astrologian live output validation — 1.4.1.29

Maintainer supplied a second live output capture, with 818 valid JSON records (529 built, 289 routed) spanning 618.515 seconds between first and last event. Analysis used an independent offline grouping of the captured records, not execution of the production C# replay harness. Raw entity identifiers and the original recording are not retained in the repository.

| Category | Built records / hits | Routed records / hits | Built raw amount | Routed raw amount | Built / routed effective amount |
|---|---:|---:|---:|---:|---:|
| Outgoing damage | 183 / 183 | 183 / 183 | 732,628 | 732,628 | 732,628 / 732,628 |
| Outgoing healing | 195 / 195 | 29 / 66 | 938,174 | 343,845 | 283,645 / 283,645 |
| Incoming damage | 13 / 13 | 13 / 13 | 200,831 | 200,831 | 200,831 / 200,831 |
| Incoming healing | 108 / 108 | 44 / 44 | 424,829 | 211,329 | 190,573 / 190,573 |
| Outgoing shield | 11 / 11 | 10 / 10 | 58,726 | 53,470 | 58,726 / 58,726 incl. attached |
| Incoming shield | 19 / 19 | 10 / 10 | 94,355 | 40,833 | 94,355 / 94,355 incl. attached |

- All 196 built damage impacts match routed records one-for-one, comparing every field except stage and monotonic timestamp. No identical JSON records were observed.
- 193 fully overhealing built healing records are excluded from routing. The remaining 110 impacts match 73 routed heal records, with identical hit counts, raw amounts and overheal totals across 55 groups keyed by direction, skill, execution, source, action and tick classification. Ten routed heal lines contain multiple impacts.
- Thirty shield groups match exactly by direction, source, target, action and execution, including 58,778 shield points attached to ten routed healing records; 94,303 points routed separately. Total estimated shield amount: 153,081. Conservation does not establish true shield strength or original gauge attribution.
- Combust III: 53 ticks, 70,414 recorded damage, including 34 estimate-marked ticks (42,808 damage) and 19 attributed ticks (27,606 damage). Both classes are conserved through routing. Independent reference evidence is needed to validate periodic share estimates.
- Stellar Explosion: four damage impacts from non-local entities, 30,337 damage, and 26 outgoing healing impacts with 13,785 effective healing. All recorded effective damage/healing is conserved. This is positive evidence for the special-summon path, not proof of every summon or missing-source recovery.
- One outgoing Celestial Opposition execution had six built impacts with ExpectedHits=7 (all six were full overheal). All other recorded nonzero execution groups for damage/healing had consistent observed and expected hit counts. The capture cannot distinguish an overestimated expected count from an absent screen-log event; a complete correlation journal or reference recording is needed. No effective loss was observed in the records actually built.

This capture establishes output-stage consistency for these scenarios. It does not independently verify all native events, exact periodic/shield estimates, fairy behavior, or ACT/IINACT parity. No speculative attribution change or rebuild is justified by these data alone.

### Reference normalization review — 2026-12-07

The maintainer reports continued ordinary use of 1.4.1.29 without observed problems. Reviewing both previous captures exposed a comparison boundary: the overlay classifies heals received by the local player as incoming even when cast by that player. An outgoing-only comparison therefore omits self-heals. Independent local analysis of the complete supplied files using the conservative normalization rules above produced:

| Capture | Effective outgoing-to-others healing | Supported local self-healing | Same-execution owned-source self-healing | Normalized effective player healing |
|---|---:|---:|---:|---:|
| Sage | 82,200 | 54,399 | 0 | 136,599 |
| Astrologian | 283,645 | 92,401 | 0 | 376,046 |

The Astrologian sample has 41 supported local-source incoming heals and four same-execution Stellar Explosion self-heals (44,921 raw, all overheal). One apparent self-sourced named direct heal, Panhaima (9,946 effective), had no cast execution evidence. It is excluded from player totals and reported unresolved, rather than automatically attributed to Astrologian. These are capture-based normalization results, not parser parity. The C# comparison change and synthetic fixture have not yet executed in CI. No game plugin source, version, published release or raw user log was changed or uploaded.

### Investigating missing Thunder ticks in alliance raids (1.4.1.30 follow-up)

Capture a short boss segment containing High Thunder or High Thunder II, ideally while another Black Mage and other periodic effects are present. In /toucanex debug, enable the event log, set capture filter to `Tick;Net;Kind;Status;CombatCapture`, enable screen log entry points, structured combat events, and Mirror to Dalamud log; set ActorControl capture to **Ticks only**. Keep action-effect packet logging and FlyTextCreated logging off unless separately needed. Start shortly before applying Thunder and stop after roughly 20–40 seconds of ordinary combat. Copy the relevant mirrored Dalamud log segment (the rolling debug buffer may omit early lines), checking for other character names before sharing. Disable event logging and reset network capture mode afterward. This can also be done with 1.4.1.29, but the newer build includes explicit normalized packet and missing-share traces.

Compare raw 0x605 observations, normalized DoT packet traces (source, status, snapshot counts and fraction), screen-log Kind callbacks, DoT rejection/acceptance traces and built/routed captures. Distinguish no callback, foreign source, shared named status, missing/zero-owned snapshot, rounding-to-zero and subsequent filtering. Neither ordinary output capture nor a screenshot alone identifies the missing events. A no-entity source sentinel is not a real foreign actor; the new ingress normalization allows existing conservative share estimation, without weakening genuine foreign-source or named ambiguity guards. The actual cause of the reported raid issue remains unverified.

## Scholar fairy validation
793 valid combat capture records spanning 504.047 seconds from first to last event, no incomplete marker, 452 built events and 341 routed records. Capture format does not encode plugin build version or exact recording boundaries; the requested test version was published 1.4.1.38. The first record is a routed Embrace (173 effective healing) whose build predates the captured interval. Match all 119 non-fully-overhealing built Embrace events individually to routed events using source, target, execution, action, category, amount, overheal and modifier; the only unmatched built Embrace is 166 fully overhealing and intentionally suppressed. 120 built Embrace events (116 outgoing, four incoming to local recipient), 21,184 raw and 20,002 effective healing. Whispering Dawn: 57 built events (42 outgoing, 15 incoming to local recipient), 5,468 raw and 839 effective healing; 47 fully overhealing events suppressed and ten effective hits conserved in nine routed records. Both skills consistently carry one non-local fairy source ID, with 177 total built events and 20,841 effective healing. No identical JSON records; not proof of upstream completeness or ownership of every possible pet.

All 189 built outgoing damage impacts (19,918 damage) conserved in 166 routed records; two incoming damage impacts (1,252) conserved. Total built healing 37,788 effective; routed 37,961 effective, exactly the opening 173 boundary difference. All 54 fully overhealing built healing events suppressed; 172 remaining impacts plus the opening hit conserved (171 routed healing records; merged groups retain 173 hits). All 35 built estimated shield impacts total 17,790: 17,088 attached to heals and 702 routed separately. Adloquium and Succor are player-originated shields here, not evidence for Seraph shields. Seven generic Regen built ticks (six fully overhealing on local player, one effective 86 on another party member) carry the local character as source with ActionId 0. Each occurs within 172 ms of named Whispering Dawn on other recipients, making mislabeling/misattribution plausible, not proven. The capture has no raw HoT source/status fields; HealTick uses named status or a source-constrained active-status lookup and falls back to generic Regen when no unique match exists. Do not assign those ticks to the fairy without raw network/native observation. No Fey Union, Fey Blessing, Seraph or Consolation output in this recording; their absence does not demonstrate a bug or that they were used. No fairy ID transition observed. S06 remains partial with positive basic fairy evidence; S08/T11 gain bounded live validation. No runtime changes. Next: short higher-level Scholar test covering Seraph/Consolation and fairy transition if available, or Summoner full summon rotation with validation recording. If generic Regen is noticed again, collect short simultaneous Alliance periodic diagnostics and combat validation recordings for raw HoT comparison. No raw captures or actor IDs retained.

## Scholar grouped Biolysis and notification follow-up
Latest complete periodic recording: 744 JSON records spanning 69.454 seconds, 37 network mode-3 messages, 37 native mode-3 messages and 37 grouped results, 35 screen candidates, 281 network and 281 native mode-4 observations. All 21 unnamed groups containing owned Biolysis status 1895 produce owned Biolysis allocations (206,660 estimated damage). Every recorded group conserves input and local queued output; no legacy built ticks. This is snapshot-conditioned coverage, not independent damage accuracy or proof of rendering. The maintainer reports improvement after enabling grouped mode. Preserve the resolver and pet code unchanged.

The experimental selection was previously reset on each lifecycle event. Add persisted UseGroupedDots (default false for existing/new configurations; no automatic migration to experimental mode). Apply saved choice after both combat paths are constructed. Ordinary territory, instance, login and logout boundaries clear pending windows, recent status data, calibration and counters and stop diagnostic recording, without disabling a successfully activated grouped hook. Factory reset and disposal still disable it. The debug checkbox saves the preference; actual authority is reported separately, with explicit retry and legacy fallback if hook setup failed. Switching mid-combat remains unsupported. Native hook setup, game lifecycle and saved settings require live verification; no parser parity claimed.

Chain Stratagem is a separate notification issue: existing OwnCast generation is limited to own ability action effects, and Status() only reports statuses on the local player. Old combat capture excluded all cast/status notifications. Extend capture codec to v2 for OwnCast and local buff/debuff gain/fade, preserve v1 decoding, retain actual OwnCast ActionId. Existing normalized reference comparison still selects only damage and healing categories. New codec fixtures verify zero-value notification records, separate routing stages, status names and v1 compatibility. This improves diagnosis of missing cast vs filtered notification without introducing outgoing debuff text or a new duplicate-producing event source. No claim that Chain Stratagem itself is fixed. Existing combat logic, filters, rendering and allocation weights unchanged. Build and live validation pending. No raw captures or actor IDs committed.


### Planned pet smoke tests and isolated Wildfire — 1.4.1.40 (development)

The planned Scholar, Summoner, Machinist and Dark Knight pet smoke tests are complete. Scholar high-level capture includes Seraphic Veil, Consolation, Angel's Whisper and changing fairy/Seraph identities. Summoner includes 50 built pet damage impacts, 3,072,881 damage conserved. Machinist includes 29 Queen impacts, 342,623 damage conserved; Dark Knight includes 16 Living Shadow impacts, 449,277 damage conserved, and 24 Salted Earth ticks conserved. These are built-to-routed comparisons, not independent source completeness or on-screen rendering verification. No pet ownership change. Generic Regen and outgoing debuff notification diagnosis remain outstanding.

In the 264-record isolated Machinist validation capture, the paired periodic diagnostics are complete (eight records, 165.750 s, grouped enabled). Two natural Wildfire expirations each appear once as named screen damage (action 2878) and once as native mode-3 damage (status 861), with identical source/target/amount. Network and native timestamps match; grouped emission follows by 47 ms and 15 ms respectively. Both copies route: 46,907 and 64,819 each counted twice, yielding 223,452 rather than 111,726. No other periodic damage observed in this isolated test. Previous party capture showed duplicate detonations plus six estimated Wildfire buildup ticks (9,241 total). Root cause: named mode-3 observations unconditionally teach repeating periodic classification, placing a delayed-only status in unnamed allocation snapshots; native grouped authority also emits the same detonation as the direct screen path.

Use a narrow ID-based classification for the confirmed PvE delayed status 861. Do not teach it as a repeating damage effect, even if its description matches the periodic heuristic; exclude it from periodic snapshots. Retain raw network/native diagnostics and TickMemory correlation. Do not enqueue its named native message into the grouped window; suppress a matched named legacy periodic event after consuming its correlation. Keep named screen damage authoritative (including its original action ID and normal filtering). The production resolver and historical v1/v2 replay remain unchanged: historical captured duplicate allocations must still replay faithfully. Add classification/evidence fixtures and report the count of known delayed native observations without grouped window. No general amount/timing deduplication, and no other status IDs guessed. This design assumes the observed direct screen damage path is available; native-only delayed damage and other variants are unverified, and must be investigated if missing output is reported. Build and live retest pending: two natural expirations and manual detonation with grouped enabled, a legacy fallback check, mixed foreign periodic effects, genuine DoTs unchanged. No raw captures or actor IDs committed.
