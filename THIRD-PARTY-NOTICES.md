# Third-party notices

The Linux, Windows and macOS releases contain the components below; an entry that only some of them ship says so.
On Linux, Native AOT links managed code and the .NET runtime into each executable. On Windows and macOS the managed assemblies and the
.NET runtime are separate files beside the executables.
Both `Wayscriber.App` and `Wayscriber.Configurator` ship this index beside the executable and the full texts in `licenses/`.
The Windows bundle has them beside `wayscriber.exe` and again in `companion\`; the macOS app has them in `Contents/Resources/`, with
those of Settings in `Contents/Resources/companion/`.
The release archive and its deb and rpm packages install the index and the texts once, in `share/licenses/<package>/`.
On Linux and Windows, the same native Skia and HarfBuzz libraries and notices are distributed in both directories.
Repository paths below refer to the [Wayscriber source repository](https://github.com/devmobasa/SharpMarker).
They are not included in binary releases; the linked license texts are included.
System libraries and external desktop tools are supplied by the operating system, not bundled here.

## Bidirectional algorithm and test fonts

Rendering adapts Avalonia 12.1.4's BiDi algorithm and array utilities, Copyright (c) Six Labors,
under [Apache-2.0](licenses/RichTextKit-Apache-2.0.txt), with Avalonia contributions under [MIT](licenses/Avalonia-MIT.txt).
Source: Avalonia commit `2d79ba55fae1b1e71c69f93a668080c9029e6a31`, `src/Avalonia.Base/Media/TextFormatting/Unicode/`;
the adapted files keep Six Labors' copyright notices. The original Unicode vendor sources remain unchanged.

Test-only Noto Sans Arabic and Noto Sans Hebrew subsets use SIL OFL 1.1
([Arabic](licenses/NotoSansArabic-OFL.txt), [Hebrew](licenses/NotoSansHebrew-OFL.txt)).
The [fixture README](tests/Wayscriber.TestSupport/Fixtures/Bidi/README.md) records source URLs, hashes and regeneration.
Unicode 17.0 reference rows use the [Unicode licence](licenses/UNICODE-LICENSE.txt).

## .NET runtime

.NET runtime **11.0.0** (both executables): MIT, Copyright (c) .NET Foundation and Contributors.
Full texts: [MIT](licenses/DotNet-MIT.txt) and [third-party notices](licenses/DotNet-THIRD-PARTY-NOTICES.txt).
Sources: NuGet `microsoft.netcore.app.runtime.nativeaot.linux-x64/11.0.0/LICENSE.TXT`
and `THIRD-PARTY-NOTICES.TXT` in that same folder. The Native AOT compiler/runtime pack
`runtime.linux-x64.microsoft.dotnet.ilcompiler/11.0.0` supplies the linked runtime;
its `THIRD-PARTY-NOTICES.TXT` is identical. This includes framework-provided assemblies such as
Microsoft.Extensions.Logging.Abstractions, Microsoft.Extensions.Configuration.Abstractions,
Microsoft.Extensions.DependencyInjection.Abstractions, Microsoft.Extensions.Options, Microsoft.Extensions.Primitives,
System.IO.Pipelines and System.Text.Json; they do not resolve as separate packages for net11.0.
The runtime packs of the other releases, `microsoft.netcore.app.runtime.win-x64/11.0.0` and
`microsoft.netcore.app.runtime.osx-arm64/11.0.0`, carry the same two texts; the Windows copies differ only in their line endings.

## Windows SDK projection

The Windows release also contains `Microsoft.Windows.SDK.NET.dll` and `WinRT.Runtime.dll` from NuGet
`microsoft.windows.sdk.net.ref/10.0.19041.87`, © Microsoft Corporation. All rights reserved. The package holds no licence text; it names
the [Windows SDK licence terms](https://aka.ms/WinSDKLicenseURL).

## Resolved runtime packages

This conservative inventory includes managed desktop backends that Native AOT may trim from the Linux executables.
Build-only analyzers, generators and test packages are not shipped. Each release ships only the native assets for its own system, so the
`NativeAssets` rows and `Avalonia.Angle.Windows.Natives` apply to the system in their name.
Copyright lines below come from each package's license or `.nuspec` metadata.

Some packages declare MIT but contain no license file: the Avalonia family uses the exact upstream MIT text;
MicroCom.Runtime, Tmds.DBus.Protocol and Microsoft.Extensions packages use unmodified upstream texts at their `.nuspec` repository commits.
Their immutable upstream URLs are recorded below. Avalonia's additional notices are copied verbatim from
[NOTICE.md at the package commit](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/NOTICE.md).
Microsoft.Extensions packages also retain their own packaged third-party notices.

| Package | Version | License and copyright | Full text | Text source |
| --- | --- | --- | --- | --- |
| Avalonia.Angle.Windows.Natives | 2.1.27548.20260419 | BSD-3-Clause; Copyright 2018 The ANGLE Project Authors | [License](licenses/Avalonia.Angle.Windows.Natives-BSD-3-Clause.txt) | NuGet `avalonia.angle.windows.natives/2.1.27548.20260419/LICENSE` (AvaloniaUI/angle commit `1c89805903c1482166356d3b950d474973180e61`) |
| Avalonia.Desktop | 12.2.0 | MIT; Copyright 2013-2026 © The AvaloniaUI Project; Copyright (c) AvaloniaUI OÜ | [License](licenses/Avalonia-MIT.txt); [third-party notices](licenses/Avalonia-NOTICE.txt) | [upstream licence](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/licence.md) (commit `5d9e6d1b0e87337f74f233bead580db186412357`) |
| Avalonia.FreeDesktop.AtSpi | 12.2.0 | MIT; Copyright 2013-2026 © The AvaloniaUI Project; Copyright (c) AvaloniaUI OÜ | [License](licenses/Avalonia-MIT.txt); [third-party notices](licenses/Avalonia-NOTICE.txt) | [upstream licence](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/licence.md) (commit `5d9e6d1b0e87337f74f233bead580db186412357`) |
| Avalonia.FreeDesktop | 12.2.0 | MIT; Copyright 2013-2026 © The AvaloniaUI Project; Copyright (c) AvaloniaUI OÜ | [License](licenses/Avalonia-MIT.txt); [third-party notices](licenses/Avalonia-NOTICE.txt) | [upstream licence](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/licence.md) (commit `5d9e6d1b0e87337f74f233bead580db186412357`) |
| Avalonia.HarfBuzz | 12.2.0 | MIT; Copyright 2013-2026 © The AvaloniaUI Project; Copyright (c) AvaloniaUI OÜ | [License](licenses/Avalonia-MIT.txt); [third-party notices](licenses/Avalonia-NOTICE.txt) | [upstream licence](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/licence.md) (commit `5d9e6d1b0e87337f74f233bead580db186412357`) |
| Avalonia.Native | 12.2.0 | MIT; Copyright 2013-2026 © The AvaloniaUI Project; Copyright (c) AvaloniaUI OÜ | [License](licenses/Avalonia-MIT.txt); [third-party notices](licenses/Avalonia-NOTICE.txt) | [upstream licence](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/licence.md) (commit `5d9e6d1b0e87337f74f233bead580db186412357`) |
| Avalonia.Remote.Protocol | 12.2.0 | MIT; Copyright 2013-2026 © The AvaloniaUI Project; Copyright (c) AvaloniaUI OÜ | [License](licenses/Avalonia-MIT.txt); [third-party notices](licenses/Avalonia-NOTICE.txt) | [upstream licence](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/licence.md) (commit `5d9e6d1b0e87337f74f233bead580db186412357`) |
| Avalonia.Skia | 12.2.0 | MIT; Copyright 2013-2026 © The AvaloniaUI Project; Copyright (c) AvaloniaUI OÜ | [License](licenses/Avalonia-MIT.txt); [third-party notices](licenses/Avalonia-NOTICE.txt) | [upstream licence](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/licence.md) (commit `5d9e6d1b0e87337f74f233bead580db186412357`) |
| Avalonia.Themes.Fluent | 12.2.0 | MIT; Copyright 2013-2026 © The AvaloniaUI Project; Copyright (c) AvaloniaUI OÜ | [License](licenses/Avalonia-MIT.txt); [third-party notices](licenses/Avalonia-NOTICE.txt) | [upstream licence](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/licence.md) (commit `5d9e6d1b0e87337f74f233bead580db186412357`) |
| Avalonia.Win32 | 12.2.0 | MIT; Copyright 2013-2026 © The AvaloniaUI Project; Copyright (c) AvaloniaUI OÜ | [License](licenses/Avalonia-MIT.txt); [third-party notices](licenses/Avalonia-NOTICE.txt) | [upstream licence](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/licence.md) (commit `5d9e6d1b0e87337f74f233bead580db186412357`) |
| Avalonia.X11 | 12.2.0 | MIT; Copyright 2013-2026 © The AvaloniaUI Project; Copyright (c) AvaloniaUI OÜ | [License](licenses/Avalonia-MIT.txt); [third-party notices](licenses/Avalonia-NOTICE.txt) | [upstream licence](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/licence.md) (commit `5d9e6d1b0e87337f74f233bead580db186412357`) |
| Avalonia | 12.2.0 | MIT; Copyright 2013-2026 © The AvaloniaUI Project; Copyright (c) AvaloniaUI OÜ | [License](licenses/Avalonia-MIT.txt); [third-party notices](licenses/Avalonia-NOTICE.txt) | [upstream licence](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/licence.md) (commit `5d9e6d1b0e87337f74f233bead580db186412357`) |
| HarfBuzzSharp.NativeAssets.Linux | 14.4.0.100 | MIT; Copyright (c) 2015-2016 Xamarin, Inc.; Copyright (c) 2017-2018 Microsoft Corporation. | [License](licenses/HarfBuzzSharp.NativeAssets.Linux-MIT.txt) | NuGet `harfbuzzsharp.nativeassets.linux/14.4.0.100/LICENSE.txt` |
| HarfBuzzSharp.NativeAssets.macOS | 14.4.0.100 | MIT; Copyright (c) 2015-2016 Xamarin, Inc.; Copyright (c) 2017-2018 Microsoft Corporation. | [License](licenses/HarfBuzzSharp.NativeAssets.Linux-MIT.txt); [third-party notices](licenses/HarfBuzzSharp.NativeAssets.Linux-THIRD-PARTY-NOTICES.txt) | NuGet `harfbuzzsharp.nativeassets.macos/14.4.0.100/LICENSE.txt`, the same text as the Linux package |
| HarfBuzzSharp.NativeAssets.Win32 | 14.4.0.100 | MIT; Copyright (c) 2015-2016 Xamarin, Inc.; Copyright (c) 2017-2018 Microsoft Corporation. | [License](licenses/HarfBuzzSharp.NativeAssets.Linux-MIT.txt); [third-party notices](licenses/HarfBuzzSharp.NativeAssets.Linux-THIRD-PARTY-NOTICES.txt) | NuGet `harfbuzzsharp.nativeassets.win32/14.4.0.100/LICENSE.txt`, the same text as the Linux package |
| HarfBuzzSharp | 14.4.0.100 | MIT; Copyright (c) 2015-2016 Xamarin, Inc.; Copyright (c) 2017-2018 Microsoft Corporation. | [License](licenses/HarfBuzzSharp-MIT.txt) | NuGet `harfbuzzsharp/14.4.0.100/LICENSE.txt` |
| MicroCom.Runtime | 0.11.7 | MIT; Copyright 2021 © Nikita Tsukanov | [License](licenses/MicroCom.Runtime-MIT.txt) | [MicroCom LICENSE](https://github.com/kekekeks/MicroCom/blob/cd2fa3c89525fbe7b46bd13f9ec8c77bd829e815/LICENSE) |
| Microsoft.Extensions.Configuration.Binder | 11.0.0 | MIT; © Microsoft Corporation. All rights reserved.; .NET Foundation and Contributors | [License](licenses/Microsoft.Extensions-MIT.txt); [additional notices](licenses/Microsoft.Extensions.Configuration.Binder-THIRD-PARTY-NOTICES.txt) (NuGet `microsoft.extensions.configuration.binder/11.0.0/THIRD-PARTY-NOTICES.TXT`) | [dotnet/dotnet LICENSE.TXT](https://github.com/dotnet/dotnet/blob/297acf930fb0f5c07fd4e51d78e521b4ad2e5d1f/LICENSE.TXT) |
| Microsoft.Extensions.Configuration | 11.0.0 | MIT; © Microsoft Corporation. All rights reserved.; .NET Foundation and Contributors | [License](licenses/Microsoft.Extensions-MIT.txt); [additional notices](licenses/Microsoft.Extensions.Configuration-THIRD-PARTY-NOTICES.txt) (NuGet `microsoft.extensions.configuration/11.0.0/THIRD-PARTY-NOTICES.TXT`) | [dotnet/dotnet LICENSE.TXT](https://github.com/dotnet/dotnet/blob/297acf930fb0f5c07fd4e51d78e521b4ad2e5d1f/LICENSE.TXT) |
| Microsoft.Extensions.DependencyInjection | 11.0.0 | MIT; © Microsoft Corporation. All rights reserved.; .NET Foundation and Contributors | [License](licenses/Microsoft.Extensions-MIT.txt); [additional notices](licenses/Microsoft.Extensions.DependencyInjection-THIRD-PARTY-NOTICES.txt) (NuGet `microsoft.extensions.dependencyinjection/11.0.0/THIRD-PARTY-NOTICES.TXT`) | [dotnet/dotnet LICENSE.TXT](https://github.com/dotnet/dotnet/blob/297acf930fb0f5c07fd4e51d78e521b4ad2e5d1f/LICENSE.TXT) |
| Microsoft.Extensions.Logging.Configuration | 11.0.0 | MIT; © Microsoft Corporation. All rights reserved.; .NET Foundation and Contributors | [License](licenses/Microsoft.Extensions-MIT.txt); [additional notices](licenses/Microsoft.Extensions.Logging.Configuration-THIRD-PARTY-NOTICES.txt) (NuGet `microsoft.extensions.logging.configuration/11.0.0/THIRD-PARTY-NOTICES.TXT`) | [dotnet/dotnet LICENSE.TXT](https://github.com/dotnet/dotnet/blob/297acf930fb0f5c07fd4e51d78e521b4ad2e5d1f/LICENSE.TXT) |
| Microsoft.Extensions.Logging.Console | 11.0.0 | MIT; © Microsoft Corporation. All rights reserved.; .NET Foundation and Contributors | [License](licenses/Microsoft.Extensions-MIT.txt); [additional notices](licenses/Microsoft.Extensions.Logging.Console-THIRD-PARTY-NOTICES.txt) (NuGet `microsoft.extensions.logging.console/11.0.0/THIRD-PARTY-NOTICES.TXT`) | [dotnet/dotnet LICENSE.TXT](https://github.com/dotnet/dotnet/blob/297acf930fb0f5c07fd4e51d78e521b4ad2e5d1f/LICENSE.TXT) |
| Microsoft.Extensions.Logging | 11.0.0 | MIT; © Microsoft Corporation. All rights reserved.; .NET Foundation and Contributors | [License](licenses/Microsoft.Extensions-MIT.txt); [additional notices](licenses/Microsoft.Extensions.Logging-THIRD-PARTY-NOTICES.txt) (NuGet `microsoft.extensions.logging/11.0.0/THIRD-PARTY-NOTICES.TXT`) | [dotnet/dotnet LICENSE.TXT](https://github.com/dotnet/dotnet/blob/297acf930fb0f5c07fd4e51d78e521b4ad2e5d1f/LICENSE.TXT) |
| Microsoft.Extensions.Options.ConfigurationExtensions | 11.0.0 | MIT; © Microsoft Corporation. All rights reserved.; .NET Foundation and Contributors | [License](licenses/Microsoft.Extensions-MIT.txt); [additional notices](licenses/Microsoft.Extensions.Options.ConfigurationExtensions-THIRD-PARTY-NOTICES.txt) (NuGet `microsoft.extensions.options.configurationextensions/11.0.0/THIRD-PARTY-NOTICES.TXT`) | [dotnet/dotnet LICENSE.TXT](https://github.com/dotnet/dotnet/blob/297acf930fb0f5c07fd4e51d78e521b4ad2e5d1f/LICENSE.TXT) |
| SkiaSharp.HarfBuzz | 4.156.0 | MIT; Copyright (c) 2015-2016 Xamarin, Inc.; Copyright (c) 2017-2018 Microsoft Corporation. | [License](licenses/SkiaSharp.HarfBuzz-MIT.txt) | NuGet `skiasharp.harfbuzz/4.156.0/LICENSE.txt` |
| SkiaSharp.NativeAssets.Linux | 4.156.0 | MIT; Copyright (c) 2015-2016 Xamarin, Inc.; Copyright (c) 2017-2018 Microsoft Corporation. | [License](licenses/SkiaSharp.NativeAssets.Linux-MIT.txt) | NuGet `skiasharp.nativeassets.linux/4.156.0/LICENSE.txt` |
| SkiaSharp.NativeAssets.macOS | 4.156.0 | MIT; Copyright (c) 2015-2016 Xamarin, Inc.; Copyright (c) 2017-2018 Microsoft Corporation. | [License](licenses/SkiaSharp.NativeAssets.Linux-MIT.txt); [third-party notices](licenses/SkiaSharp.NativeAssets.Linux-THIRD-PARTY-NOTICES.txt) | NuGet `skiasharp.nativeassets.macos/4.156.0/LICENSE.txt`, the same text as the Linux package |
| SkiaSharp.NativeAssets.Win32 | 4.156.0 | MIT; Copyright (c) 2015-2016 Xamarin, Inc.; Copyright (c) 2017-2018 Microsoft Corporation. | [License](licenses/SkiaSharp.NativeAssets.Linux-MIT.txt); [third-party notices](licenses/SkiaSharp.NativeAssets.Linux-THIRD-PARTY-NOTICES.txt) | NuGet `skiasharp.nativeassets.win32/4.156.0/LICENSE.txt`, the same text as the Linux package |
| SkiaSharp | 4.156.0 | MIT; Copyright (c) 2015-2016 Xamarin, Inc.; Copyright (c) 2017-2018 Microsoft Corporation. | [License](licenses/SkiaSharp-MIT.txt) | NuGet `skiasharp/4.156.0/LICENSE.txt` |
| Tmds.DBus.Protocol | 0.94.1 | MIT; Copyright 2006 Alp Toker; Copyright 2010 Other Contributors; Copyright 2016 Tom Deseyn | [License](licenses/Tmds.DBus.Protocol-MIT.txt) | [Tmds.DBus COPYING](https://github.com/tmds/Tmds.DBus/blob/b4a7fed0b878f74cb54f7cca84d2889af4e596ba/COPYING) |

## Native rendering libraries

`libSkiaSharp.so` (SkiaSharp.NativeAssets.Linux 4.156.0) and `libHarfBuzzSharp.so`
(HarfBuzzSharp.NativeAssets.Linux 14.4.0.100) are shipped beside **both** executables.
The Windows and macOS releases ship the same libraries from the matching `Win32` and `macOS` packages, whose licence and notice
files are byte for byte the ones linked here. Windows also ships ANGLE's `av_libglesv2.dll`.
The wrapper MIT notices are in the table above. Their incorporated libraries retain their own licenses and copyrights:

- [Skia and all incorporated third-party notices](licenses/SkiaSharp.NativeAssets.Linux-THIRD-PARTY-NOTICES.txt), copied verbatim from
  NuGet `skiasharp.nativeassets.linux/4.156.0/THIRD-PARTY-NOTICES.txt`.
  This includes FreeType, libjpeg-turbo, libpng, zlib, expat, libwebp and the other components named in that file.
- [HarfBuzz and incorporated third-party notices](licenses/HarfBuzzSharp.NativeAssets.Linux-THIRD-PARTY-NOTICES.txt), copied verbatim from
  NuGet `harfbuzzsharp.nativeassets.linux/14.4.0.100/THIRD-PARTY-NOTICES.txt`.

Portions of this software are copyright © 2026 The FreeType Project (www.freetype.org). All rights reserved.
The year comes from the bundled FreeType revision `0a0221a1347e2f1e07c395263540026e9a0aa7c7`,
pinned by Skia `d1717dc22ef2203b7fc9bf0e01078b37b1a4af6b` in SkiaSharp `c4ef20229bd56e41731aa94eebe8b082b8ef886c`.

This software is based in part on the work of the Independent JPEG Group.

This product includes DNG technology under license by Adobe Systems Incorporated.

## Vendored code and data

- `tests/Wayscriber.TestSupport/Fixtures/InterfaceLanguages/NotoSansCJKsc-Spike.otf`: subset of Noto Sans CJK SC Regular 2.004;
  © 2014-2021 Adobe (http://www.adobe.com/). Noto is a trademark of Google Inc.
  [SIL Open Font License 1.1](licenses/NotoSansCJK-OFL.txt), with no Reserved Font Name;
  [upstream licence at Sans2.004](https://github.com/notofonts/noto-cjk/blob/Sans2.004/Sans/LICENSE).
  Generated from `NotoSansCJK-Regular.ttc`, face index 2, using system HarfBuzz 14.6.0; source SHA-256
  `b76b0433203017ca80401b2ee0dd69350349871c4b19d504c34dbdd80541690a`.
  Seven input scalars plus shaping closure; source name IDs 0–14 are retained. Output: 6,416 bytes; SHA-256
  `fe5715470d47c12c1cb2b6feefb76c0ca2fca83df1e4c86bb5ba2cf4660ab289`.
  Reproduce with `smtool fonts subset --font FONT_COLLECTION --face-index 2 --text tests/Wayscriber.TestSupport/Fixtures/InterfaceLanguages/fixture-scalars.txt --output NEW_FILE.otf`.
  This is a test fixture, not in binary releases; the OFL text ships with the other harness-only notices.
- `tests/Wayscriber.TestSupport/Fixtures/InterfaceLanguages/NotoSansCJKsc-Catalogue.otf`: full Chinese catalogue subset of the same
  Noto Sans CJK SC Regular 2.004 source and face 2; © 2014-2021 Adobe. Noto is a trademark of Google Inc.
  [SIL Open Font License 1.1](licenses/NotoSansCJK-OFL.txt), no Reserved Font Name. Source name IDs 0–14 retained.
  Source SHA-256 `b76b0433203017ca80401b2ee0dd69350349871c4b19d504c34dbdd80541690a`; HarfBuzz 14.6.0.
  Input: 952 scalars plus shaping closure. Output: 365,848 bytes; SHA-256
  `c3ccd3a2109bdfa261b66b13a88c3afd2dd0e417395c8325d78b91cc93c54996`.
  [Provenance and regeneration](tests/Wayscriber.TestSupport/Fixtures/InterfaceLanguages/README.md).
  Test-only, not in binary releases.
- **Tessera**, compiled into `Wayscriber.Configurator`: our own design system, kept in its own repository and copied unchanged into
  `vendor/Tessera/` (`MANIFEST.sha256` records the files and source commit). MIT, Copyright (c) 2026 devmobasa.
  [License](licenses/Tessera-MIT.txt) and [NOTICE](licenses/Tessera-NOTICE.txt), copied from `vendor/Tessera/LICENSE` and `vendor/Tessera/NOTICE`.
  The NOTICE retains the MIT text of Rune (Copyright (c) 2026 Anomaly), whose token structure and neutral values Tessera follows;
  no Rune code, fonts or icons are included.
- **Avalonia.Unicode**, compiled into both executables: Avalonia 12.1.1, commit `e33eaed9c106846b200680751022385d9cc5dc6f`.
  MIT, Copyright (c) AvaloniaUI OÜ. [License](licenses/Avalonia-MIT.txt), from `vendor/Avalonia.Unicode/LICENSE`.
- **RichTextKit** dependencies (`LineBreak.cs`, `UnicodeTrie.cs`, `UnicodeTrieBuilder.Constants.cs`, `BinaryReaderExtensions.cs`):
  Apache-2.0, Copyright © 2019 Topten Software. All Rights Reserved.
  [License](licenses/RichTextKit-Apache-2.0.txt) and [NOTICE](licenses/Avalonia.Unicode-NOTICE.txt), copied from
  `vendor/Avalonia.Unicode/Apache-2.0.txt` and `vendor/Avalonia.Unicode/NOTICE`.
  The files were modified by normalizing trailing whitespace and UTF-8 BOMs, and `LineBreak` is declared internal; algorithms and
  data are unchanged.
- **Unicode Character Database** derived tables (`*.trie.cs`, `ScriptExtensions.data.cs`): Unicode License v3;
  Copyright © 1991-2024 Unicode, Inc. All rights reserved.
  [Full notice](licenses/UNICODE-LICENSE.txt), extracted verbatim from the Unicode data section of the runtime's
  `THIRD-PARTY-NOTICES.TXT` identified above, also retained next to the code as `vendor/Avalonia.Unicode/UNICODE-LICENSE.txt`.
  That runtime section has no explicit license-version heading; the shipped text is preserved exactly.
- **foliojs/linebreak** port in `LineBreak.cs`: MIT; Copyright (c) 2014-present Devon Govett.
  [License](licenses/foliojs-linebreak-MIT.txt), from [upstream LICENSE](https://github.com/foliojs/linebreak/blob/dc9603e8e58ce0e6d431cc5087ffb98132cc6a07/LICENSE).
- **foliojs/unicode-trie** ports in `UnicodeTrie.cs` and `UnicodeTrieBuilder.Constants.cs`: MIT; authored by Devon Govett.
  The exact upstream copyright line is `Copyright 2018` (it does not name the author).
  [License](licenses/foliojs-unicode-trie-MIT.txt), from [upstream LICENSE](https://github.com/foliojs/unicode-trie/blob/b0f97b95700c59ea742bfad532b30393b1bd6ea3/LICENSE).
  Both foliojs texts are the unmodified upstream files at the URLs above; the C# headers retain the port URLs.
- **Wayland.SourceGenerator** emitted overlay bindings: MIT; Copyright (c) 2024 affederaffe.
  [License](licenses/Wayland.SourceGenerator-MIT.txt), from `tools/Wayland.SourceGenerator/LICENSE`;
  generator version 0.0.2, commit `e3b0200ca532ec8a41aec49082e6634762b10bb7`.
- **Wayscriber**: MIT; Copyright (c) 2025. [License](licenses/Wayscriber-MIT.txt), copied from
  Wayscriber `LICENSE` at commit `23bfdfd36048ccbcd583b5d97cf38ea12dc52114`.
  Covers the toolbar icon geometry, the Shape Pen recognizer port and its reference fixtures (Wayscriber `a9e324b1`),
  Pen feel's sample stroke (`smoothing_preview.rs`), and code descended from the legacy SharpMarker app's Wayscriber exploration.
  Also covers the release packages' application and Configurator icons in `packaging/icons/`, copied unchanged from Wayscriber
  `packaging/icons/` at `c6c6afad9886cf7a93ee08020262bb2ea618c17d`.
  Also covers Chinese wording reused in the shipped typed catalogues and the required-term test data, from `locales/zh-CN.toml`,
  `README.zh-CN.md` and `packaging/wayscriber.desktop` at `4c0981a3360ebf96930e5d0cd13c525d607fe697`. This repository's Chinese README
  translates its own English introduction with machine assistance.
  The same author contributes the legacy SharpMarker adaptations to this repository; the legacy repository has no license file.

## Wayland protocol definitions

Each entry below has its own complete copyright and permission block in
[Wayland protocol notices](licenses/Wayland-Protocols.txt), extracted from the named local XML without paraphrasing.
Production bindings derive from `wayland-protocols/*.xml`, plus `tools/protocols/wlr-virtual-pointer-unstable-v1.xml` and
`tools/Wayscriber.Proofs/Compositors/fake-input.xml` (compiled into `Wayscriber.Platform.Wayland` for opt-in scroll passthrough).
The other proof/harness-only entries are included for source distributions; they do not add production bindings. Every file is an unchanged upstream copy. `wayland.xml`, `xdg-shell.xml`, `xdg-output-unstable-v1.xml`,
`xdg-activation-v1.xml` and `wlr-layer-shell-unstable-v1.xml` come from the legacy SharpMarker app; `ext-session-lock-v1.xml` and the
other files in `wayland-protocols/` come from wayland-protocols 1.49, except `wlr-screencopy-unstable-v1.xml`. That file and the two
`tools/protocols/` virtual input protocols come from the `wayland-protocols-wlr` and `wayland-protocols-misc` 0.3.12 crates (smithay
wayland-rs commit `a3d7927d87799b2955bf491b51c7c2a3a82da661`). `input-method-unstable-v2.xml` comes from wlroots commit
`0855cdacb2eeeff35849e2e9c4db0aa996d78d10`, and `fake-input.xml` from KDE plasma-wayland-protocols commit
`d50aab9be549633bf0c3a4747e09e0147b0ff758`.

| Protocol source | License form | Copyright |
| --- | --- | --- |
| `wayland-protocols/cursor-shape-v1.xml` | MIT | Copyright 2018 The Chromium Authors; Copyright 2023 Simon Ser |
| `wayland-protocols/ext-foreign-toplevel-list-v1.xml` | MIT-style (historical X11 permission notice) | Copyright © 2018 Ilia Bozhinov; Copyright © 2020 Isaac Freund; Copyright © 2022 wb9688; Copyright © 2023 i509VCB |
| `wayland-protocols/ext-image-capture-source-v1.xml` | MIT | Copyright © 2022 Andri Yngvason; Copyright © 2024 Simon Ser |
| `wayland-protocols/ext-image-copy-capture-v1.xml` | MIT | Copyright © 2021-2023 Andri Yngvason; Copyright © 2024 Simon Ser |
| `wayland-protocols/fractional-scale-v1.xml` | MIT | Copyright © 2022 Kenny Levinsen |
| `wayland-protocols/pointer-gestures-unstable-v1.xml` | MIT-style (historical X11 permission notice) | Copyright © 2015, 2021 Red Hat Inc. |
| `wayland-protocols/presentation-time.xml` | MIT | Copyright © 2013-2014 Collabora, Ltd. |
| `wayland-protocols/tablet-unstable-v2.xml` | MIT | Copyright 2014 © Stephen "Lyude" Chandler Paul; Copyright 2015-2016 © Red Hat, Inc. |
| `wayland-protocols/text-input-unstable-v3.xml` | MIT-style (historical X11 permission notice) | Copyright © 2012, 2013 Intel Corporation; Copyright © 2015, 2016 Jan Arne Petersen; Copyright © 2017, 2018 Red Hat, Inc.; Copyright © 2018       Purism SPC |
| `wayland-protocols/viewporter.xml` | MIT | Copyright © 2013-2016 Collabora, Ltd. |
| `wayland-protocols/wayland.xml` | MIT | Copyright © 2008-2011 Kristian Høgsberg; Copyright © 2010-2011 Intel Corporation; Copyright © 2012-2013 Collabora, Ltd. |
| `wayland-protocols/wlr-layer-shell-unstable-v1.xml` | MIT-style (historical X11 permission notice) | Copyright © 2017 Drew DeVault |
| `wayland-protocols/wlr-screencopy-unstable-v1.xml` | MIT | Copyright © 2018 Simon Ser; Copyright © 2019 Andri Yngvason |
| `wayland-protocols/xdg-activation-v1.xml` | MIT | Copyright © 2020 Aleix Pol Gonzalez <aleixpol@kde.org>; Copyright © 2020 Carlos Garnacho <carlosg@gnome.org> |
| `wayland-protocols/xdg-output-unstable-v1.xml` | MIT | Copyright © 2017 Red Hat Inc. |
| `wayland-protocols/xdg-shell.xml` | MIT | Copyright © 2008-2013 Kristian Høgsberg; Copyright © 2013      Rafael Antognolli; Copyright © 2013      Jasper St. Pierre; Copyright © 2010-2013 Intel Corporation; Copyright © 2015-2017 Samsung Electronics Co., Ltd; Copyright © 2015-2017 Red Hat Inc. |
| `tools/Wayscriber.Proofs/Spikes/Protocols/ext-session-lock-v1.xml` | MIT | Copyright 2021 Isaac Freund |
| `tools/protocols/virtual-keyboard-unstable-v1.xml` | MIT | Copyright © 2008-2011 Kristian Høgsberg; Copyright © 2010-2013 Intel Corporation; Copyright © 2012-2013 Collabora, Ltd.; Copyright © 2018 Purism SPC |
| `tools/protocols/wlr-virtual-pointer-unstable-v1.xml` | MIT | Copyright © 2019 Josef Gajdusek |
| `tools/protocols/input-method-unstable-v2.xml` | MIT | Copyright © 2008-2011 Kristian Høgsberg; Copyright © 2010-2011 Intel Corporation; Copyright © 2012-2013 Collabora, Ltd.; Copyright © 2012, 2013 Intel Corporation; Copyright © 2015, 2016 Jan Arne Petersen; Copyright © 2017, 2018 Red Hat, Inc.; Copyright © 2018       Purism SPC |
| `tools/Wayscriber.Proofs/Compositors/fake-input.xml` | LGPL-2.1-or-later, [licence text](licenses/fake-input-LGPL-2.1.txt) (also kept at `tools/Wayscriber.Proofs/Compositors/fake-input-LGPL-2.1.txt`) | Copyright 2015 Martin Gräßlin |

- **Tessera.Tokens**, compiled into the overlay and Configurator through their renderers and kit: the framework-free part of Tessera,
  copied unchanged into `vendor/Tessera.Tokens/`. Its manifest records the source commit and file hashes. MIT, Copyright (c) 2026 devmobasa.
  [License](licenses/Tessera.Tokens-MIT.txt) and [NOTICE](licenses/Tessera.Tokens-NOTICE.txt), copied from the library with `smtool vendor tessera`.
  The NOTICE retains Rune's MIT text for the token structure and neutral values.

- **FiraCode Nerd Font Mono Regular**, test-only list-symbol subset in
  `tests/Wayscriber.TestSupport/Fixtures/ListGlyphs/FiraCodeNerdFontMono-Regular.ttf`:
  Copyright (c) 2014, The Fira Code Project Authors. SIL Open Font License 1.1.
  [License](tests/Wayscriber.TestSupport/Fixtures/ListGlyphs/FiraCodeNerdFont-LICENSE.txt).
  The fixture's README records the source and subset hashes and the C# subsetting command. It does not ship in binary releases.
