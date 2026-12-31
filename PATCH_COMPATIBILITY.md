# Patch compatibility

This checklist records assumptions, not guarantees of future compatibility. See [maintainer handoff](docs/MAINTENANCE_HANDOFF.md) for why these decisions exist, exact code entry points and regression scenarios.

## Native interfaces (highest priority)
- Check Dalamud SDK/API and FFXIVClientStructs compatibility before loading. Verify ActorControl, ActionEffect, ScreenLog and ProcessHotDot hook signatures and availability. A resolved address alone does not establish a correct signature.
- ActorControl categories 0x604/0x605 and argument layout, periodic modes 3/4, effect flags and extended amounts in Hooks/Effects.cs are observed protocol assumptions. Validate against fresh captures.
- Check ownership and pet entity resolution, including despawn and zone boundaries.

## Game-specific rules
- Events/GameDataRules.cs: action icon aliases (Earthly Star, retaliation), elemental summon attack IDs and expected English names, proc aliases, Wildfire 861 and triggered heals 1219/1220/2685/2604 (Kardia). The latter affect event authority, not just appearance. Review before enabling grouped periodic output after a major patch.
- Events/PeriodicIconAlias.cs: Nascent Flash/Glint and Doton; Names.cs validates the destination action name. Summon mappings likewise validate source names and unique destination icons. Legacy numeric icon alias destinations and explicit proc action IDs now require matching English PvE action names. Legacy alias source IDs still require manual review; mismatched destinations fall back to no alias.
- Status notification icons (buffs and debuffs): Names.cs builds StatusIconIndex from current English Action and GeneralAction sheets (Action.StatusGainSelf, ActionProcStatus.Status for Smart proc icons, player/role eligibility, GeneralAction.Action). Smart proc rules apply only to beneficial notifications; validated status aliases and observed canonical granting actions take priority over internal helper icons. Learned/role actions outrank internal action variants; same-tier ambiguity is resolved only by a matching linked name, otherwise it falls back. GameDataRules.GrantingActionName maps differently named Opposition and Wheel of Fortune to unique learned actions from the current sheet. Ambiguous mappings or status-only effects retain the real status icon. StatusNotificationMemory consumes pending local status application evidence, expires unused evidence after 10 seconds, and retains the observed action through same/unknown-source refreshes and fade; a different known source clears it. After patches, verify both gains and fades, Sprint, revived/Weakness and enemy debuffs; debug trace records resolution origin. The game sheets do not contain a complete reverse mapping for every status. Periodic DoT/HoT icons share the granting-action resolver (without Smart proc selection); aliases take priority over internal effect icons, observed learned actions are preferred, and the old unique PvE name fallback is retained only for unmapped periodic effects. Verify Collective Unconscious/Wheel of Fortune and Celestial Opposition/Opposition on both ticks and notifications. No part of this resolver establishes combat ownership or tick authority.
- Events/AutoAttackIcons.cs: fixed presentation icons. Names.cs: placeholder icons, Addon row IDs, action categories (ability and spell execution notifications; weaponskills remain excluded), Dualcast trait lookup.
- Events/GameDataRules.cs: centralized English periodic and barrier description heuristics, called by Names.cs and Events/BarrierDescription.cs. Review new status wording and native named observations. Do not treat descriptions as authoritative mechanical metadata.

## Correlation assumptions
- GroupedDotWindow uses framework update boundaries, not server tick identifiers. Verify source coverage, missing sources, recovery and no duplicate output. Combined owned DoT notifications preserve estimated owned totals, not exact individual amounts.
- PeriodicCalibration uses recent empirical samples; unknown weights can still yield equal allocation internally. Never interpret estimates as exact combat accounting.
- ShieldTracker estimates net shield gauge increases, not individual barrier strength. Overlay shield pairing uses execution identity and a 3500 ms window, only for a matching recipient with positive barrier observation (or an already observed heal-associated shield) and enabled counterpart in the same display area. ShieldPairingExpectations retains these presentation-only observations for 10 seconds, including shield-first ordering. Ordinary direct heals bypass this window. Check mixed overheal, self/party, pure shields and existing barriers.
- CastMemory, HealMemory, SupportAoeBatcher and Aggregator use bounded correlation windows. Automatic direct-heal batching requires a positive execution ID and multiple expected impacts in the relevant direction (or opted-in combined self/party count); single or uncorrelated direct heals bypass the automatic merge delay. The existing 2s idle/5s hard fallback only applies to incomplete known executions; manual time-based merging, explicit throttles and HoT grouping are unchanged. Verify delayed impacts, repeated equal amounts and cast completion after patch.

## Release gate
1. Run correlation regression tests, stress tests and benchmarks via the build workflow.
2. Verify native hooks on the supported client; disable unverified grouped authorities rather than assume compatibility.
3. Capture representative direct damage/heals, pet attacks, periodic damage/heals, delayed/triggered effects, and barriers in solo and party contexts.
4. Review icon aliases against current sheets, check unknown effects and duplicate/missing notifications.
5. Check settings migration, rendering and clean unload. For optional floating damage, verify Dalamud object lookup/world-to-screen projection, target despawn, camera motion, area fallback, and burst limits; the actor-position anchor approximates impact position. Verify native-aspect, uncropped status icons and optional ability icon borders, moving-text entrance effects, directional shadow, numeric-font fallback and glow at different sizes/opacity. These effects change rendering only; old text style defaults remain neutral. Publish only after review.

Synthetic tests cannot establish native ABI compatibility or prove complete server-side attribution. Keep captures and documented exceptions current.

### Kardia maintenance (1.4.2.1)

Status 2604 overlaps named healing action 24285. Live capture showed normal and critical heals emitted twice through screen and periodic paths. Retain named screen authority using the existing triggered-heal rule; verify self and party Kardia after patches.
