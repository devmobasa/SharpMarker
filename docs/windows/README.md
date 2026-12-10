# Wayscriber for Windows roadmap

This roadmap tracks Wayscriber for Windows, the unpackaged Windows 11 x64 build. Each area describes its implementation and the
acceptance checks for the next milestone. [Install and run Wayscriber for Windows](../../README.md#wayscriber-for-windows)

Use the [Linux development handoff](linux-handoff.md) to pick up the implementation and prepare the next Windows test pass.

## Work areas

| Area | Implemented | Next verification or milestone |
| --- | --- | --- |
| [Shortcuts and F6](shortcuts.md) | Visible global Draw shortcut, opt-in two-way F6, and foreground readiness checks | Confirm both directions over other Windows apps and across lock and resume |
| [System clipboard](clipboard.md) | System text and PNG, plus editable ink between Wayscriber processes | Verify native copy and paste alongside other Windows apps |
| [Session location](sessions.md) | Restart-applied custom `.wayscriber` location with recovery, leases and retries | Exercise real upgrades and storage interruption |
| [System integration](system.md) | Per-profile activation, background startup, versioned launcher with rollback, optional sign-in shortcut, and rolling logs | Validate actual sign-in, including Windows startup state and a quiet launch |
| [Drawing displays](displays.md) | Stable display preferences, per-output rendering, and input ownership across geometry changes | Add native surfaces for more than one output, then monitor roles and mixed-DPI acceptance |
| [Screen capture, OCR, and recording](capture.md) | Selected-display and region PNG, region review, optional offline OCR, and a bounded H.264 streaming prototype | Verify real screenshots, then add native recording, window picking and cross-display capture |
| [Rendering and 240 Hz](performance.md) | Draw-readiness trace and C# runfile to summarize complete traces | Measure presentation on an active 240 Hz display and use the results to guide tuning |

## Dependencies

1. Establish the benchmark on the current single-display build. Make the global return shortcut visible and port system text clipboard.
   These changes provide a baseline and address two everyday gaps without waiting on new display surfaces.
2. In parallel, prototype one-display capture, test a configurable default session file, and implement persistent logs. Settle the stable
   launcher and per-profile activation protocol before implementing sign-in startup.
3. Build display identity and geometry tests before adding surfaces. Ship one-display capture and region selection with their own tests.
   Land system editable-ink transfer separately from screen capture and OCR.
4. Add OCR after region capture and system text clipboard work. Add recording after the capture lifetime and export recovery are proven.
   Enable multi-display and recording as independent milestones with their own performance runs.

## Shared acceptance

- Use the bundled app and Configurator on a clean Windows 11 x64 account and over an existing profile. Verify upgrades preserve
  shortcuts, editable sessions, recovery, and settings for Linux and macOS when profiles are imported between platforms.
- Exercise native input, clipboard, display topology, activation, and capture on Windows in addition to headless tests. Record the Windows
  build, bundle revision, display mode, and composition backend for display-dependent results.
- Enable Settings controls and commands when their Windows paths are implemented. Report unavailable capabilities and recoverable errors
  in the context where they occur. Keep Windows defaults usable on a single 60 Hz display.

## Known limits

- Recent screenshots can include files from network shares and removable drives. Some destinations cannot give Wayscriber the file ID,
  change time, or resolved path it needs to recognize the saved file. Screenshots still save there, but they stay out of the recent list.
- Exporting to a chosen file replaces a file that is there only when the save dialog asked about it and the file is still unchanged.
  Otherwise the file stays as it is and the export asks for another name. Three narrow windows remain, because the dialog does not say
  what it asked and a replacing move cannot check what it replaces:
  - the export looks at the file only once the dialog has closed, so a file another program creates or replaces while the overwrite
    prompt is open, or in the instant after the dialog closes, counts as approved: a sync client that swaps the file meanwhile has its
    copy replaced;
  - a file swapped in between the export's last check and its move is replaced;
  - where no file identity can be read, a file with the approved file's size and last-write time passes as the approved one: on a drive
    that reports none, such as some network shares, and on a path through a folder link, such as an NTFS junction.
