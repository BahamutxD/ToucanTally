# Bundled fonts

Three bundled and two local preset fonts are available under General > Display > Master font or an individual scroll area's font picker. The VI, VII, VIII, IX and XIII presets select their matching font and motion together; users can still change font and animation independently.

| Font | Original source | Copyright / declared license | SHA-256 |
| --- | --- | --- | --- |
| Final Fantasy 3/6 Font (VI) | [Veylon on FontStruct](https://fontstruct.com/fontstructions/show/324181/final_fantasy_3_6_font), maintainer-supplied TTF | TTF metadata: Copyright Veylon 2010, CC BY 3.0; see [attribution](../ToucanTally/Fonts/Bundled/FinalFantasy36-CC-BY.txt) | `ff292f53d24fc2a5f18e7f21e1c8613a943ae7d8f7ff3ec751f25579fc372b45` |
| FF8 (VIII) | [rustyworks/my-programming-font at 13c67ef](https://github.com/rustyworks/my-programming-font/tree/13c67ef51b72ec60f3527f8f050a5bad1247454c) | Tristanto, upstream Apache 2.0; see [license](../ToucanTally/Fonts/Bundled/FF8-APACHE.txt) | `a9e2be25959e6ed2aaffced36699ccdf16861f4b90a855d341ea42ed1cfb8a05` |
| Chakra Petch Bold Italic (XIII) | [Google Fonts at c011968d](https://github.com/google/fonts/blob/c011968d86a629939a4fd8b62a3b18549db0d855/ofl/chakrapetch/ChakraPetch-BoldItalic.ttf) | The Chakra Petch Project Authors, SIL OFL 1.1; see [ChakraPetch-OFL.txt](../ToucanTally/Fonts/Bundled/ChakraPetch-OFL.txt) | `bf012ce1894ffcf7d32d3e6548b90df7c40f30161b5cc295eb54ff61c21fab19` |

All three font files are byte-for-byte unchanged; VI's filename was normalized for packaging. The VI community font's uploader describes it as a contribution of additional characters to a pre-existing typeface; the copyright and license statements above are the ones embedded in the supplied TTF, not an assertion about ownership of the original game's typography. Font licenses are separate from the plugin's AGPL source license.

The provisional game presets and font alternatives were retired in 1.4.2.24 pending better fonts. VII, VIII and IX returned in 1.4.2.25 with the new selections. Previous VI selections map to the replacement; other retired bundled selections fall back to the configured game font. Local TTF/OTF files and the generic animation controls remain available.

## Local preset fonts (not distributed)

- VII Remake / Rebirth: Optima; copy your legitimately acquired `Optima Medium.ttf` (preferred), `OPTIMA.TTF` or `OPTIMA_B.TTF` into General > Display > Master font > Open fonts folder. The supplied archive has no redistribution grant, so no Optima file is included.
- IX: [Vivi by Khrone](https://fontstruct.com/fontstructions/show/1624531); copy your own `vivi.ttf` to the same folder. The supplied license prohibits redistribution; no Vivi file is included. Vivi lacks the caret glyph, so the existing glyph fallback may be needed for heal symbols.

The local preset tokens are saved in the configuration, resolve in the plugin's persistent fonts folder, and fall back to the configured game font while missing; the renderer retries local resolution at most every two seconds. Existing custom fonts elsewhere can still be selected manually.
