# Windows startup and diagnostics logging

## Current behavior

Wayscriber runs as a regular interactive process with a tray icon. The publish runfile stages the self-contained app
and companion. Settings hides the Linux background and daemon sections. The app writes startup errors and
platform information to the console and can emit a separate CSV trace. Session locks protect the default session file.
[Windows publish runfile](../../tools/PublishWindowsPreview.cs) ·
[Windows startup and console output](../../src/Wayscriber.App.Windows/Program.cs) ·
[Startup session open](../../src/Wayscriber.Desktop/Sessions/PreviewRecovery.Startup.cs)

## A. Background startup and activation

A normal launch opens straight into the drawing overlay while keeping Wayscriber running in the tray; pressing **Esc** hides the
overlay and leaves the tray owner running quietly. Launching the same profile again asks the existing owner to reopen and focus
drawing. Run the installed `Wayscriber.exe --background` to start the tray owner quietly with controls and recovered ink hidden.
The launcher uses the Windows GUI subsystem and starts the active bundle's app without a console window.
Recovery and shortcuts initialize without opening controls. The Draw shortcut and tray command can reveal ink after initialization.
Use `--open-settings` to request Settings directly, or `--controls` to open the compact controls utility window (global shortcuts
and display selection) instead of starting straight into drawing. A repeat background launch confirms the existing owner without
showing a window.

The profile lease is scoped to the Windows user and interactive session. It stays held while the owner accepts requests over a
same-user named pipe. A launcher can take over if the owner exits before accepting its request. Use a distinct private `--profile`
for independent owners, and configure distinct global shortcuts for profiles used together in one session.
[Profile routing](../../src/Wayscriber.App.Windows/WindowsPreviewInstance.cs) ·
[Owner initialization](../../src/Wayscriber.App.Windows/ProofApplication.cs)

The installer copies the app and its companion into a new private version directory and checks the published list of files
and their sizes before switching the active pointer. Upgrades reuse the installed GUI launcher. The launcher checks the
installed bundle before starting it and preserves the caller's directory for relative `--profile` and `--trace` paths.

The bundle runs the app as `wayscriber.exe` and Settings as `companion\wayscriber-configurator.exe`, which Task Manager also lists
as Wayscriber and Wayscriber Settings.

Wayscriber installs to `%LOCALAPPDATA%\Programs\Wayscriber` by default and keeps its profile in `%LOCALAPPDATA%\Wayscriber`.
[Installation folder](../../src/Wayscriber.WindowsLauncher/WindowsPreviewLayout.cs) ·
[Profile folder](../../src/Wayscriber.Config/Names/WindowsProfileNames.cs)

### Rolling back

To restore an installation's previous version, run `dotnet run --file tools/InstallWindowsPreview.cs -- rollback` with the same
`--root` as its install. Quit the running app before relaunching to switch owners to the selected bundle. Previous version directories
remain available to running instances and for manual cleanup after they exit.

### Sign-in shortcut

To register the stable launcher for the current user, run `dotnet run --file tools/InstallWindowsPreview.cs -- startup enable`.
Run the same command with `startup status` to inspect the shortcut or `startup disable` to remove it. Use the same `--root`
argument as the install command if you chose a custom location. Disable Startup before removing the installation. The tool
preserves other entries in the Startup folder and reports a collision if another entry uses its shortcut name, `Wayscriber.lnk`.
Status also checks the registered launcher and active bundle. An owned shortcut can be removed even if the installation is damaged.

A registered shortcut can still be turned off in **Startup apps**; the installer does not read that switch, so check
**Task Manager > Startup apps** or **Settings > Apps > Startup**.
[Startup registration](../../src/Wayscriber.WindowsLauncher/WindowsPreviewStartup.cs) ·
[Windows Startup app controls](https://support.microsoft.com/en-us/windows/experience/startup-boot/configure-startup-applications-in-windows)
[Windows Startup and Run behavior](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys) ·
[Windows console creation](https://learn.microsoft.com/en-us/windows/console/creation-of-a-console)

### Startup acceptance

On a clean Windows account, verify opt-in, sign out and back in, launch manually and at sign-in together, upgrade,
disable, and uninstall. Check the names in **Startup apps** and the Task Manager process list, and pin the launcher to Start.
Verify exactly one owner for a profile and interactive session, independent test profiles with distinct
global shortcuts, and delivery of manual requests (repeat launch to reopen drawing, `--controls`, and `--open-settings`) to the
existing instance. Exercise the installed Startup shortcut at actual
sign-in and observe the whole launch chain. Fail if a console or controls window appears even briefly during a normal or
background launch, or if a background launch
process takes focus. Check that Draw works before the controls first show.

## B. Persistent logs

Wayscriber and Settings write independent rolling logs under `logs` in the admitted Windows profile. Each run keeps up to
two 1 MiB segments. The profile retains eight completed runs and leaves active runs alone. Settings offers **Log to file** and
**Minimum level** under Logging. Changes apply the next time each app starts. Use **Open log folder** in Diagnostics to find
the files. **Copy debug info** uses the app's live report. Diagnostic events include the app build and rendering backend,
global shortcut registration status, lifecycle transitions, and fault types. When a worker, the settings or the recovery copy fails, the log
gets one entry with the name of the operation and the type of the error. It never gets a path, an error message or text from a drawing.
**Copy debug info** lists the last five of these names under **Recent failures**. The performance CSV remains a separate opt-in trace.

1. **Choose a shared logging path.** Evaluate extracting the existing file logger from the Linux app into shared code. Use the
   private Windows profile for size-bounded rolling logs. Give each app and Configurator process a unique run path from the
   first logging milestone. Single-instance ownership in one interactive session does not protect logs shared across sessions.
   Cap each run's size and the profile's retained completed runs. Hold a run lease from admission through shutdown, across
   close, rename, and reopen during rotation. Keep the lease outside the run's deletable directory and acquire it before exposing
   that directory to retention. Prune only after acquiring the run's lease exclusively and keep it until deletion finishes.
   The lease protects the whole live run, including closed segments. Start logging after profile admission and keep console
   diagnostics for interactive launch failures. Write off the UI thread with bounded queue size and shutdown time.
   [Existing file logger](../../src/Wayscriber.App/Logging/FileLoggerProvider.cs) ·
   [Profile log location](../../src/Wayscriber.Config/State/AppPaths.cs)
2. **Start with a useful event set.** Record app version, actual backend when known, capability changes, shortcut registration,
   storage and capture failures, and lifecycle transitions. Redact or omit sensitive paths in copied diagnostics. Omit capture pixels,
   recognized text, clipboard payloads, and stroke coordinates. Keep high-volume rendering traces opt-in and separate.
3. **Expose the implemented controls.** Add a Windows log-level control and open-log-folder action only after runtime behavior
   is wired. Show when logging cannot write. Keep **Copy debug info** usable when a log is missing or locked.

### Logging acceptance

Test rotation, full or denied storage, shutdown, and upgrades. Emit distinct events from two app instances and their Configurators
sharing one profile, including across interactive sessions, and verify all events reach their intended run logs during rotation.
Place the active run past the retention cutoff, then pause its writer between closing and reopening its file. Trigger pruning
from the other process and verify it considers and skips the whole leased run. After the writer exits, trigger pruning again
and verify that same aged run is removed. Generate a bounded report for a controlled startup or capture failure and verify
sensitive contents are absent. Compare frame timings with logging off and at the default level on the same drawing workload.
