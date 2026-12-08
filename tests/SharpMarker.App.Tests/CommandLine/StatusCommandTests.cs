using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Text.Json;
using SharpMarker.App;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
[Collection( "Native overlay" )]
public sealed class StatusCommandTests : IDisposable
{
    private readonly CommandLineTests _cli = new( );

    public void Dispose( ) => _cli.Dispose( );

    [Fact]
    public async Task StatusWithoutAHolderExitsThreeWithOneLineOfAdvice( )
    {
        var result = await _cli.Run( "--status" );

        Assert.Equal( 3, result.ExitCode );
        Assert.Empty( result.Output );
        Assert.Contains( "wayscriber --daemon", Assert.Single( result.Error.TrimEnd( ).Split( '\n' ) ) );
    }

    [Fact]
    public async Task StatusWithoutAHolderReportsTheVersionAndRunningStateInJson( )
    {
        var result = await _cli.Run( "--status", "--json" );

        Assert.Equal( 3, result.ExitCode );
        using var json = JsonDocument.Parse( result.Output );
        Assert.Equal( 1, json.RootElement.GetProperty( "version" ).GetInt32( ) );
        Assert.False( json.RootElement.GetProperty( "running" ).GetBoolean( ) );
        Assert.Contains( "wayscriber --daemon", json.RootElement.GetProperty( "message" ).GetString( ) );
    }

    [Fact]
    public void ScreencopyNeedsBothExtGlobalsOrTheWlrGlobal( )
    {
        var wayland = new DoctorWayland( DoctorReach.Reached, null,
            [new( "ext_image_copy_capture_manager_v1", 1, DoctorNeed.Optional, [DoctorFeature.ScreenCapture] )] );

        Assert.False( StatusCapabilities.ScreencopyAvailable( wayland ) );
        var pair = wayland with
        {
            Protocols = wayland.Protocols.Add( new( "ext_output_image_capture_source_manager_v1", 1, DoctorNeed.Optional, [DoctorFeature.ScreenCapture] ) )
        };

        Assert.True( StatusCapabilities.ScreencopyAvailable( pair ) );
    }

    [Fact]
    public async Task TheOwnerCanReportAHiddenInstanceWithoutShowingTheOverlay( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        var query = new RemoteAsked( new( RemoteRequestKind.Status ), CancellationToken.None );

        daemon.Handle( query );

        var reply = await query.Reply;
        Assert.Equal( RemoteReplyCode.Done, reply.Code );
        var status = JsonSerializer.Deserialize( reply.Data!.Value, CliJson.Default.StatusReport );
        Assert.NotNull( status );
        Assert.True( status.Running );
        Assert.False( status.Shown );
        Assert.Equal( "daemon", status.Host );
        Assert.Equal( Environment.ProcessId, status.Pid );
        Assert.Equal( "overlay", status.Board.Id );
        Assert.Null( daemon.Overlay );
    }

    [Fact]
    public async Task LiveStatusReturnsCaptureCapabilitiesWithoutRunningDoctorTools( )
    {
        using var doctorTool = new StandInTool( """
            printf '%s\n' "$*" >> "$0.calls"
            printf '%s\n' 'notify-send 1.0'
            """, SharpMarker.Services.ProtocolNames.NotifySend );
        using var daemon = new DaemonControlTests.Daemon( );
        var send = RemoteRequests( daemon );
        var profile = new[] { "HOME", "XDG_CONFIG_HOME", "XDG_STATE_HOME", "XDG_DATA_HOME" };
        var original = profile
            .Append( "PATH" )
            .ToDictionary( name => name, Environment.GetEnvironmentVariable );
        try
        {
            foreach ( var variable in profile )
            {
                Environment.SetEnvironmentVariable( variable, _cli.Profile( variable ) );
            }

            Environment.SetEnvironmentVariable( "PATH", doctorTool.Folder );
            var pending = send( new( RemoteRequestKind.Status ), TestContext.Current.CancellationToken );
            daemon.DrainUntil( ( ) => pending.IsCompleted );
            var reply = await pending;

            Assert.Equal( RemoteReplyCode.Done, reply.Code );
            var status = JsonSerializer.Deserialize( reply.Data!.Value, CliJson.Default.StatusReport );
            Assert.Equal( new StatusCapabilities( false, false, false, false ), status?.Capabilities );
            Assert.False( doctorTool.Called( ) );
        }
        finally
        {
            foreach ( var (variable, value) in original )
            {
                Environment.SetEnvironmentVariable( variable, value );
            }
        }
    }

    private static Func<RemoteCommandRequest, CancellationToken, Task<RemoteCommandReply>> RemoteRequests( DaemonControlTests.Daemon daemon )
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var app = typeof( DaemonControlTests.Daemon ).GetField( "_app", flags )!.GetValue( daemon );

        return typeof( ActiveApplication )
            .GetMethod( "RequestRemote", flags )!
            .CreateDelegate<Func<RemoteCommandRequest, CancellationToken, Task<RemoteCommandReply>>>( app );
    }

    [Theory]
    [InlineData( RemoteRequestKind.Status )]
    [InlineData( RemoteRequestKind.ListCommands )]
    public async Task ReadRequestsDoNotRequestAnOverlayFrame( RemoteRequestKind kind )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        var overlay = ( WaylandOverlayRuntime ) RuntimeHelpers.GetUninitializedObject( typeof( WaylandOverlayRuntime ) );
        typeof( WaylandOverlayRuntime ).GetField( "_activated", BindingFlags.Instance | BindingFlags.NonPublic )!.SetValue( overlay, true );
        ShowingInternals.Install( daemon.Showing, overlay );
        var query = new RemoteAsked( new( kind ), CancellationToken.None );

        try
        {
            // This overlay has no monitor state. A request for a frame would try to access it.
            daemon.Handle( query );

            Assert.True( query.Reply.IsCompletedSuccessfully );
            Assert.Equal( RemoteReplyCode.Done, (await query.Reply).Code );
        }
        finally
        {
            ShowingInternals.Install( daemon.Showing, null );
        }
    }
}
