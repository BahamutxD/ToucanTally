# Release-readiness audit — 2026-12-11

## Decision

Prepare .46 as a documentation and release-metadata refresh of the tested .45 runtime. Existing scope accepted for maintenance. No new runtime optimization or attribution change is justified by the reported behavior. This is a repository-wide release-oriented static review, not a formal security audit or an assertion of exhaustive line-by-line or native execution coverage.

Reviewed baseline: `1876e17dc949261b126499711d0e0303144d1be9` (published .45 runtime `ef009aa`). Repository inventory, source and test architecture, relevant implementation paths, configuration/migration, build/package workflow, manifests, docs and published release metadata inspected. Prior feature-specific code reviews and maintainer live validation supplement the current review.

| Area | Finding / disposition |
| --- | --- |
| Identity and compatibility | Separate assembly/internal name, command, settings and custom catalogue; original configuration migration leaves source files untouched. Retain all identities and the fork relationship. |
| Capture and attribution | Native action, screen and periodic hooks; bounded correlations, source ownership and separate grouped authorities. Wildfire and triggered-heal exclusions tested in prior milestones. Keep estimate labels and experimental opt-in. Native ABI and unobserved callback variants remain limitations. |
| Healing, shield and grouping | Directional cast counts plus explicit combined count; per-recipient shield pairing before presentation grouping; fixed support windows with ownership/status/execution guards. Maintainer confirms behavior. Timing and shield estimates remain approximate. |
| Lifecycle and resource handling | Hook/event disposal, zone/login cache resets, bounded observation/correlation storage and font disposal inspected. Presentation queue, manual aggregation and long-session font variants are not proved universally bounded; no observed stability issue. Avoid speculative rewrite. |
| UI and filters | Event category/area and skill filters, scoped theme, local settings, numeric formatting and native-text visibility reviewed. Routed is not necessarily rendered; small per-stream queue intentionally drops waiting lines under pressure. |
| Diagnostics and privacy | General log and structured recording are opt-in, bounded and local; raw debug output can include names; structured records include actor IDs. Keep captures private and do not claim anonymization or a full privacy/security certification. |
| Regression | Standalone test project exercises production correlation/attribution, support aggregation, codec/replay, formatting, ownership, profiling and capacity logic. Live hook decoding/rendering is not fully covered by these tests. |
| Release packaging | Published .45 release, catalogue and asset verified. Refresh manifest description; include license, provenance and source pointer in future packages, version-specific release notes; preserve existing no-overwrite publication guard. |
| License and AI provenance | Original attribution retained; upstream AI statement separated from Extended development record. No new asset introduced. Official Dalamud submission requires maintainer-written disclosure and separate approval. |
| Documentation | Current user/developer docs replace stale milestone-heavy instructions; exact original logs preserved as archive blobs. |

## Verified published baseline

[Workflow 48676867921](https://github.com/BahamutxD/ToucanTally/actions/runs/48676867921), job 149617149510, code `ef009aa14d8d7d7bb69bc5dfba32a402c335f662`: successful regression/stress/benchmark, SDK fetch, plugin build (0 warnings, 0 errors), package validation and publication. Stress fixtures reported 38,400 cast impacts, 38,400 periodic ticks, 19,200 heals and 4,096 overflow inserts. Release v1.4.1.45 is non-draft/non-prerelease, asset latest.zip 186,965 bytes; API-reported SHA-256 d94ac4538925071d0d1b03273327a9dd2c9c878a6a69d3621992096dccb1e6c5. Catalogue `2252f6c` points install/update/testing to that asset with API level 15. Asset metadata and successful package-validation logs verified; archive bytes were not independently downloaded/rehashed in this review.

## Limitations and release gates

- No claim of 100% event completeness, independently exact attribution, every job/path tested, or guaranteed future patch compatibility.
- Native hooks, game state, queue pressure and UI timing cannot be exhaustively verified without running the client. A new package/workflow test is needed for .46; no new tests were executed in this static review.
- The current published build uses mutable SDK/runner inputs. Prior performance/stress evidence is accepted by the maintainer; do not make further optimization a release condition.
- Official repository submission, security certification and detaching/renaming the fork are not part of this release. Original source and notices must remain available.
- Maintainer accepts 55/55 agreed roadmap objectives for maintenance; completion is a scope decision, not a numerical accuracy score. Reopen specific issues if actual symptoms are reported.

## Publication follow-up — 2026-12-11

Maintainer dispatched [workflow 48680864728](https://github.com/BahamutxD/ToucanTally/actions/runs/48680864728), job 149631041936, at `0f30aef5f3ec5eba3ad981636f6f114b3e31c656`. All regression, stress, benchmark, compilation, package-validation and publication steps succeeded. Build: zero warnings and zero errors. Published tag v1.4.1.46 targets that commit; catalogue `4a06d6147d44fa325e3a725ac03115d8036fa055` advertises 1.4.1.46. Release asset latest.zip is 188,165 bytes; API-reported SHA-256 9f8b04531d6236197138651ca27cd25f421102603e4542da79cafa6effa90055. Package bytes were not independently downloaded/rehashed. This verifies build and distribution, not a new in-game installation test. Runtime and test code are unchanged from .45. Release preparation gates are complete; maintenance continues as needed.

## Subsequent maintenance

This audit is a historical release-readiness checkpoint, not a new audit of each later runtime. The current published 1.4.2.14 source, successful workflow, regression decisions and outstanding in-game checks are recorded in the [maintainer handoff](MAINTENANCE_HANDOFF.md). Do not use the .45/.46 baseline as the latest package status.
