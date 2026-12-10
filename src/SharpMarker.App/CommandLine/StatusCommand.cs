using SharpMarker.Config;
using SharpMarker.Interaction.Names;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;
using static SharpMarker.App.CliOutput;

namespace SharpMarker.App;

internal static class StatusCommand
{
    internal static int Run( LaunchOptions options, AppPaths paths, TextWriter output, TextWriter errors, TimeProvider time )
    {
        var reply = RemoteCommands.Request( paths, new( RemoteRequestKind.Status ), time );
        var text = CliText.For( options.Language );
        if ( reply is { Code: RemoteReplyCode.Done, Data: { } data } )
        {
            var status = System.Text.Json.JsonSerializer.Deserialize( data, CliJson.Default.StatusReport );
            if ( status is { Capabilities: not null } )
            {
                Write( options, output, text, status );

                return CliExit.Done;
            }
        }

        if ( reply.Code == RemoteReplyCode.NotRunning )
        {
            return NotRunning( options, output, errors, text );
        }

        return CliOutput.Fail( options.Json, CliErrorCode.Unavailable, text.Captions[CliCaption.RemoteUnavailable], CliExit.Failed, errors, output );
    }

    private static int NotRunning( LaunchOptions options, TextWriter output, TextWriter errors, CliText text )
    {
        var message = text.Captions[CliCaption.NoDaemon];
        if ( options.Json )
        {
            CliOutput.Write( output, new StatusStopped( false, CliErrorCode.NotRunning, message ), context => context.StatusStopped );
        }
        else
        {
            errors.WriteLine( message );
        }

        return CliExit.NotFound;
    }

    internal static void Write( LaunchOptions options, TextWriter output, CliText text, StatusReport status )
    {
        var capabilities = status.Capabilities!;
        if ( options.Json )
        {
            CliOutput.Write( output, status, context => context.StatusReport );

            return;
        }

        var visibility = text.Captions[status.Shown ? CliCaption.StatusShown : CliCaption.StatusHidden];
        output.WriteLine( text.Format( CliCaption.StatusOverview, EscapeValue( status.Host ), visibility, EscapeValue( status.Mode ),
            EscapeValue( status.Recording ) ) );

        output.WriteLine( text.Format( CliCaption.StatusTool, EscapeValue( status.Tool ), EscapeValue( status.Colour ), status.Size ) );
        output.WriteLine( text.Format( CliCaption.StatusCanvas, EscapeValue( status.Board.Label ), EscapeValue( status.Page.Label ) ) );
        output.WriteLine( text.Format( CliCaption.StatusSession, EscapeValue( status.SessionFile ) ) );
        output.WriteLine( text.Format( CliCaption.StatusProcess, status.Pid, status.MemoryBytes, EscapeValue( status.AppVersion ) ) );
        output.WriteLine( text.Format( CliCaption.ConfigPath, EscapeValue( status.ConfigPath ) ) );
        output.WriteLine( text.Format( CliCaption.LogPath, EscapeValue( status.LogPath ) ) );
        output.WriteLine( text.Format( CliCaption.SocketPath, EscapeValue( status.SocketPath ) ) );
        output.WriteLine( text.Format( CliCaption.StatusCapabilities, YesNo( text, capabilities.Freeze ), YesNo( text, capabilities.Screencopy ),
            YesNo( text, capabilities.Portal ), YesNo( text, capabilities.WindowPicking ) ) );
    }

    private static string YesNo( CliText text, bool value ) => text.Captions[value ? CliCaption.StatusYes : CliCaption.StatusNo];
}

internal sealed record StatusReport( string Host, bool Shown, string Mode, string Recording, string Tool, string Colour, float Size,
    StatusTarget Board, StatusTarget Page, string SessionFile, int Pid, long MemoryBytes, string AppVersion, string ConfigPath, string LogPath,
    string SocketPath, bool CaptureEnabled )
{
    public int Version => CliOutput.Version;

    public bool Running => true;

    public StatusCapabilities? Capabilities { get; init; }
}

internal sealed record StatusStopped( bool Running, string Code, string Message )
{
    public int Version => CliOutput.Version;
}

internal sealed record StatusTarget( string Id, string Label );

internal sealed record StatusCapabilities( bool Freeze, bool Screencopy, bool Portal, bool WindowPicking )
{
    internal static StatusCapabilities From( DoctorDesktop desktop, DoctorWayland wayland, DoctorPortals portals, bool captureEnabled )
    {
        var screencopy = ScreencopyAvailable( wayland );
        var portal = portals.Interfaces.Any( entry => entry.Version is not null && entry.Features.Contains( DoctorFeature.PortalScreenshots ) );
        var freeze = captureEnabled && screencopy;
        var windowPicking = freeze && desktop.Compositor?.Version is not null;

        return new( freeze, screencopy, portal, windowPicking );
    }

    internal static bool ScreencopyAvailable( DoctorWayland wayland ) =>
        Offers( wayland, WaylandInterfaceNames.ZwlrScreencopyManagerV1 ) ||
        (Offers( wayland, WaylandInterfaceNames.ExtImageCopyCaptureManagerV1 ) &&
         Offers( wayland, WaylandInterfaceNames.ExtOutputImageCaptureSourceManagerV1 ));

    private static bool Offers( DoctorWayland wayland, string name ) =>
        wayland.Protocols.Any( entry => entry.Interface == name && entry.Version is not null );
}

internal enum StatusHost
{
    Daemon, Standalone
}

internal enum StatusOverlayMode
{
    Draw, Passthrough, Frozen, Zoom
}
