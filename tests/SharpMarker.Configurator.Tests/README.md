# Configurator headless tests

The Settings tests are two projects, so that `dotnet test` on the solution runs them side by side. `SharpMarker.Configurator.Layout.Tests`
holds the slow classes that walk every page in several languages or sizes; everything else is here. The headless application, the pinned
fonts and the window helpers have one copy, in this project, which the layout project references. Its tests keep the namespace
`SharpMarker.Configurator.Tests`, so a filter by name works the same in both. Put a helper that both need here.

`AvaloniaFact` and `AvaloniaTheory` use one headless session with a fresh application and dispatcher for each test. Keep that isolation:
tests exercise languages, culture, focus, timers and toolkit resources. Frames use the real Skia renderer and pinned font fixtures.

When writing a window test:

- Use temporary files and inject diagnostic readings. Never use the installed application's files or contact a running overlay.
- Prefer `SettingsWindowTests.With` or `PresetsTestHost.Run`. Otherwise close each window in `finally`, including dialogs, and dispose
  every captured frame. A dirty Settings document can cancel `Close`; discard or save temporary edits before cleanup.
- Drain work required by the assertion on the headless dispatcher. Do not retain controls, dispatchers or mutable Avalonia collections
  in static fields. An observable collection can retain subscribers even when the values never change. Immutable brushes can be shared.

`WindowLifetimeTests` serializes its collection against other tests and dispatches several real Settings window lifetimes through the
same headless session. It checks that retired dispatchers become collectible after the next application replaces the current runtime.
It first warms process-wide control themes, which retain the dispatcher that constructed them for the process lifetime.
It runs outside an `AvaloniaFact` because collection must be checked after the test dispatch has released its application scope.

Run one of the two projects in a hard memory limit while investigating retention:

```sh
systemd-run --user --scope --quiet -p MemoryMax=10G -p MemorySwapMax=0 -- \
  env -u DOTNET dotnet test tests/SharpMarker.Configurator.Tests -c Release --no-build \
  --filter 'Category!=Performance&Category!=Measurement'
```

Run one project at a time for that and for timing. `SettingsTimingTests` uses `Category=Measurement` for advisory timing runs; the
dispatcher lifetime guard is a normal regression test and remains in the ordinary test lane.
