using SharpMarker.Config;
using SharpMarker.Diagnostics;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.App.Mac;

/// <summary>Scripted owner-thread input and existing host services, without a panel, native shortcut or default profile.</summary>
internal sealed partial class PreviewSmokeScenario : IAsyncDisposable
{
    private readonly PreviewSmokeOptions _options;

    private readonly Action<MacSmokeEvent> _report;

    private readonly PreviewProfile _profile;

    private readonly PreviewSessionFiles _files;

    private readonly bool _ownsSession;

    private PreviewRecoveryStore? _recovery;

    private Task _settings = Task.CompletedTask;

    private readonly IPreviewTextRecognizer? _recognizer;

    private readonly TimeProvider? _time;

    internal PreviewSmokeScenario( PreviewSmokeOptions options, Action<MacSmokeEvent> report, PreviewSession? session = null,
        PreviewSmokeScreen? screen = null, IPreviewTextRecognizer? recognizer = null, TimeProvider? time = null )
    {
        _options = options;
        _report = report;
        _screen = screen;
        _recognizer = recognizer;
        _time = time;
        Directory.CreateDirectory( options.Output );
        Directory.CreateDirectory( options.Profile );
        Session = session ?? new( new PreviewSessionServices { Time = time } ) { PdfImporter = new( MacPdfDocument.Open ) };
        Session.Profile.OverlayShowing = static ( ) => false;
        _ownsSession = session is null;
        _profile = new( options.Profile );
        _files = new( options.Profile, ( ) => Session.ImageAssets );
        Session.RetainAssetsRequested = _files.Capture;
        Session.SettingsChanged += SaveSettings;
    }

    internal PreviewSession Session { get; }

    internal string Phase => _options.Phase;

    internal bool Passed { get; private set; } = true;

    internal async Task RunAsync( )
    {
        Session.CheckOwner( );
        var preferences = await Task.Run( ( ) => _profile.Load( ) );
        Require( preferences.Problems.IsEmpty, string.Join( "; ", preferences.Problems.Select( problem => problem( UiText.English ) ) ) );
        Session.ApplyPreferences( preferences );
        if ( Session.Target is null )
        {
            Session.Resize( new( PreviewSizes.Width, PreviewSizes.Height ), TestScale );
        }

        switch ( _options.Phase )
        {
            case MacSmokeProtocol.Prepare:
                await Step( MacSmokeProtocol.Draw, DrawHistory );
                await Step( MacSmokeProtocol.ToolbarSave, SaveToolbar );
                await Step( MacSmokeProtocol.SessionSave, SaveSession );

                break;
            case MacSmokeProtocol.Verify:
                await Step( MacSmokeProtocol.ToolbarRead, ReadToolbar );
                await Step( MacSmokeProtocol.SessionRead, ReadSession );
                await Step( MacSmokeProtocol.Png, ExportPng );
                await Step( MacSmokeProtocol.Pdf, ExportPdf );
                await Step( MacSmokeProtocol.Svg, ExportSvg );
                await Step( MacSmokeProtocol.ImportPdf, ImportPdf );
                await Step( MacSmokeProtocol.Replay, ExportReplay );

                break;
            case MacSmokeProtocol.Checkpoint:
                await Step( MacSmokeProtocol.RecoveryReady, Checkpoint );

                break;
            case MacSmokeProtocol.Recover:
                await Step( MacSmokeProtocol.RecoveryRead, Recover );

                break;
            case MacSmokeProtocol.Screen:
                await RunScreen( );

                break;
        }

        await _settings;
    }

    private async Task Step( string name, Func<Task<MacSmokeEvent>> action )
    {
        MacSmokeEvent result;
        try
        {
            result = await action( );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            result = new( name, MacSmokeProtocol.Fail, error.ToString( ) );
        }

        Passed &= result.Status != MacSmokeProtocol.Fail;
        _report( result );
    }

    private void SaveSettings( PreviewSettingsChange change )
    {
        if ( change is PreviewToolbarChange toolbar )
        {
            var write = _profile.PrepareToolbar( toolbar.Toolbar );
            _settings = WriteSettings( _settings, write );
        }
    }

    private static async Task WriteSettings( Task previous, Action write )
    {
        await previous;
        await Task.Run( write );
    }

    public async ValueTask DisposeAsync( )
    {
        await _settings;
        if ( _recovery is { } recovery )
        {
            await recovery.DisposeAsync( );
        }

        _files.Dispose( );
        Session.RetainAssetsRequested = null;
        Session.SettingsChanged -= SaveSettings;
        if ( _ownsSession )
        {
            Session.Dispose( );
        }
    }

    private string Artifact( string name ) => Path.Combine( _options.Output, name );

    private static MacSmokeEvent Success( string step, string reason, params string[] artifacts ) =>
        new( step, MacSmokeProtocol.Pass, reason, artifacts );

    private static void Require( bool condition, string reason )
    {
        if ( !condition )
        {
            throw new InvalidDataException( reason );
        }
    }

    private const float TestScale = 2;
}
