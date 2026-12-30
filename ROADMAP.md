# ToucanTally Extended — release roadmap

**Release scope complete: 55/55 active objectives (100%).** This denotes completion of the agreed scrolling-text feature and validation scope, not a proof of perfect combat-event capture or a formal certification.

- Historical release baseline: **1.4.1.46**; see [Releases](https://github.com/BahamutxD/ToucanTally/releases) for the published version.
- Current published maintenance baseline: **1.4.2.14**, source `2082d09` and [successful build/regression/publication workflow](https://github.com/BahamutxD/ToucanTally/actions/runs/52666654347). The catalogue advertises this version. See [maintainer handoff](docs/MAINTENANCE_HANDOFF.md) for changes since .46, current verification, and expansion triage.
- Maintainer accepts current gameplay, summon support, healing/shield merging, performance and stability. Close the remaining technical milestones against their practical purpose and existing evidence. No additional tests are required merely to exhaust every theoretical case.
- A12 and T09 (external reference-parser comparison) were retired from the active scope on 2026-12-11. Historical tools remain optional.
- Subsequent maintenance includes combined ambiguous owned DoT presentation, shield pairing improvements, centralized game rules and icon destination validation. Existing installation identity is retained. Subsequent fixes also cover status/periodic icons, spell notifications, free-slot margins and direct-heal latency. Continue polish/compatibility only; no new feature backlog. See [patch compatibility](PATCH_COMPATIBILITY.md).

## Completed objectives

| ID | Objective | State |
| --- | --- | --- |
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
| P17 | Performance benchmark measurements | Implemented: component benchmarks and sustained live profiling completed; maintainer accepts current performance |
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
| S01 | Active pet ownership | Implemented |
| S02 | Temporary ownership memory | Implemented |
| S03 | Missing caster recovery in action hooks | Implemented |
| S04 | Delayed periodic attribution | Implemented: preserve known source ownership at packet time |
| S05 | Missing caster recovery in combat text | Implemented: unique named action impact recovery |
| S06 | Special summons | Implemented: prior recorded ownership/routing checks for Astrologian, Scholar, Summoner, Machinist and Dark Knight; maintainer additionally confirms Beastmaster testing and accepts summon behavior |
| S07 | Indirect damage | Implemented: Wildfire fix validated in grouped and legacy scenarios; other indirect cases are maintenance as reported |
| S08 | Duplicate prevention validation | Implemented: targeted duplicate-prevention safeguards and regression/live checks accepted; no universal completeness claim |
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
| T08 | Recorded combat replay | Implemented: output/correlation/periodic replay and reports shipped and regression-tested; full native packet replay is outside release scope |
| T10 | Stress testing | Implemented: synthetic suites passed; sustained live sample covers 46,727 frames over 863.56 s, 510 dequeued events, zero capacity evictions; maintainer accepts stability and performance for release; extreme burst density and native hook/GPU costs not independently measured |
| T11 | In-game validation | Implemented: maintainer accepts normal gameplay behavior; existing live evidence retained, no exhaustive job/encounter claim |
| U01 | Player and pet auto-attack icons | Implemented: build passed; maintainer confirms player and actual pet auto-attack icons work in game |
| U02 | Consolidated AoE healing and shields including self | Implemented: .45 build and regression suite passed; maintainer confirms direct healing, HoT and shield behavior in game |

## Maintenance

Fix reproducible user-visible issues and game/API compatibility problems when reported. Prefer small reviewed commits with targeted regression coverage; preserve attribution and estimate markers. Maintain the standalone design and AGPL license. Work on main, verify HEAD, bump the version for release-bound changes, and leave build/publication dispatch to the maintainer. Do not require parser parity, exhaustive native replay, repeated accepted gameplay checks or speculative performance optimization.

Remaining limitations are documented in [release audit](docs/RELEASE_AUDIT.md) and [validation guide](docs/COMBAT_VALIDATION.md). The [historical development roadmap](docs/archive/ROADMAP.md) preserves the full checkpoint history and original evidence; its older pending statuses are superseded by this document.
