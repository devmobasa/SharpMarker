# Wayscriber 0.9 import sources

The reference was read at commit `c6c6afad9886cf7a93ee08020262bb2ea618c17d`; it was never built or run.

These MIT-licensed files are copied unchanged from its checked-in compatibility fixtures:

| Here | Wayscriber 0.9 path under `src/session/snapshot/fixtures/compat/` | Schema |
| --- | --- | --- |
| `v0.9.25.json` | `v0.9.25/lines-1.json` | 6 |
| `v0.9.25.json.gz` | `v0.9.25/lines-4.json.gz` | 6 |
| `main-a2bb723a.json` | `main-a2bb723a/lines-1.json` | 7 |

The Config import fixture is its unchanged `config.example.toml` (SHA-256
`9c5792bfb2094db8ff82d219334673910e9bd73d419d1c8f22ba399f8fc7f42b`). The Services wire-value tests retain the checked-in
main session envelope and replace its shape records using the serializer definitions below. Corrupt inputs are deliberate mutations.

| Source declaration | Wire contract used by the tests |
| --- | --- |
| `src/draw/shape/types.rs`, `Shape` | Externally tagged variant names; no `rename_all`, so `Arrow`, `BlurRect`, `Text`, etc. keep their case |
| Same file, `ArrowStyle`, `serde(rename_all = "kebab-case")` | `standard`, `pointy`, `curved`, `double` |
| Same file, `BlurStyle`, `serde(rename_all = "kebab-case")` | `gaussian`, `pixelate`, `secure`, `black-out` |
| Same file, Arrow `head_at_end` | Boolean; double style renders both heads regardless of this flag |
| Same file, `Arrow.label` (`ArrowLabel`) | Optional `{value, size, font_descriptor}`; value `1..int.MaxValue`, size points converted at 96/72 and clamped to 10–28 px, native badge font |
| Same file, `Shape::StepMarker` (`StepMarkerLabel`) | `{x, y, color, label: {value, size, font_descriptor}}`; imported as `CalloutShape` with native badge fill/ring, radius from size clamped to 2–500 px |
| Same file, `Shape::StickyNote` | `{x, y, text, background, size, font_descriptor, wrap_width?}`; imported as a `TextShape` note with contrasting ink and native default wrap width when omitted |
| Same file, stroke `serialize_points` / `serialize_pressure` | Coordinate tuples have two values; pressure tuples have three |
| `src/draw/shape/polygon.rs`, `PolygonKind` | Internally tagged `type`, kebab-case; e.g. `{"type":"freeform"}`; imported vertices own geometry |
| `src/config/types/board_grid.rs`, `BoardGridKindConfig` | `none`, `cartesian`, `isometric`, `isometric-dots` |
| `src/draw/font.rs`, `FontDescriptor` | String family/weight/style; named Pango weights and numeric weights rounded to the nearer hundred |
| `src/config/validate/fonts.rs` | Config permits normal/bold/light/ultralight/heavy/ultrabold and numbers 100–900 |
| `src/draw/render/text.rs`, `text_outline_color` | Rec. 601 contrast from known background, else text ink; card alpha 0.3 |

Pango's named `ultraheavy` is 1000; the native document supports at most 900, so that one saved-text weight is capped at 900.
Arrow labels and step markers use native badge typography rather than per-shape `font_descriptor`, clamp converted sizes/radii to native
limits, and advance per-page `NextArrowLabel` and `NextCallout` past the highest imported number (saturating at `int.MaxValue`).
The remaining mapped config tokens come from the complete example and their `serde` declarations in `src/config/enums.rs`,
`src/config/types/{toolbar,presenter_mode,session,export}`; they are never derived from native C# enum spellings.
