# ToucanTally Extended

**Customizable scrolling combat text for Final Fantasy XIV.**

ToucanTally Extended is an independently maintained plugin derived from [Toucan Tally by Astraea](https://github.com/astraeaffxiv/ToucanTally). Extended is maintained by [BahamutxD](https://github.com/BahamutxD/ToucanTally), with its own releases, configuration and support. It runs without the original plugin or an external combat parser.

[Releases](https://github.com/BahamutxD/ToucanTally/releases) · [Report an issue](https://github.com/BahamutxD/ToucanTally/issues) · [Documentation](docs/README.md)

## Installation

1. Open Dalamud settings with `/xlsettings`.
2. Under **Experimental > Custom Plugin Repositories**, add and enable this URL:

   ```text
   https://raw.githubusercontent.com/BahamutxD/ToucanTally/main/repo.json
   ```

3. Save settings, open `/xlplugins`, and install **ToucanTally Extended**.
4. Disable the original Toucan Tally before enabling Extended. Do not run both plugins together.

Normal updates use the same custom repository; no local compilation is needed. This is a third-party distribution, not an official Dalamud repository listing. On first launch, Extended attempts to import the original configuration and custom fonts without modifying the original files.

## Features

- Incoming and outgoing damage, healing, shields, misses, MP changes, local buff/debuff notifications, ability and spell casts, and killing blows.
- Configurable scrolling areas, static stacks, animations, normal/sticky text, colors, fonts, number formats, icons and critical/direct-hit markers. General > Text & names > Hit sizes adjusts critical, direct and critical direct hit text (115%, 110% and 125% by default; 100% keeps the base size). General > Icons includes optional ability icon borders; original status icons are always drawn at their native aspect ratio; Scroll areas includes moving-text entrance effects and optional soft or arrival glow. All six game font families are selectable (numeric fonts use Axis for missing characters), and Shadow is available alongside the normal outlines. The font picker also includes the open-licensed **Silver (Latin subset)** (Pixel Remaster), **Silkscreen Bold** (VI), **Jersey 15** (VIII), **Jersey 20** (IX), **Chakra Petch Bold Italic** (XIII), **Barlow Medium** (VII Remake / Rebirth), **Barlow Regular** (XV), and **Orbitron Bold** (upright geometric), distinct alternatives rather than assets from other games; see [bundled font credits](docs/BUNDLED_FONTS.md).
- Optional combat number display in General > Display: classic scroll areas, follow the recipient, or float from an approximate world impact position. Choose instant, accelerated count-up, stationary grow-and-fade, or a single vertical bounce independently, or use a game-inspired preset for Pixel Remaster, VI, VIII, IX, XIII, VII Remake / Rebirth or XV. Presets select the matching bundled font, outline, placement, animation and floating options together; font sizes, event colors and filters remain customisable. By default the selected modes apply to outgoing damage and incoming/outgoing healing (including HoTs); uncheck **Apply these modes to healing** to keep classic healing. World-anchored modes show individual recipients rather than cast-wide AoE totals; unidentified/off-screen targets fall back to their assigned area. Standalone shields and other categories retain normal routing.
- Vertical static areas can prefer the first slot. A free-slot margin of 2 means the nearest remaining text must be at least two normal row steps away; larger text must also physically fit. Normal and sticky text share the same margin, including in preview.
- Player and pet auto-attack icons, owned pet/summon attribution and named periodic effects.
- Automatic cast-based damage and direct healing aggregation, optional inclusion of self-healing, standalone shield merging and grouped HoT recipient-wave merging.
- Optional overheal display, hiding full overheals, and combining healing with a corresponding shield gain. General > Healing can hide Regen chevrons and estimate tildes on healing text only.
- Independent experimental grouped DoT and HoT engines; ambiguous overlapping owned DoTs can share one multi-icon damage notification. Optional spell/status filters and minimum amounts.
- Local opt-in diagnostics, structured recordings and development regression tools.

## Getting started

| Command | Purpose |
| --- | --- |
| `/toucanex` | Open settings |
| `/toucanex move` | Move and resize scroll areas; hold Shift to override snapping |
| `/toucanex debug` | Open diagnostics and experimental periodic settings |

Start with **General** to choose appearance and merging, **Scroll areas** to position text, and **Events** to select categories and destinations. Use the sample preview to adjust styling outside combat.

For party-wide healing totals, enable heal merging, automatic cast-based merging and **Include self in AoE healing and shield totals**; enable both corresponding incoming/outgoing categories. Automatic direct heals wait only when the packet confirms several impacts for the execution, then release on completion (with a 2s idle/5s hard fallback for missing impacts). Confirmed single impacts and uncorrelated direct heals bypass the timed merge window unless explicitly throttled; without automatic merging, the configured time-based merge window still applies. **Merge standalone shields from the same cast** controls separate barrier lines. Named owned HoT waves use the experimental grouped HoT engine; the grouped engines are independently opt-in in the debug window. Change experimental settings outside combat.

Ability and spell notifications are independently configurable under **Events > Your ability casts** and **Your spell casts** (spells are off by default). Both report server-confirmed execution, not cast start; weaponskills are excluded. Check the assigned area and Filters page if a notification is missing. Buff/debuff gain and fade notifications have their own settings. Smart and Granting Ability icon preferences use observed granting actions and current game-data links for both buffs and debuffs; notifications with no reliable matching ability retain their original status icon.

## Scope and limitations

Extended is a presentation plugin, not a DPS meter or an accuracy-certified combat parser. It does not need ACT or IINACT. Overlapping periodic effects, shield gauge changes and some ownership/overheal decisions require estimates; a tilde marks estimated labels when names are shown (unless the optional healing-symbol setting hides it for healing). Some events may be missed, filtered, delayed, split or dropped to keep text readable. The grouped engines remain opt-in and experimental. Native hooks can require updates after game patches.

Diagnostics are disabled by default. Share only short, relevant, reviewed recordings when reporting an issue: raw debug logs may include character names and other identifiers. Structured captures contain numeric actor IDs. See [troubleshooting and validation](docs/COMBAT_VALIDATION.md).

## Support development

ToucanTally Extended is free and open source. Community feedback helps improve the plugin and keep it maintained.

- [Report bugs or suggest features](https://github.com/BahamutxD/ToucanTally/issues).
- [Contribute code or documentation](https://github.com/BahamutxD/ToucanTally/pulls).
- Help validate changes by sharing reproducible test results and reviewed diagnostic logs when requested.

Thank you to everyone who contributes feedback, testing and improvements, and to the original Toucan Tally contributors.

## Development and license

Build and publication instructions: [release guide](docs/RELEASING.md). The [roadmap](ROADMAP.md) records the release scope and maintenance status. See [maintainer handoff](docs/MAINTENANCE_HANDOFF.md) for architecture, current behavior, regression history and expansion triage, and [patch compatibility](PATCH_COMPATIBILITY.md) for game-dependent assumptions. Source and modification history are public in this repository; release tags identify the corresponding source.

Original creator: **Astraea**. Extended maintainer: **BahamutxD**. Original request: **Nihal**. Inspiration: **Parrot** for World of Warcraft.

Extended is a derivative of the original project, not an official release by its creator. Original credits and history are retained. Licensed under [GNU AGPL-3.0-or-later](LICENSE), as specified by the project. See [AI assistance and provenance](AI_DISCLOSURE.md).

Final Fantasy XIV is a game by Square Enix. This project is unofficial and is not affiliated with Square Enix or the Dalamud team. Use of third-party tools is subject to the game's rules.

Support me on Ko-Fi https://ko-fi.com/bahamutxd
