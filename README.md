# ToucanTally Extended

**A customizable scrolling combat text plugin for Final Fantasy XIV.**

ToucanTally Extended is an independently maintained fork of **[Toucan Tally by Astraea](https://github.com/astraeaffxiv/ToucanTally)**, extended and maintained by **[BahamutxD](https://github.com/BahamutxD/ToucanTally)**. The original project was requested by Nihal and was inspired by the World of Warcraft addon Parrot.

The fork expands the original with additional UI customization, experimental DoT/HoT attribution, shields, healing display improvements and automatic hit merging. The game’s own floating text can be hidden and replaced with scrolling text areas you arrange yourself.

> **Important:** Disable the original Toucan Tally before enabling ToucanTally Extended. The two plugins should not be active at the same time. For issues with this fork, use the [Extended repository](https://github.com/BahamutxD/ToucanTally), not the original author's issue tracker.

## Install without compiling

The plugin can be installed from a custom Dalamud plugin repository.

1. In FFXIV, open Dalamud settings with `/xlsettings`.
2. Under **Experimental > Custom Plugin Repositories**, add this repository URL:
   ```text
   https://raw.githubusercontent.com/BahamutxD/ToucanTally/main/repo.json
   ```
3. Enable the repository and save the settings.
4. Open the Dalamud plugin installer with `/xlplugins`, find **ToucanTally Extended**, and install it. If it does not appear immediately, reopen the installer or restart the game.
5. Disable the original Toucan Tally if it is still installed.

Updates are distributed through the same custom repository. **No local build is required** for normal installation. You can also find published builds under [Releases](https://github.com/BahamutxD/ToucanTally/releases).

On the first launch, Extended attempts to import the original Toucan Tally configuration and custom fonts. The original files are left untouched. You can choose the traditional Dalamud appearance or Extended's custom dark UI theme in the settings window.

## Features

- **Customizable combat text:** choose which outgoing and incoming damage, healing, buffs, debuffs and notifications appear.
- **Scroll areas:** configure independent positions, fonts, colors, icons, text alignment and animation styles. Static vertical stacks begin at the opposite edge (bottom when growing up, top when growing down).
- **Typography:** built-in game fonts or your own `.ttf` / `.otf` fonts; configurable outlines and sizing.
- **Compact presentation:** hide ability icons or names, change number formats, customize critical/direct-hit markers, and adjust auto-attack visibility.
- **Periodic effects:** improved tracking and naming of damage-over-time and heal-over-time events, including overlapping statuses.
- **Heals and overheal:** outgoing HoT display, optional overheal amounts, and merge settings.
- **Shields:** show estimated barrier gains as their own events; optionally combine healing and shields from the same action.
- **Automatic multi-target merging:** group relevant AoE damage and healing events from one action.
- **Filters:** hide specific abilities or status effects, or suppress low numbers.
- **Debug diagnostics:** inspect received effects and shield gauge changes when troubleshooting.

**Accuracy note:** Shield amounts are estimated from changes in the game's shield-percentage gauge, not measured as a separate exact shield amount. Shield updates may be delayed or missed, and overlapping barriers are difficult to attribute. DoT/HoT attribution and splitting among overlapping statuses may also be approximate. AoE grouping and heal/shield pairing use timing and identity heuristics. These are convenience features rather than a combat parser.

## Commands

| Command | Description |
|---|---|
| `/toucanex` | Open the configuration window |
| `/toucanex move` | Move or resize scroll areas; snapping can be overridden with Shift |
| `/toucanex debug` | Open diagnostics |

## Settings

- **Home:** starting point with quick links to the main settings pages.
- **General:** native text visibility, master fonts, number and icon options, healing, shields, merging and reset.
- **Scroll areas:** area positions, dimensions, regular/sticky text styles, animation and icon settings.
- **Events:** visibility, assigned area, color, merging, and minimum amounts by event type.
- **Modifiers:** critical hit and other modifier styling.
- **Filters:** skill and status visibility rules.
- **About:** original creator, fork maintainer, license and links to both GitHub repositories.

## Developer information

The source is available in this repository. The plugin uses Dalamud and FFXIVClientStructs to observe combat text, action effects and periodic ticks.

To compile for development, you will need the appropriate .NET SDK, Dalamud development environment and FFXIVClientStructs dependencies:

```powershell
dotnet build ToucanTally/ToucanTally.csproj -c Debug
```

Release builds are produced by the [GitHub Actions workflow](https://github.com/BahamutxD/ToucanTally/actions). This is separate from the public installation procedure above.

## Credits and source projects

| Role | Credit |
|---|---|
| Original creator | **Astraea** — [Original Toucan Tally](https://github.com/astraeaffxiv/ToucanTally) |
| Extended fork maintainer | **BahamutxD** — [ToucanTally Extended](https://github.com/BahamutxD/ToucanTally) |
| Original request | **Nihal** |
| Inspiration | **Parrot** for World of Warcraft |

This fork retains the original author attribution, repository history and license. It is not an official release of the original project.

## License and AI disclosure

Licensed under **GNU AGPL-3.0-or-later**. See [LICENSE](LICENSE) for the full terms and [AI_DISCLOSURE.md](AI_DISCLOSURE.md) for the project's AI disclosure.
