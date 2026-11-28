using System.Collections.Immutable;

namespace SharpMarker.Services.Diagnostics;

/// <summary>One external tool the report asks about, with what to report when it does not answer in time.</summary>
public sealed record DoctorToolProbe( string Name, ImmutableArray<DoctorFeature> Features, Func<CancellationToken, Task<DoctorTool>> Read );

/// <summary>
/// The questions the report asks, each answered on its own. <see cref="DoctorSystem"/> asks this system; tests answer them directly.
/// </summary>
public sealed record DoctorProbes(
    Func<CancellationToken, Task<DoctorDesktop>> Desktop,
    Func<CancellationToken, Task<DoctorWayland>> Wayland,
    Func<CancellationToken, Task<DoctorPortals>> Portals,
    ImmutableArray<DoctorToolProbe> Tools,
    Func<CancellationToken, Task<DoctorTray>> Tray,
    Func<CancellationToken, Task<DoctorDaemon>> Daemon,
    Func<CancellationToken, Task<DoctorService>> Service,
    Func<CancellationToken, Task<DoctorHyprlandKeys>> HyprlandKeys,
    Func<CancellationToken, Task<ImmutableArray<DoctorPath>>> Paths,
    Func<CancellationToken, Task<DoctorLanguage>> Language )
{
    public Func<CancellationToken, Task<ReceivedCommandsReport>> CommandsReceived { get; init; } =
        _ => Task.FromResult( new ReceivedCommandsReport( ReceivedCommandsState.Unsupported, [] ) );

    public Func<CancellationToken, Task<ImmutableArray<Recording.RecordingTakeInfo>>> UnfinishedRecordings { get; init; } =
        _ => Task.FromResult( ImmutableArray<Recording.RecordingTakeInfo>.Empty );
}
