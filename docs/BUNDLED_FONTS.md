# Bundled fonts

Two bundled fonts are available under General > Display > Master font or an individual scroll area's font picker. The VI and XIII presets select their matching font and motion together; users can still change font and animation independently.

| Font | Original source | Copyright / declared license | SHA-256 |
| --- | --- | --- | --- |
| Final Fantasy 3/6 Font (VI) | [Veylon on FontStruct](https://fontstruct.com/fontstructions/show/324181/final_fantasy_3_6_font), maintainer-supplied TTF | TTF metadata: Copyright Veylon 2010, CC BY 3.0; see [attribution](../ToucanTally/Fonts/Bundled/FinalFantasy36-CC-BY.txt) | `ff292f53d24fc2a5f18e7f21e1c8613a943ae7d8f7ff3ec751f25579fc372b45` |
| Chakra Petch Bold Italic (XIII) | [Google Fonts at c011968d](https://github.com/google/fonts/blob/c011968d86a629939a4fd8b62a3b18549db0d855/ofl/chakrapetch/ChakraPetch-BoldItalic.ttf) | The Chakra Petch Project Authors, SIL OFL 1.1; see [ChakraPetch-OFL.txt](../ToucanTally/Fonts/Bundled/ChakraPetch-OFL.txt) | `bf012ce1894ffcf7d32d3e6548b90df7c40f30161b5cc295eb54ff61c21fab19` |

Both font files are byte-for-byte unchanged; VI's filename was normalized for packaging. The VI community font's uploader describes it as a contribution of additional characters to a pre-existing typeface; the copyright and license statements above are the ones embedded in the supplied TTF, not an assertion about ownership of the original game's typography. Font licenses are separate from the plugin's AGPL source license.

Only VI and XIII use bundled game-inspired font presets. The Final Fantasy XIV classic preset restores the built-in Meidinger Mid game font without a bundled font. Older unavailable preset font selections fall back to the configured game font. User-supplied TTF/OTF files and the generic animation controls remain available.
