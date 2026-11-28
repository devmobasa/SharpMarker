# Chinese catalogue font fixture

`NotoSansCJKsc-Catalogue.otf` replaces an earlier subset that covered only the toolbar. It covers all shipped Simplified Chinese text areas:
overlay, daemon, services, commands, Settings, About and pickers. The original seven-scalar `NotoSansCJKsc-Spike.otf` stays unchanged.

Source: Noto Sans CJK SC Regular 2.004, collection face 2, copyright 2014–2021 Adobe.
Noto is a trademark of Google Inc. Licensed under the [SIL Open Font License 1.1](../../../../licenses/NotoSansCJK-OFL.txt),
with no Reserved Font Name. The subset retains source name IDs 0–14, including copyright and licence metadata.
The [font notice](../../../../THIRD-PARTY-NOTICES.md) records the same attribution. Neither fixture ships in binary releases.

Generated with system HarfBuzz 14.6.0 and the repository's C# `smtool fonts subset` command.
Regenerated on 2026-11-07 for the Touch Settings page, including 捏、摸、若 and 赖.
Regenerated on 2026-11-08 for touchpad pinch, adding 绕.
Regenerated on 2026-11-08 for text weight, adding 特 in 特粗体.
Regenerated on 2026-11-09 for list Help, adding 挂 in 悬挂缩进.
Regenerated on 2026-11-10 for damaged-copy recovery warnings, adding 唯 in 唯一.
Size: **361,040 bytes**. Generation input: **946 distinct non-control Unicode scalars**, including printable ASCII for caller arguments and
`骨直令` for the Simplified Chinese/Japanese form check. Shaping closure retains unencoded glyphs required by those language forms.

The 2026-11-10 monitor-page wording refresh leaves **945 catalogue scalars**: 己 is no longer used. No glyph was added, so the
existing subset is retained and still covers the entire catalogue.

Regenerated on 2026-11-14 for message settings, adding 央 and 您. The current input has **947 non-control scalars**;
the subset is **362,164 bytes**, SHA-256 `6dc43d6af36a58ddd0d1a378c71102881d28b2189380382d86df1a877f313a66`.

The 2026-11-18 Settings wording pass writes the decision position Top centre as 顶部居中, as the other position
choices do, which leaves **946 catalogue scalars**: 央 is no longer used. No glyph was added, so the existing subset is retained.

Regenerated on 2026-11-26 for the Windows preview Settings text, adding 耗 in 合成耗时, 阻 in 受阻 and 驱 in 驱动器. The same
source font and HarfBuzz first reproduced the 947-scalar subset byte for byte. The current input has **949 non-control scalars**;
the subset is **363,100 bytes**.

The 2026-11-27 Settings text no longer says that earlier versions cannot open compressed session files, which leaves
**948 catalogue scalars**: 早 is no longer used. No glyph was added, so the existing subset is retained.

Regenerated on 2026-11-28 for About's links, adding 疑 and 答 in 疑难解答, 报 in 报告问题 and 造 in 为 Wayland 打造. The current input
has **952 non-control scalars**; the subset is **365,848 bytes**.

Source SHA-256: `b76b0433203017ca80401b2ee0dd69350349871c4b19d504c34dbdd80541690a`.
Current subset SHA-256: `c3ccd3a2109bdfa261b66b13a88c3afd2dd0e417395c8325d78b91cc93c54996`.

The sampler discovers each concrete Chinese area in all application assemblies. It reads typed properties, keyed display
values, constructor message templates and representative parameterized calls (enum, Boolean, nullable and plural branches). It excludes persisted identifiers, not
display punctuation. No source-file string scan defines the input. The audit writes sorted scalars to
`artifacts/interface-languages/catalogue-scalars.txt` and compares them with the committed `catalogue-scalars.txt`.
A stale list fails before cmap and shaping checks. Rendering tests use Liberation Sans as primary and this subset as their only fallback;
that Skia seam never consults the system fallback manager. Avalonia headless registers the catalogue asset as explicit fallback,
and Settings tests inspect real controls' glyph typefaces, requiring the exact resource-backed font bytes. They also compare Simplified
Chinese and Japanese glyph forms with both a Latin and a Han primary. The tiny spike fixture remains under its separate resource path.

Regenerate the scalar input after a catalogue change. The first test run deliberately fails if the committed input is stale:

```sh
dotnet test tests/SharpMarker.Architecture.Tests -c Release \
  --filter FullyQualifiedName~CatalogueScalarInput
cp artifacts/interface-languages/catalogue-scalars.txt \
  tests/SharpMarker.TestSupport/Fixtures/InterfaceLanguages/catalogue-scalars.txt

dotnet tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll fonts subset \
  --font FONT_COLLECTION --face-index 2 \
  --text tests/SharpMarker.TestSupport/Fixtures/InterfaceLanguages/catalogue-scalars.txt \
  --output artifacts/interface-languages/NotoSansCJKsc-Catalogue.otf
cp artifacts/interface-languages/NotoSansCJKsc-Catalogue.otf \
  tests/SharpMarker.TestSupport/Fixtures/InterfaceLanguages/NotoSansCJKsc-Catalogue.otf
```

The subset command refuses to overwrite an existing output. Remove only the old generated artifact before repeating it.
Update hashes and size here and in the notices/provenance, then rerun the audit and both renderers' tests.
