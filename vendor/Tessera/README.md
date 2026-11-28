# Tessera, the Configurator's design system

Tessera is our own Avalonia design system and component kit: semantic tokens, control themes for standard Avalonia controls,
the Fluent resources for the controls Fluent still draws, and composed components such as cards, rows and segmented controls.
It lives in its own repository with its gallery and tests, so other applications can use it too. The Configurator builds it from
this copy, so CI needs no package feed.

Do not edit these files. Change Tessera in its own checkout, run its tests, then copy it here:

```sh
dotnet tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll vendor tessera --from <tessera-checkout>
dotnet tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll vendor tessera --from <tessera-checkout> --check
```

`MANIFEST.sha256` lists every copied file's SHA-256 and the checkout's commit. `VendorSyncTests` fails when a file here no longer
matches it. Unlike the copied Avalonia sources, Tessera's public types are its API; only the Configurator may reference it.
Tessera is MIT licensed by the same author; `NOTICE` records
the Rune design reference its token structure follows. The code follows this repository's readability rules, which build it.
