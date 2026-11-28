# List symbol font fixture

`FiraCodeNerdFontMono-Regular.ttf` is a 6,320-byte subset of the workstation's FiraCode Nerd Font Mono Regular face.
The repository's C# `smtool fonts subset` retains U+0020, U+2022, U+2610 and U+2611, shaping closure and source name IDs 0–14.
The source's SIL Open Font License is beside it. The fixture is used only by tests and does not ship in releases.
Tests load these bytes explicitly, so a fontconfig alias cannot substitute another family for the owner's font.

Source SHA-256: `53eebbaaa09c483ebb27fdd5cf21073cc4b760308e5d666728e9db2f41616c00`.
Subset SHA-256: `cb9e21c81a6ff9a626d5cb0dac4cef17e96a37c7768279127be4bf33f5dbcc8a`.

The existing Liberation Sans fixture covers bullets but lacks U+2610/U+2611, providing a negative control for real fallback.
CI installs Noto and DejaVu fonts; tests require the chosen face to contain each glyph, then compare the rendered symbol with that face.
Noto Color Emoji can supply boxes as colour glyphs: SVG's existing raster fallback preserves them without requiring a font at viewing time.
