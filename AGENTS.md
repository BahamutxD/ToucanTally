# Repository maintenance instructions

ToucanTally Extended is an independently maintained FFXIV scrolling combat text plugin. The maintainer has accepted the current feature scope and performance; focus on polish, reproducible bugs and game/API compatibility, not speculative features or parser parity.

## Start here

1. Read [docs/MAINTENANCE_HANDOFF.md](docs/MAINTENANCE_HANDOFF.md) for the architecture, current decisions, regression history and next expansion triage.
2. Read [PATCH_COMPATIBILITY.md](PATCH_COMPATIBILITY.md) before touching game-specific logic or native hooks.
3. Use [docs/COMBAT_VALIDATION.md](docs/COMBAT_VALIDATION.md) for reproducible captures, evidence and tests; [docs/RELEASING.md](docs/RELEASING.md) for build and publication; [ROADMAP.md](ROADMAP.md) for scope.
4. Review the current main HEAD and relevant code before editing. The archive is evidence of previous work, not an open task list.

## Guardrails

- Keep combat attribution, event authority, estimates, presentation grouping and icon resolution separate. Never infer ownership from a display icon or action name alone. Preserve known foreign/ambiguous ownership vetoes and estimate markers.
- Do not enable both legacy and grouped output for the same periodic event; grouped DoT and HoT authorities remain independent and opt-in.
- Keep actual observed totals; combine ambiguous individually estimated owned DoT components rather than inventing precise individual damage.
- Preserve exact execution/recipient shield pairing and the event-driven AoE completion rule. Never send ordinary direct heals through the long shield or AoE waits.
- Prefer current game-sheet relationships and validated aliases over broad numeric or name guesses. Put patch-sensitive exceptions in GameDataRules/PeriodicIconAlias and record their evidence and fallback.
- Native hooks are the most patch-sensitive code. Verify ABI/signatures and live observations before claiming compatibility. A successful build alone does not establish correct game behavior.
- Keep installation identity, persisted numeric event IDs, configuration migration, custom repository URL, original attribution and AGPL license stable. No renaming or detaching the fork without a migration decision.
- Respect the existing performance profile: bounded queues/caches, no always-on verbose logging, no speculative large refactors. Do not commit raw/private captures.

## Working and handing off

- Make targeted changes with regression cases in tests/CorrelationTests. Run the tests and package build when available; state precisely if not run. Distinguish source review, synthetic tests, CI and maintainer-confirmed gameplay.
- Update the handoff/compatibility guide when a fix depends on an observed game behavior, failed approach, special exception or temporal invariant. Include the relevant version, commit and remaining verification; do not mark a symptom resolved without evidence.
- Work on main per the maintainer's workflow. Check the current head, commit coherent changes, bump the version for release-bound runtime changes and leave the build/publication dispatch to the maintainer unless explicitly requested. Documentation-only handoffs need no runtime version bump. Never manually advertise an unpublished package in repo.json.
