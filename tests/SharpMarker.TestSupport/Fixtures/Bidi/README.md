# Bidirectional text fixtures

`BidiCharacterTest.txt.gz` and `BidiTest.txt.gz` contain the complete Unicode **17.0.0** conformance files:
[BidiCharacterTest.txt](https://www.unicode.org/Public/17.0.0/ucd/BidiCharacterTest.txt) and
[BidiTest.txt](https://www.unicode.org/Public/17.0.0/ucd/BidiTest.txt). Trailing whitespace was removed before gzip compression.
Copyright 2025 Unicode, Inc.; [Unicode licence](UNICODE-LICENSE.txt). Tests stream-decompress the files with `GZipStream` and assert
resolved levels and L2 visual order independently of font shaping.

| Fixture | Bytes | SHA-256 |
| --- | ---: | --- |
| BidiCharacterTest.txt.gz | 400912 | `0f9e5a36156d42439269d93aaf75a07dfccc143c8af18eb673fa7e3e3ac80bee` |
| BidiTest.txt.gz | 1315849 | `dad4a70e3154131d0855b1de232a36b9ceac24ee95fb5f2b6adb4419c826ee68` |

After decompression, the normalized text SHA-256 values are `c098a3ec4fa9c321bd7e6251bcdec8f95de1aed88041f1dba4fd00d0e8a4c6f9`
for `BidiCharacterTest.txt` and `72bcf937b7b4287b6e5e3f63186c8c414f8f180b548952575ac64b3074d70d14` for `BidiTest.txt`.

Two test-only font subsets come from Google Fonts' `ofl/notosansarabic` and `ofl/notosanshebrew` variable fonts,
retrieved 2026-11-12. Each retains its font's name and copyright records, variable data and HarfBuzz layout closure.
They do not ship in the app. The OFL 1.1 licences are in [Arabic](../../../../licenses/NotoSansArabic-OFL.txt) and
[Hebrew](../../../../licenses/NotoSansHebrew-OFL.txt). The subsets contain printable ASCII and the committed scalar inputs.

| Fixture | Bytes | SHA-256 |
| --- | ---: | --- |
| NotoSansArabic-Subset.ttf | 118592 | `2b02d7de8bc067ab6916b3ae1a1cf21634eaac6e21261d9a8256165138ebff97` |
| NotoSansHebrew-Subset.ttf | 46296 | `5e64efdc21b557d9cf929fe6d4b5c3ed0bd858406b79eec17deb43fd591b0bd2` |

Source URLs:

- <https://github.com/google/fonts/blob/main/ofl/notosansarabic/NotoSansArabic%5Bwdth,wght%5D.ttf>, SHA-256
  `63111b5b2e074dd48cc67692e0a2726d86ee94c1c37fe8598257b7b4e87e869e`.
- <https://github.com/google/fonts/blob/main/ofl/notosanshebrew/NotoSansHebrew%5Bwdth,wght%5D.ttf>, SHA-256
  `7ef36a2c3593758cdb622e1bdef4f84523e92fbc3ccc667438dd80ff54c2de88`.

Regenerate with system HarfBuzz through the repository's C# tool, using a fresh output path, then review the new hashes:

```sh
dotnet tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll fonts subset \
  --font SOURCE.ttf --face-index 0 --text tests/SharpMarker.TestSupport/Fixtures/Bidi/Arabic-scalars.txt \
  --output artifacts/NotoSansArabic-Subset.ttf
```

Use `Hebrew-scalars.txt` and the Hebrew source for the other font. Tests supply these bytes directly, without system font fallback.
