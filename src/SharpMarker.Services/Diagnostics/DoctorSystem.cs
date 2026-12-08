using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Processes;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Diagnostics;

/// <summary>
/// Asks this system: the environment, the session bus, helper programs, the profile's files and the user service. Only the Wayland registry
/// needs the platform layer, so the overlay executable supplies that question.
/// </summary>
/// <param name="Config">The loaded configuration, for the session file, the OCR languages and the language setting.</param>
/// <param name="Environment">Reads an environment variable.</param>
/// <param name="Home">The home directory that paths show as <c>~</c>.</param>
/// <param name="BundleDirectory">The release folder, for service setup's file inspection.</param>
public sealed record DoctorSystem(
    AppPaths Paths,
    AppConfig Config,
    Func<string, string?> Environment,
    string Home,
    string BundleDirectory,
    Func<CancellationToken, Task<DoctorWayland>> Wayland )
{
    /// <summary>How long a helper program may take to print its version.</summary>
    private static readonly TimeSpan HelperDeadline = TimeSpan.FromSeconds( 3 );

    /// <summary>Runs the helper programs whose versions the doctor reads; tests answer for them.</summary>
    public IProcessRunner Runner { get; init; } = new ProcessRunner( );

    public DoctorProbes Probes( ) => new( ReadDesktop, Wayland, stop => ReadPortals( Environment, stop ), Tools( ), ReadTray, ReadDaemon, ReadService,
        ReadHyprlandKeys, ReadPaths, ReadLanguage )
    {
        CommandsReceived = stop => DaemonCommandHistory.ReadAsync( Paths.StateDirectory, false, stop ),
        UnfinishedRecordings = _ => Task.FromResult( ReadRecordings( ) )
    };

    public static Task<(DoctorDesktop Desktop, DoctorWayland Wayland, DoctorPortals Portals)> ReadCaptureEnvironmentAsync( Func<string, string?> environment,
        Func<CancellationToken, Task<DoctorWayland>> wayland, TimeProvider time, CancellationToken stop )
    {
        var runner = new ProcessRunner( );

        return DoctorReportBuilder.ReadCaptureEnvironmentAsync( token => DesktopProbe.ReadAsync( environment, runner, HelperDeadline, token ),
            wayland, token => ReadPortals( environment, token ), time, DoctorReportBuilder.ProbeTimeout, stop );
    }

    private string? Bus => Environment( ConfigTokens.EnvironmentNames.DBUSSESSIONBUSADDRESS );

    private ImmutableArray<Recording.RecordingTakeInfo> ReadRecordings( ) =>
        Recording.RecordingTake.ReadUnfinished( Path.Combine( Paths.StateDirectory, ConfigTokens.PathNames.Recordings ) );

    private Task<DoctorDesktop> ReadDesktop( CancellationToken stop ) => DesktopProbe.ReadAsync( Environment, Runner, HelperDeadline, stop );

    private static Task<DoctorPortals> ReadPortals( Func<string, string?> environment, CancellationToken stop ) =>
        BusReadings.PortalsAsync( environment( ConfigTokens.EnvironmentNames.DBUSSESSIONBUSADDRESS ), stop );

    private Task<DoctorTray> ReadTray( CancellationToken stop ) => BusReadings.TrayAsync( Bus, stop );

    private Task<DoctorDaemon> ReadDaemon( CancellationToken stop ) => Task.FromResult( DaemonProbe.Read( Paths.StateDirectory, TimeProvider.System ) );

    private Task<DoctorService> ReadService( CancellationToken stop ) => ServiceProbe.ReadAsync( new IntegrationSetup( Paths, BundleDirectory ), stop );

    private Task<DoctorHyprlandKeys> ReadHyprlandKeys( CancellationToken stop ) => HyprlandKeysProbe.ReadAsync( Config, stop );

    private Task<ImmutableArray<DoctorPath>> ReadPaths( CancellationToken stop ) => Task.FromResult( PathProbe.Read( Paths, Config, Home ) );

    private Task<DoctorLanguage> ReadLanguage( CancellationToken stop ) =>
        Task.FromResult( LanguageProbe.Read( Config.Ui.Language, UiLanguageEnvironment.Read( Environment ) ) );

    private ImmutableArray<DoctorToolProbe> Tools( ) =>
    [
        new( DoctorNames.Tesseract, ToolProbe.TesseractFeatures,
            stop => ToolProbe.TesseractAsync( Runner, DoctorNames.Tesseract, Config.Capture.OcrLanguages, HelperDeadline, stop ) ),
        new( DoctorNames.WlCopy, ToolProbe.ClipboardFeatures, stop => ToolProbe.ClipboardAsync( Runner, DoctorNames.WlCopy, HelperDeadline, stop ) ),
        new( DoctorNames.WlPaste, ToolProbe.ClipboardFeatures, stop => ToolProbe.ClipboardAsync( Runner, DoctorNames.WlPaste, HelperDeadline, stop ) ),
        new( DoctorNames.Ffmpeg, ToolProbe.ReplayFeatures,
            stop => ToolProbe.OptionalAsync( Runner, DoctorNames.Ffmpeg, "-version", ToolProbe.ReplayFeatures, HelperDeadline, stop ) ),
        new( DoctorNames.Pdftoppm, ToolProbe.PdfImportFeatures,
            stop => ToolProbe.OptionalAsync( Runner, DoctorNames.Pdftoppm, "-v", ToolProbe.PdfImportFeatures, HelperDeadline, stop ) ),
        new( DoctorNames.Pdfinfo, ToolProbe.PdfImportFeatures,
            stop => ToolProbe.OptionalAsync( Runner, DoctorNames.Pdfinfo, "-v", ToolProbe.PdfImportFeatures, HelperDeadline, stop ) ),
        new( DoctorNames.ScreenRecorder, ToolProbe.RecordingFeatures,
            stop => ToolProbe.OptionalAsync( Runner, DoctorNames.ScreenRecorder, "--version", ToolProbe.RecordingFeatures, HelperDeadline, stop ) ),
        new( ProtocolNames.NotifySend, ToolProbe.NotificationFeatures,
            stop => ToolProbe.OptionalAsync( Runner, ProtocolNames.NotifySend, "--version", ToolProbe.NotificationFeatures, HelperDeadline, stop ) )
    ];
}
