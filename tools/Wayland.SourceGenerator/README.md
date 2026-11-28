# Vendored Wayland source generator

This directory contains `Wayland.SourceGenerator` 0.0.2 from upstream commit
`e3b0200ca532ec8a41aec49082e6634762b10bb7`, under its MIT license.
Upstream: <https://github.com/affederaffe/Wayland.SourceGenerator>.

SharpMarker carries these local deviations from the pinned upstream source:

- `WaylandSourceGenerator.Events.cs` treats an absent XML argument array as
  empty. Zero-argument events such as `wl_buffer.release` therefore generate
  their event method and dispatcher; the upstream package skips those events.
- `WaylandSourceGenerator.Classes.cs` makes the native dispatcher an
  `UnmanagedCallersOnly` entry point. This records the native-to-managed
  transition so GC can walk callback frames. Handler exceptions are captured
  per thread and rethrown by `CompleteDispatch` after native dispatch returns,
  rather than unwinding across libwayland. Generated display dispatch and
  roundtrip methods, and SharpMarker's display wrapper, complete this bridge.
- The generated `wl_display_connect` declaration marshals its optional display
  name as UTF-8 (`LPUTF8Str`), including absolute Unix socket paths.

The zero-argument generated-binding test, real fake-compositor callback tests
in `WaylandDispatchBridgeTests`, and socket/output integration tests protect
these contracts. The separate unmanaged-entry-point assertion protects the GC
ABI contract. Preserve the upstream MIT license when changing or rebasing the
vendored code; recheck each deviation against the new pinned source.
