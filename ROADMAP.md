# ToucanTally development roadmap

Last reconciled: 2026-12-09. Published code checkpoint: `270c0d0`, catalogue `b71a892`. Development version: 1.4.1.37 (packaging-only icon correction, pending build).
Published version: 1.4.1.36, successful [workflow 48319929252](https://github.com/BahamutxD/ToucanTally/actions/runs/48319929252).

## Goals and working rules

ToucanTally is a standalone Dalamud scrolling combat text plugin, licensed AGPL-3.0-or-later. Improve accuracy, attribution and performance without requiring ACT or IINACT. Use other parsers as research references, not dependencies; respect their licenses. Work directly on main, with focused, reviewed, preferably regression-tested commits. Verify the current HEAD before editing and verify the resulting commit. Do not create branches or pull requests. Avoid unrelated changes and unnecessary version bumps. The maintainer dispatches builds and chooses when to publish. Request compilation and game testing at meaningful milestones. Never mark unexecuted tests or unmeasured improvements as verified.

## Progress

47 of 55 objectives implemented (85.5%); partial work is not counted. Implementation is not equivalent to in-game validation. IDs below are the planning IDs, not necessarily the historical commit-message numbering.

| ID | Objective | State |
|---|---|---|
| P01 | CastMemory optimization | Implemented |
| P02 | TickMemory optimization | Implemented |
| P03 | HealMemory optimization | Implemented |
| P04 | HealingBudget dictionary optimization | Implemented |
| P05 | StatusMemory cleanup | Implemented |
| P06 | Periodic calibration optimization | Implemented |
| P07 | Aggregator optimization | Implemented |
| P08 | HP and shield tracking | Implemented |
| P09 | Localized name caching | Implemented |
| P10 | Rendering and animation | Implemented |
| P11 | Number formatting | Implemented |
| P12 | Lazy HealingBudget allocation | Implemented |
| P13 | Reuse caster actor lookups | Implemented |
| P14 | Selective ownership eviction | Implemented |
| P15 | Disabled diagnostic overhead | Implemented |
| P16 | Glyph and text allocations | Implemented |
| P17 | Performance benchmark measurements | Implemented: measured formatter, text splitting and ownership cache trade-offs in workflow 47849429888; live profiling still pending |
| A01 | Combined DoT attribution | Implemented |
| A02 | Combined HoT attribution | Implemented |
| A03 | Historical periodic calibration | Implemented |
| A04 | Packet-time status snapshots | Implemented |
| A05 | Direct and periodic overheal | Implemented |
| A06 | Shield detection and estimation | Implemented |
| A07 | Named source-less HoTs | Implemented |
| A08 | Ambiguous periodic source handling | Implemented: known foreign source rejected; exclusive named ownership required |
| A09 | Periodic status recognition | Implemented: named packet evidence supplements descriptions |
| A10 | Shield attribution | Implemented: competing executions and foreign candidates invalidate attribution |
| A11 | Combined tick estimation | Implemented: preserve packet-time named ownership and distinguish unavailable snapshots |
| A12 | Compare reference parsers | Pending: requires recorded comparison evidence |
| S01 | Active pet ownership | Implemented |
| S02 | Temporary ownership memory | Implemented |
| S03 | Missing caster recovery in action hooks | Implemented |
| S04 | Delayed periodic attribution | Implemented: preserve known source ownership at packet time |
| S05 | Missing caster recovery in combat text | Implemented: unique named action impact recovery |
| S06 | Special summons | Partial: zone-scoped ownership implemented; live Astrologian capture shows four Stellar Explosion damage events from non-local sources and associated heals, with routing conservation; fairy/despawn and independent source evidence pending |
| S07 | Indirect damage | Partial: recover self-sourced named damage from unique packet candidates; other indirect cases need captures |
| S08 | Duplicate prevention validation | Partial: packet-local killing notification safeguard; no identical records in 818-record Astrologian capture, and all 196 damage records matched one-for-one across stages; native-source completeness and other duplicate cases pending |
| M01 | Correct damage impact counts | Implemented |
| M02 | Separate incoming/outgoing heals | Implemented |
| M03 | Isolate simultaneous executions | Implemented |
| M04 | Incomplete executions | Implemented |
| M05 | Aggregated metadata | Implemented |
| M06 | Filters and aggregation | Implemented: hidden impacts advance automatic completion without contributing visible amounts |
| M07 | Delayed multihit | Implemented: bounded idle extension for known executions; multi-packet attribution still requires captures |
| T01 | Standalone regression project | Implemented |
| T02 | Automated Actions tests | Implemented |
| T03 | Deterministic expiration | Implemented |
| T04 | Capacity and FIFO tests | Implemented |
| T05 | Aggregation tests | Implemented |
| T06 | Formatting parity | Implemented |
| T07 | Benchmark harness | Implemented |
| T08 | Recorded combat replay | Partial: 94- and 818-record live output captures inspected offline, including damage, effective healing, aggregation and shield conservation; production replay verified on synthetic fixtures only; real correlation journal/native decoding pending |
| T09 | ACT/IINACT comparison | Partial: normalized TSV comparison implemented; offline follow-up includes evidence-supported self-heals and reports unresolved incoming records; self-heal normalization regression passed in 1.4.1.30; synchronized reference data pending |
| T10 | Stress testing | Partial: synthetic suites passed; sustained live sample covers 46,727 frames over 863.56 s, 510 dequeued events, zero capacity evictions; extreme burst density and native hook/GPU costs unverified |
| T11 | In-game validation | Partial: 818-record Astrologian capture preserves all recorded damage, effective healing and estimated shield totals through routing; ten merged lines and thirty shield attribution groups checked; one expected-heal count discrepancy needs packet evidence; full scenario coverage pending |

## Recent checkpoints

| Commit | Change |
|---|---|
| 066aefa | Lazy per-packet healing budget |
| 1e7c2f45 | Single lazy caster lookup per packet |
| dfe5b12e | Selective ownership eviction |
| 4babd47b | Gate trace construction |
| 2b42c0e4 | Span-based text run splitting |
| 6c77f73a | Run splitting and ownership benchmarks |
| e06e308b | Exclusive named source-less HoT ownership |
| f60bc530 | Version 1.4.1.24 |
| 63f74433 | Published catalogue |
| 512bc3f6 | Correct AddScreenLogEntry native void return |
| 2f69cd8 | A08: known foreign DoT source veto and exclusive named source-less DoT ownership |
| 238bdaad | A09: learn periodic status kinds from named tick packets |
| b3e6bf0 | A10: competing shield candidates |
| f931c9e | A11: packet-time named ownership; version 1.4.1.25 |
| 2e0897f | Publish version 1.4.1.25 catalogue |
| f0da9f9 | S04: packet-time source ownership |
| eb99114 | S05: conservative missing-source recovery |
| 1b30828 | S06: companion ownership and zone transitions |
| 25e6e42 | S07: recover named indirect damage |
| b2880b5 | S08: packet-local duplicate killing notification safeguard |
| 26ba975 | M06: filter-aware automatic merging |
| 97978c7 | M07: bounded delayed impact merging; version 1.4.1.26 |
| f2cbabb | Publish version 1.4.1.26 catalogue |
| 4888bf8 | Synthetic stress tests, benchmarks in workflow and artifact retention |
| 3faff190 | Structured combat capture and offline reports |
| a4228c4 | Version 1.4.1.27 |
| 598e71c | Reset remaining actor histories and require same-execution shield pairing |
| 24073fd | Offline output replay and normalized reference comparison |
| 8caedf7 | Publish version 1.4.1.27 catalogue |
| d7bde34 | Record successful build and component benchmarks |
| 4e89d29 | Ordered ownership cache and comparative benchmarks |
| 06a3771 | Opt-in correlation-operation capture and deterministic replay |
| 687743b | Version 1.4.1.28 |
| 59a3745 | Publish version 1.4.1.28 catalogue |
| 04c6f56 | Record verified 1.4.1.28 test and benchmark results |
| 3d856da | Opt-in overlay profiling and capacity-eviction counts |
| b20c091 | Bounded start/stop/copy validation recording |
| 9f7b4a3 | Incomplete-recording integrity and version 1.4.1.29 |
| be9ff41 | Publish version 1.4.1.29 catalogue |
| a78bca4 | Document live Astrologian capture conservation |
| 6e3335b | Normalize evidence-supported self-healing for offline comparison |


## Next work and known limitations

- A09: named positive periodic packets now teach status kind when the status row exists. English descriptions remain a fallback for statuses not observed yet; evidence is per plugin instance, not a complete status table.
- A10: track competing friendly-target barrier observations even from foreign sources; distinguish duplicate status effects from separate action packets. Net gauge gain remains an estimate; barrier description recognition, unobserved barrier sources, packet timing and packet-wide heal classification still need in-game validation.
- A11: preserve named status ownership at packet arrival and distinguish unavailable combined snapshots from observed empty lists. Live fallback only applies when the snapshot could not be captured. Multiple owned instances of a single status retain their shared label. Existing weighted estimation remains approximate; known owned unnamed DoT behavior is unchanged. Identical-amount correlations and direct/periodic heal collisions require recorded evidence.
- A12/T08/T09: opt-in CombatCapture JSON records expose built and displayed damage/healing/shields without actor names; reports preserve stage separation, totals, overheal, merged hits and estimated-label counts. See docs/COMBAT_VALIDATION.md. Offline output replay exercises automatic aggregation with recorded built impacts and checks conservation; normalized TSV reference comparison reports missing skills and hit/raw/effective/overheal differences. Neither is native packet replay or a native ACT importer. A separate opt-in correlation journal starts at a zone/login reset, records numeric inputs and actual results of CastMemory, TickMemory and HealMemory operations, and replays complete sessions with recorded clocks against those same production classes. This isolates correlation behavior from native decoding and live actor lookup. The journal compiled and passed synthetic replay fixtures in 1.4.1.28; actual recordings are still required. New bounded validation recorder collects structured output independently of the general debug log and capture filter. Active correlation journal records can be included as well. The recorder stops explicitly at capacity rather than silently discarding the beginning. Its automated tests passed; the first copied live output recording was inspected offline. See docs/COMBAT_VALIDATION.md for aggregate results and limitations. Synchronized recordings and parser comparison remain pending. Do not claim exact combined periodic attribution when the packet lacks the evidence.
- S04: known source ownership is captured at packet time, including cached summon ownership; missing actor without evidence permits live fallback. This does not extend the correlation window or guarantee recovery after the ownership cache expires. S05: recover null sources of named direct action impacts only when a unique observed packet candidate exists. Foreign candidates and unknown sources block inference; cache eviction temporarily disables inference. This cannot prove completeness of packet capture, and unnamed/indirect events need separate evidence. Retaining foreign candidates increases cache work and needs benchmarking. S06: FFXIVClientStructs documents Carbuncle, fairies, Queen, Rook and Lilybell under Pet; Buddy covers chocobo companions. Require BattleNpc object kind and explicit owner ID. Clear ownership, cast, tick and heal correlation on territory/instance changes, login and logout. Follow-up 598e71c also clears status, shield, HP and periodic calibration histories on these transitions. Atypical summon behavior still requires captures rather than guessing ownership. S07: self-sourced named damage on a non-owned, non-local target uses exact self-source packet matches first, then unique packet recovery. Preserve recovered identifiers; unknown or unnamed indirect events still need recorded evidence. S08: permit one killing-blow notification per recipient per action packet; ordinary impacts retain independent FIFO correlation, even when amounts are identical. The existing pre-hit HP heuristic remains approximate. General cross-hook or repeated-packet duplication needs recorded evidence; do not suppress legitimate equal hits by amount.
- M06: filtered impacts advance the completion count of automatic executions but never contribute amounts, metadata or visible hit counts. Manual batches separate periodic/auto-attack events and different filter names. Shield pairing now requires matching nonzero execution IDs; unmatched shields remain separate. Settings changes during an active batch and real combat behavior still need validation. M07: known execution batches renew a two-second idle timeout on observed impacts, capped at five seconds from batch start. Manual windows remain fixed. Separate packet execution IDs are not merged automatically; real multi-packet skills and late fragments need recorded validation.
- P17/T10/T11: the manual workflow now runs existing allocation/time benchmarks and deterministic high-density synthetic component tests. Results appear in job logs without an additional artifact. Stress scenarios interleave concurrent executions, filtered hits, periodic ticks and heals, verify exact totals, and exercise cast-cache overflow recovery. These tests do not invoke live native hooks or rendering. Workflow 47849429888 verified the synthetic tests and component measurements; see docs/COMBAT_VALIDATION.md. Live profiling and additional measurements of native hook/render overhead remain necessary. New opt-in overlay profiler measures routing and overlay CPU time, sampled frame interval, queue depth, pending batches, active/pending animation lines and capacity evictions. It is not a GPU/native-hook profiler and does not change rendering policy. Automated profiler checks passed in 1.4.1.29. The first live screenshot shows 628 frames over 12.36 sampled seconds, routing mean/max 0.002/0.042 ms, overlay mean/max 0.023/2.353 ms, 8 dequeued events, 5 routed lines and zero capacity evictions. Both recording and the debug window were active, and the sample is short and low-volume; it is not a controlled baseline or a busy-encounter stress result. The measured scan-based ownership-cache saturation cost motivated a follow-up: maintain an observation-time-ordered list with pooled nodes, preserving bounded retention and expiry. The 1.4.1.28 workflow passed 30,000 mixed ownership parity operations. Same-run saturation insertion dropped from 209.33 ms to 72.40 ms for 200,000 operations, retaining all 256 recent entities with zero measured recurring allocations. Refresh/lookup increased from 5.91 ms to 54.60 ms for 200,000 operations. Do not claim a net live improvement without workload profiling.

## Architecture and verification

Production code under ToucanTally/. ActionEffectHook and ActorControlHook collect packet information; ScreenLogHook collects displayed events; EventBuilder combines them using CastMemory, TickMemory, HealMemory, StatusMemory, HealingBudget, PeriodicCalibration, Actors and OwnershipMemory. HpTracker and ShieldTracker estimate health/shield changes; Aggregator combines execution events. Names handles localized names and status recognition; Rendering handles layout and animation.

Run standalone regression tests:
```sh
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release
```
Run benchmarks:
```sh
dotnet run --project tests/CorrelationTests/CorrelationTests.csproj -c Release -- --benchmark
```

The manual workflow .github/workflows/release.yml runs tests, synthetic stress and benchmarks, then builds against Dalamud. Publish only by explicit maintainer choice. The 1.4.1.28 workflow succeeded with all stress, capture, correlation replay, ownership parity tests and benchmark measurements. Build-only artifacts expire after one day; published main builds skip redundant temporary artifacts and keep their release package. No historical artifacts were deleted. The published build skipped redundant artifact upload as intended. Further in-game validation remains pending.

Research references: IINACT/ACT-compatible parsers, LMeter, Aethermeter, DamageTerror, MeterWay, and https://github.com/Sansflaire/DamageMeter (StatusTicks, CombatTracker, RESEARCH.md, BROKEN.md). Treat external implementations and claims as evidence to verify, not code to copy. ACT parser internals and extracted definitions may not be openly licensed. Combined ticks may require estimates, and FlyText can be delayed or filtered.

Aethermeter research (2026-12-08): [docs/AETHERMETER_RESEARCH.md](docs/AETHERMETER_RESEARCH.md). The reviewed standalone meter uses StatusManager.ProcessHotDot and frame-level target grouping. Live shadow captures confirmed the collection path and exposed the single-message attribution limitation. Supersede the cadence/density experiments with an independent grouped attribution pipeline; candidate pure resolver and fixtures added, not integrated. Do not promote inferred attribution to exact.

## Resuming work

Read this file, fetch main, reconcile later commits and workflow results, then inspect production code and tests for the next unfinished objective. Implement, review, add coverage, commit and verify. Update this roadmap at meaningful checkpoints. Do not stop at an implementation plan when execution is requested. Next: validate the published 1.4.1.29 build using the bundled combat capture, correlation journal, output replay and normalized reference comparison tools during actual encounters. Compilation and all automated tests passed. Preliminary in-game profiling and recording are working. First copied combat recording and sustained 14-minute performance summary inspected. No additional performance change is justified by observed overlay measurements. A 618.515-second Astrologian output capture now covers periodic effects, Stellar Explosion, multi-target healing and shields. All recorded effective amounts are conserved. Next: targeted fairy/summon and multi-target damage coverage, preferably with a complete correlation journal and aligned reference totals; inspect one expected-count discrepancy (Celestial Opposition: six built outgoing impacts versus seven expected). Continue live validation with complete captures; do not mark native decoding or reference parity verified from replay alone. Maintainer reports continued normal use without observed issues. Reference comparison now normalizes evidence-supported self-heals, which the recipient-oriented overlay classifies as incoming; uncaptured or uncorrelated ownership remains unresolved. Offline regression additions passed in 1.4.1.30. No further speculative attribution changes are planned without actual captures. S06–S08 and T08–T11 remain partial; A12 requires aligned reference evidence.

### Reported icon issue — Nascent Flash

The maintainer reports that triggered outgoing healing from Nascent Flash uses an unfamiliar small status-style icon. The periodic icon resolver previously relied on matching English status/action names, then the remembered action, then the status icon. The official Warrior job guide distinguishes Nascent Flash (cast action) and Nascent Glint (recipient status): https://na.finalfantasyxiv.com/jobguide/warrior/. Add explicit English-name aliases for these two statuses to PvE action 16464, validating the expected action name and non-PvP row in the installed game data before borrowing its icon. Preserve the existing Doton alias and fallback behavior. This is presentation-only; it does not change healing attribution, tick matching, skill labels, amounts, filtering, or aggregation. The specific reported event has not been captured, so the exact runtime icon path and fix still require in-game confirmation. Version 1.4.1.30 compiled and passed automated tests; test the icon in game; if the symptom persists, inspect the Periodic icon trace and original combat record to identify the actual row rather than adding speculative aliases.

### Reported alliance DoT gaps — 2026-12-08

Maintainer reports intermittently absent High Thunder/High Thunder II ticks in a 24-player alliance with many active DoTs and another Black Mage; earlier alliance testing was limited. Code review confirms named source-less shared statuses are deliberately suppressed (A08/A11), combined/no-match ticks require a positive owned status share, and no screen-log callback means no built event. These are possible paths, not a proven regression. Square Enix patch 5.3 increased alliance boss server status capacity to 200 (https://na.finalfantasyxiv.com/lodestone/topics/detail/dec171b9aa6a9b86ea8c3229b193f6c354e4dc8e); FFXIVClientStructs StatusManager exposes 60 client slots, so a client snapshot cannot be presumed complete. Dalamud ObjectTable rejects 0 and 0xE0000000 as entity IDs. Normalize this sentinel to absent source for periodic packets only, retain raw Net values, and add normalized DoT packet and explicit rejection traces, including zero-owned or unavailable snapshots. Same-name ambiguity and known foreign veto remain unchanged. No cache size increase or packet-only generation without evidence. Regression checks passed in published 1.4.1.30; live result remains pending. See the targeted capture instructions in docs/COMBAT_VALIDATION.md.

### Periodic observation checkpoint — 1.4.1.31

Opt-in ProcessHotDot observation, independent bounded clipboard recording of network ticks, native ticks and self-sourced damage screen callbacks (including near misses), and standalone count comparison with complete-session validation. No new combat events are produced and no ownership policy is changed. Native modes remain raw; mode 3/4 classification is a working hypothesis. Capture and hook availability still need compilation and in-game verification. See docs/AETHERMETER_RESEARCH.md.

### Occult Crescent live evidence — 1.4.1.31

A complete 102.031-second, 137-record session confirms network/native agreement for 28 damage and 22 healing observations (same timestamp, target, amount, mode, source and status); all 28 damage observations have eligible screen callbacks. Seven additional native mode-11 observations are not classified as damage/healing. One target has 21 unnamed damage observations with own Thunder visible; 14 were built as estimated High Thunder, seven suppressed when the apparent source was foreign. The stream is approximately one event per three seconds with rotating source IDs, strongly suggesting a combined total. The exact per-player split is not independently known. No native-hook switch is justified by this recording alone. Add an off-by-default experimental bounded target history requiring mixed snapshot, source membership, observed source ownership, at least three consecutive observations 2–4 seconds apart and both owned and foreign sources. An interruption, named/unknown tick, burst, or missing status evidence resets confidence. Estimate only the owned fraction, keep tilde and no critical modifier; no additional output source is enabled. Repeated separate ticks spaced like the heuristic can still be misclassified, so this is opt-in. The first foreign tick before confirmation can still be suppressed. Compile 1.4.1.32 and test with checkbox enabled; inspect source-membership diagnostics. Actual captured IDs and log not retained.

### Crowded encounter follow-up — 1.4.1.32

Complete 514.406-second recording: 5,090 records, 392 network/native mode-3 observations and 1,813 network/native mode-4 observations. Network and native multisets agree by target/source/status/amount (timestamps can differ). 388 eligible screen callbacks match the damage messages by target/amount, unique in this recording and within 15 ms; four named foreign status-861 observations have no matching eligible callback. 51 other screen candidates are ineligible. Fourteen Thunder events were built, totaling 104,804 recorded damage (eight estimate-marked, six without estimate marker). 95 matched unnamed foreign-source observations with owned Thunder present were not built; 94 had apparent-source membership at network observation. The capture does not record whether the experimental checkbox was enabled. Offline simulation of the existing cadence policy using packet-time membership in place of live screen-time membership would permit six foreign observations; none were actually built, so enabled state or a live-input difference is unresolved. The source can rotate entirely among foreign players while owned Thunder remains active, and can then remain constant for long stretches. 1.4.1.33 replaces the ownership-class rotation requirement with distinct valid source IDs, leaving the same mixed snapshot, source membership, cadence, minimum count, capacity, named/unmatched reset and opt-in constraints. An offline simulation of the revised policy on matched observations predicts 41 additional estimates (322,330 estimated damage), not an independently validated actual damage total or an executed C# replay. Named foreign ticks remain rejected; same-source-only and closely spaced separate streams cannot establish confidence. A staggered individual stream can still resemble this pattern, so keep experimental mode off by default. Record nullable CrowdedEstimateEnabled on screen observations; old files decode as unknown. Do not retain raw capture or actor IDs in the repo. No production event-source change. 

### Crowded encounter follow-up — 1.4.1.33

Complete 230.938-second recording, 2,932 records: 157 network and 157 native damage observations agree by target/source/status/amount. 155 eligible screen callbacks match uniquely by target/amount and exact timestamp; two named foreign status-861 observations have no matching callback. Experimental mode was true at all 155 callbacks. Of 49 unnamed mixed-status observations with one owned Thunder, nine built estimate-marked Thunder events (73,507 estimated damage), including three with explicitly foreign apparent source, four owned-source and two unknown-source observations. Forty foreign-source mixed observations were suppressed, of which 37 had apparent-source status membership at network observation. A single target repeatedly receives unnamed totals approximately every three seconds with 11–13 classified DoTs and a constant apparent foreign source. Rotation-only inference therefore cannot cover this case. No exact per-player split is available.

1.4.1.34 retains the opt-in cadence/rotation rule and adds an alternative requiring at least eight classified statuses in each of three consecutive eligible mixed observations. The same 2–4s gap, ownership, source membership, unnamed-status and lifecycle guards apply. Dropping below eight resets the dense streak but not independent rotation evidence. Eight is a deliberately conservative experimental threshold, not a discovered server guarantee. Offline Python simulation in screen-callback order, using network membership as a proxy for live screen membership, permits three foreign estimates under the old rule and 26 under the revised rule (23 additional estimates, 185,036 estimated damage using captured fractions and truncation). This is not a production C# replay, independent damage reference or proof of attribution accuracy. Same-source individual ticks can still satisfy the new heuristic. Keep disabled by default, do not enable for named effects, and do not change native-hook authority. No raw capture or actor IDs retained in the repository. New dense-stream regression fixtures cover warm-up, density drop, bursts, missing evidence, ownership loss and gap resets. Compile and verify in game before further promotion.

### Periodic architecture reset — 2026-12-09

The maintainer questioned the repeated cadence/source/density patches. Agree that the existing single-message ownership veto is the wrong decision boundary for combined ticks. Stop extending MixedDotEvidence; do not ask for another .34 experiment. Keep stable output behavior until the replacement is integrated. Independently implemented GroupedPeriodicAttribution and standalone fixtures, with no production caller, version bump or upstream code import. The candidate accounts for named, source-covered, combined-estimated and unresolved portions of each input group. It has no cadence, rotation or status-count threshold. All observed source coverage is conditional on the visible status snapshot, not proof of server-side completeness. The next milestone is a single authoritative outgoing DoT collector with bounded target/frame batches, per-source/status snapshots, named-event overlap handling, recently expired effect evidence, and output adaptation; preserve incoming damage, healing, direct hits, icon/filter behavior and legacy fallback without double emission. The previous captures have only own/total counts and apparent-source membership, not complete source/status snapshots or frame IDs; they cannot validate the new grouped resolver. Test pure logic and collection/authority transitions before requesting a new live build. C# tests added but not executed here; no local .NET SDK. The pending .34 runtime code remains unchanged, and the previous experimental switch stays off by default. No raw user capture uploaded.

### Grouped outgoing DoT integration — 1.4.1.35

Supersedes the .32–.34 cadence/density experiments, which are removed from runtime and regression suite. The session-only **Use new grouped DoT engine (experimental)** option in Alliance periodic diagnostics activates the already live-verified ProcessHotDot hook even without recording. It is off by default and reset at zone/login/logout or factory reset. Enable after entering the encounter zone, before fighting; switch only outside combat. In this mode native mode-3 messages on non-local targets are the single authority for outgoing periodic damage. The old eligible non-local DoT screen branch consumes its tick correlation but emits nothing. Incoming/local-target processing, direct damage, healing, shields and native hide settings retain their previous paths. Disabling or unavailable hook restores legacy strict attribution. Native modes other than 3 are not interpreted by the replacement; an outgoing screen tick without a corresponding mode-3 observation can be missed while enabled, rather than producing a duplicate. Native critical/direct-hit flags are not independently validated; grouped ticks do not claim those modifiers.

One framework update settles each bounded target window (2048 observations, 128 targets, 128 classified effects per snapshot). The first pre-original snapshot contains all classified source/status instances including foreign/unresolved ones. No arbitrary cadence, rotation or status-count eligibility threshold. Observed complete source coverage preserves per-source totals; incomplete coverage is a combined interpretation, marked estimated, not a protocol guarantee. Named explicit foreign effects remain foreign. Recently observed unique status can recover an explicitly reported missing source only within 4.5s, with all current sources represented and no unnamed-source input; no expired status is added to an ambiguous aggregate. Bounded recent snapshots are cleared at lifecycle boundaries. Allocation uses measured weights with mean fallback and deterministic largest-remainder rounding; named and single-status source-covered values update historical averages, not aggregate estimates. Equal amounts are not deduplicated. Separate owned status allocations are queued with normal icon/filter fields; combined totals may now produce individual status lines rather than one combined label. On capacity or exception, discard the affected collection window instead of attributing an incomplete pool; diagnostic reports expose drops. Framework windows and client status snapshots are not guaranteed complete, and source coverage/expiry recovery can misattribute; independent parser comparison and stress profiling remain necessary. 

Dedicated recording now includes grouped-mode state, window IDs, raw ticks, effective status snapshots, allocations and own amount actually queued. Offline --periodic-report replays the resolver and checks allocation/output conservation. Capturing starts/stops at encounter edges; leave several seconds after fighting for pending groups to settle. The grouped engine is not enabled by merely starting a diagnostic capture. No raw user capture is committed. Build and live verification are pending, and no existing release is overwritten. 

### First grouped outgoing DoT live validation — 1.4.1.35

Complete 259.297-second session: 2,602 JSON records, grouped mode enabled throughout. Network/native multisets agree for 257 damage and 757 healing observations. All 257 native mode-3 messages match the grouped inputs by window, target, normalized source, status and amount. All groups contain one native message per target; this capture therefore does not exercise same-target multi-message grouping live. All groups contain a nonempty classified snapshot (maximum 10 effects). There are 254 eligible screen callbacks matching native damage by target/amount multiplicity, two ineligible near-miss candidates, and three unmatched native messages (all explicitly named foreign status 861). No screen candidate built a combat event. Group settlement timestamps were 15–32 ms after native observation. No recovered expiry cases. The native-to-group and per-group queued-output checks found no loss or duplicate among recorded inputs; actual drawing/filtering not observed.

Input and allocation totals both 6,600,841; every group conserves its raw amount and its recorded own queued amount. Forty-eight local Thunder allocations: 4 source-covered status-3872 (27,750 damage), 33 aggregate-estimated status-3872 (179,300), and 11 aggregate-estimated status-3871 (95,806). Total 302,856 queued damage, 275,106 of it estimated. Of 58 unnamed groups with owned Thunder visible, 48 emit local allocations, including 43 with explicitly foreign apparent sources (268,215 estimated damage). Strict foreign-veto logic would allow at most five of these 58 groups; that is a same-capture policy comparison, not a simultaneous run of the old executable. Ninety-nine other groups contain owned Thunder in the snapshot but are explicitly named foreign effects and correctly do not credit it. Ten unnamed mixed groups with owned Thunder are fully unresolved because their valid foreign apparent source is absent from the classified snapshot. Across all targets, 26 groups (1,441,549 raw damage) remain unresolved. Do not equate this withheld total with lost local damage.

Every captured snapshot weight is zero. Current target-specific calibration needs three recent source/status samples on the same target, and the statuses with named samples in this session generally are not part of the unnamed pools. The current combined estimates therefore use equal allocation, not empirically learned per-effect ratios. Independent Python replay of the observed single-input, unweighted, non-recovery cases reproduces all 257 allocation arrays exactly; this is not execution of the C# replay CLI or independent truth for individual contributions. CI for the published build independently passed the synthetic grouped resolver and collection/expiry/authority fixtures. Named-only periodic effects may contaminate the generic snapshot denominator in some cases; the capture shows status 861 both in generic snapshots and as named messages, but this does not establish a universal exclusion rule.

Decision: retain 1.4.1.35 unchanged. Do not introduce another cadence/density rule or blindly treat missing apparent sources as combined damage. Investigate the missing source's status classification / visibility and distinguish named periodic families before changing the allocation model. Validate single-caster and two-caster cases and compare synchronized reference meter per-status damage in crowded content. Learn across targets only if evidence shows the scope is appropriate, with estimates explicitly marked. Do not promote the experimental engine to default or require another build based on this capture alone. No raw capture or actor IDs retained in the repository. 

### Grouped attribution follow-up — 1.4.1.36

Maintainer reports improvement but incomplete recovery in .35. Re-inspection of the 58 unnamed local-Thunder groups confirms ten withheld groups have mixed owned/foreign visible effects and an apparent source absent from that classified list. Aethermeter's independently reviewed approach considers coverage of visible casters rather than requiring exact equality of reported and visible source sets. In .36, if every visible source is covered, retain per-source amounts and keep any extra unmatched source separately unresolved. If coverage is incomplete, a mixed owned/foreign visible snapshot supports an aggregate estimate even if an apparent source is absent. A missing source with a nonmixed snapshot still does not justify crediting the whole amount to the local player; conflicting ownership, absent/empty snapshots and ambiguous named overlap retain the old guards. This is a visible-pool estimate: hidden/unclassified effects can bias it and source coverage is not proof of exact attribution. Explicitly named foreign ticks are unchanged. No cadence/density rule and no second output authority.

Use an independent grouped calibration instance with bounded existing sample capacity/60-second lifetime. A target-specific weight requires three samples; otherwise use a source/status prior across targets starting from one observed sample. Train only from explicit named or single-status source-covered values, never estimates or expiry recoveries; for repeated covered raw ticks use their individual values, not the grouped sum. Reset grouped calibration at authority changes and existing actor lifecycle boundaries. Values vary by target, buffs, gear and crits; the cross-target prior is approximate. No residual-learning or potency-based assumptions added. Unknown weights still use the mean of known weights or equal shares when none are known.

Independent Python single-message replay of .35 capture using recorded snapshots, revised mixed-pool policy and prior observations in chronological order predicts 58/58 rather than 48/58 local-Thunder groups and 385,617 rather than 302,856 queued estimated/source-covered damage. All ten unresolved local mixed groups become eligible. Thirty-seven of 58 groups have at least one previous source/status sample within 60 seconds, but only two have differing known weights; the sample prior often cannot distinguish contributions. These are offline estimates and not independent parser accuracy, not executed C# replay, and not a promise of complete live recovery. New regression fixtures cover missing apparent sources, extra uncovered sources, own-only rejection, historical policy replay, cross-target calibration scope, repeats, expiration, and estimate rejection. Capture codec version 2 uses revised policy, historical v1 captures retain original resolver veto in report. Grouped mode remains experimental/off by default. Compile and verify; no raw capture or actor IDs retained. 

### 1.4.1.36 live validation — 2026-12-09

Complete 423.203-second session, 4,826 records; grouped mode true throughout recorded native/screen/group observations. 466 mode-3 network records, 466 native records, 466 groups with one input each, 460 eligible screen records and no legacy built ticks. 1,424 network and 1,424 native mode-4 observations. All groups conserve their input amount and recorded own queued amount. All 99 unnamed groups containing owned Thunder (status 3871 or 3872) in the effective snapshot produce an owned Thunder allocation, totaling 672,655 estimated damage (78 status-3872, 21 status-3871; all aggregate-estimated). 51/99 snapshots have at least one positive learned weight, 15/99 have differing positive weights. No expiry recovery observed. Maintainer reports the missing-tick issue appears resolved. This is coverage of observed snapshots, not proof of actual damage accuracy or absence of unobserved ticks. Keep current runtime unchanged, grouped mode remains experimental until independent parser and broader validation. No raw capture or actor IDs retained.

### 1.4.1.37 icon packaging correction

Maintainer still sees the installed-plugin default question-mark icon. Reviewed Dalamud PluginImageCache and PluginInstallerWindow: installed third-party entries supply the local manifest, and normal installed plugins fetch IconUrl rather than the dev-only local images path. Prior workflow compressed the package before setting IconUrl on the catalogue manifest; source manifest also lacked the property. Correct source manifest, write revision-pinned raw icon URL into packaged manifest before compressing, re-open final archive and assert icon metadata and image presence. Catalogue uses the same URL, existing .36 release download links stay unchanged until .37 publication. Pin URL to the commit containing the supplied PNG; subsequent builds derive its last modifying commit. No combat C# changes. New version necessary to replace the installed manifest via normal update, not overwrite the existing release. CI and installer appearance remain unverified.
