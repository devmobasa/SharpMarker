using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Win32.SafeHandles;
using Tmds.DBus.Protocol;

namespace SharpMarker.TestSupport;

/// <summary>A private dbus-daemon on a temporary socket, killed on dispose.</summary>
internal sealed class PrivateBus : IDisposable
{
    private readonly Process _process;

    private readonly string _directory;

    private PrivateBus( Process process, string directory, string address )
    {
        _process = process;
        _directory = directory;
        Address = address;
    }

    public string Address { get; }

    public static PrivateBus Start( )
    {
        if ( !OperatingSystem.IsLinux( ) || !File.Exists( "/usr/bin/dbus-daemon" ) )
        {
            Assert.Skip( "Needs /usr/bin/dbus-daemon on Linux." );
        }

        var directory = Directory.CreateTempSubdirectory( "sharp-marker-bus-" ).FullName;

        var config = Path.Combine( directory, "bus.conf" );
        File.WriteAllText( config, $"""
            <!DOCTYPE busconfig PUBLIC "-//freedesktop//DTD D-Bus Bus Configuration 1.0//EN" "http://www.freedesktop.org/standards/dbus/1.0/busconfig.dtd">
            <busconfig>
              <type>session</type>
              <listen>unix:dir={directory}</listen>
              <auth>EXTERNAL</auth>
              <policy context="default">
                <allow send_destination="*" eavesdrop="true"/>
                <allow eavesdrop="true"/>
                <allow own="*"/>
              </policy>
            </busconfig>
            """ );

        var start = new ProcessStartInfo( "/usr/bin/dbus-daemon" ) { RedirectStandardOutput = true, UseShellExecute = false };
        start.ArgumentList.Add( "--config-file=" + config );
        start.ArgumentList.Add( "--nofork" );
        start.ArgumentList.Add( "--print-address" );
        var process = Process.Start( start ) ?? throw new InvalidOperationException( "dbus-daemon did not start." );
        var address = process.StandardOutput.ReadLine( ) ?? throw new InvalidOperationException( "dbus-daemon printed no address." );

        return new PrivateBus( process, directory, address.Trim( ) );
    }

    public void Dispose( )
    {
        _process.Kill( );
        _process.WaitForExit( );
        _process.StandardOutput.Dispose( );
        _process.Dispose( );
        Directory.Delete( _directory, recursive: true );
    }
}

internal sealed record OpenFileCall(
    string Handle,
    string ParentWindow,
    string Title,
    string Token,
    bool Multiple,
    string[] Filters,
    string CurrentFilter,
    bool Screenshot = false,
    bool Interactive = false );

/// <summary>
/// One <c>OpenURI</c> interface call: <paramref name="Descriptor"/> is the path its descriptor named on arrival, and
/// <paramref name="Writable"/> whether that descriptor was open for writing.
/// </summary>
internal sealed record OpenUriCall( string Handle, string Method, string ParentWindow, string? Uri, string? Descriptor, string[] Options,
    bool Writable = false );

internal enum FakeMode
{
    RespondBeforeReply,

    RespondAfterReply,

    RespondOnOtherPath,

    RespondOnOtherPathBeforeReply,

    RespondOnUnrelatedPathThenReturnedPath,

    NeverRespond,

    NeverReply,

    ReplyWhenReleased,

    /// <summary>A call replies at once and responds only when released, as a screenshot or application chooser waits for the person.</summary>
    RespondWhenReleased,

    ReplyError,
}

internal sealed record FakeBehavior( FakeMode Mode, uint Code = 0, string? Uri = null, string Error = "" )
{
    public VariantValue? Color { get; init; }

    public bool ReturnsOtherPath =>
        Mode is FakeMode.RespondOnOtherPath or FakeMode.RespondOnOtherPathBeforeReply or FakeMode.RespondOnUnrelatedPathThenReturnedPath;

    public static FakeBehavior RespondBeforeReply( uint code, string uri ) => new( FakeMode.RespondBeforeReply, code, uri );

    public static FakeBehavior RespondAfterReply( uint code ) => new( FakeMode.RespondAfterReply, code );

    public static FakeBehavior RespondOnOtherPath( string uri ) => new( FakeMode.RespondOnOtherPath, 0, uri );

    public static FakeBehavior RespondOnOtherPathBeforeReply( string uri ) => new( FakeMode.RespondOnOtherPathBeforeReply, 0, uri );

    public static FakeBehavior RespondOnUnrelatedPathThenReturnedPath( string uri ) => new( FakeMode.RespondOnUnrelatedPathThenReturnedPath, 0, uri );

    public static FakeBehavior NeverRespond( ) => new( FakeMode.NeverRespond );

    public static FakeBehavior NeverReply( ) => new( FakeMode.NeverReply );

    public static FakeBehavior ReplyWhenReleased( ) => new( FakeMode.ReplyWhenReleased );

    public static FakeBehavior RespondWhenReleased( uint code ) => new( FakeMode.RespondWhenReleased, code );

    public static FakeBehavior ReplyError( string error ) => new( FakeMode.ReplyError, Error: error );
}

/// <summary>
/// Owns <c>org.freedesktop.portal.Desktop</c> on the private bus and answers <c>OpenFile</c>, <c>OpenURI</c> and
/// <c>Request.Close</c> like xdg-desktop-portal: the Response signal goes to the caller only.
/// </summary>
internal sealed class FakePortal( DBusConnection connection, FakeBehavior behavior ) : IPathMethodHandler, IAsyncDisposable
{
    private readonly TaskCompletionSource<OpenFileCall> _call = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private readonly ConcurrentQueue<OpenUriCall> _openUriCalls = new( );

    private readonly TaskCompletionSource<string> _closed = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private readonly TaskCompletionSource _stopped = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private readonly TaskCompletionSource _replyReleased = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private bool _disposed;

    public Task<OpenFileCall> Call => _call.Task;

    /// <summary>Every <c>org.freedesktop.portal.OpenURI</c> call so far, in arrival order.</summary>
    public IReadOnlyCollection<OpenUriCall> OpenUriCalls => _openUriCalls;

    public Task<string> Closed => _closed.Task;

    public string Path => "/org/freedesktop/portal/desktop";

    public bool HandlesChildPaths => true;

    public static async Task<FakePortal> StartAsync( string address, FakeBehavior behavior )
    {
        var connection = new DBusConnection( address );
        await connection.ConnectAsync( );
        var portal = new FakePortal( connection, behavior );
        connection.AddMethodHandler( portal );
        await connection.RequestNameAsync( "org.freedesktop.portal.Desktop" );

        // The name's reply resumes this start on the connection's receive loop, and the caller would resume there too. A caller that then
        // blocks, as a native owner's pump does, would stop the portal answering, so the start ends on the thread pool.
        await Task.Yield( );

        return portal;
    }

    /// <summary>
    /// Lets a <see cref="FakeMode.ReplyWhenReleased"/> call reply with its request handle, or a <see cref="FakeMode.RespondWhenReleased"/>
    /// call send its response.
    /// </summary>
    public void ReleaseReply( ) => _replyReleased.TrySetResult( );

    public ValueTask HandleMethodAsync( MethodContext context )
    {
        var request = context.Request;
        if ( request is { InterfaceAsString: "org.freedesktop.portal.Request", MemberAsString: "Close" } )
        {
            _closed.TrySetResult( request.PathAsString ?? "" );
            using var close = context.CreateReplyWriter( "" );
            context.Reply( close.CreateMessage( ) );

            return ValueTask.CompletedTask;
        }

        if ( request.InterfaceAsString == "org.freedesktop.portal.OpenURI" )
        {
            return AnswerOpenUri( context );
        }

        var screenshot = request is { InterfaceAsString: "org.freedesktop.portal.Screenshot", MemberAsString: "Screenshot" or "PickColor" };
        if ( !screenshot && (request.InterfaceAsString != "org.freedesktop.portal.FileChooser" || request.MemberAsString != "OpenFile") )
        {
            context.ReplyUnknownMethodError( );

            return ValueTask.CompletedTask;
        }

        if ( behavior.Mode == FakeMode.ReplyError )
        {
            context.ReplyError( behavior.Error, "Not here." );

            return ValueTask.CompletedTask;
        }

        var reader = request.GetBodyReader( );
        var parent = reader.ReadString( );
        var title = screenshot ? string.Empty : reader.ReadString( );
        var options = reader.ReadDictionaryOfStringToVariantValue( );
        var token = options["handle_token"]
            .GetString( );

        var sender = request.SenderAsString ?? "";
        var handle = behavior.ReturnsOtherPath
            ? "/org/freedesktop/portal/desktop/request/legacy/other"
            : $"/org/freedesktop/portal/desktop/request/{sender.TrimStart( ':' ).Replace( '.', '_' )}/{token}";

        var filters = screenshot ? default : options["filters"];
        var call = new OpenFileCall( handle, parent, title, token, !screenshot &&
                                                                   options["multiple"]
                                                                       .GetBool( ), screenshot
                ? []
                :
                [
                    .. Enumerable
                        .Range( 0, filters.Count )
                        .Select( index => Describe( filters.GetItem( index ) ) )
                ], screenshot ? string.Empty : Describe( options["current_filter"] ), screenshot,
            screenshot && options.TryGetValue( "interactive", out var interactive ) && interactive.GetBool( ) );

        if ( behavior.Mode == FakeMode.RespondOnUnrelatedPathThenReturnedPath )
        {
            SendResponse( screenshot, sender, "/org/freedesktop/portal/desktop/request/legacy/unrelated", "file:///tmp/unrelated.png" );
            SendResponse( screenshot, sender, handle, behavior.Uri );
        }

        if ( behavior.Mode is FakeMode.RespondBeforeReply or FakeMode.RespondOnOtherPathBeforeReply )
        {
            SendResponse( screenshot, sender, handle, behavior.Uri );
        }

        if ( behavior.Mode == FakeMode.NeverReply )
        {
            // Returning would let the library answer for the handler; hold the call until disposal.
            _call.TrySetResult( call );

            return new ValueTask( _stopped.Task );
        }

        if ( behavior.Mode == FakeMode.ReplyWhenReleased )
        {
            _call.TrySetResult( call );

            return ReplyWhenReleasedAsync( context, handle );
        }

        Reply( context, handle );
        if ( behavior.Mode is FakeMode.RespondAfterReply or FakeMode.RespondOnOtherPath )
        {
            SendResponse( screenshot, sender, handle, behavior.Uri );
        }

        _call.TrySetResult( call );

        if ( behavior.Mode == FakeMode.RespondWhenReleased )
        {
            _ = RespondScreenshotWhenReleasedAsync( screenshot, sender, handle );
        }

        return ValueTask.CompletedTask;
    }

    private async Task RespondScreenshotWhenReleasedAsync( bool screenshot, string sender, string handle )
    {
        await Task
            .WhenAny( _replyReleased.Task, _stopped.Task )
            .ConfigureAwait( false );

        if ( _replyReleased.Task.IsCompleted )
        {
            SendResponse( screenshot, sender, handle, behavior.Uri );
        }
    }

    public ValueTask DisposeAsync( )
    {
        if ( !_disposed )
        {
            _disposed = true;
            _stopped.TrySetResult( );
            connection.Dispose( );
        }

        return ValueTask.CompletedTask;
    }

    private static void Reply( MethodContext context, string handle )
    {
        using var writer = context.CreateReplyWriter( "o" );
        writer.WriteObjectPath( handle );
        context.Reply( writer.CreateMessage( ) );
    }

    private async ValueTask ReplyWhenReleasedAsync( MethodContext context, string handle )
    {
        await Task
            .WhenAny( _replyReleased.Task, _stopped.Task )
            .ConfigureAwait( false );

        if ( _replyReleased.Task.IsCompleted )
        {
            Reply( context, handle );
        }
    }

    private async Task RespondWhenReleasedAsync( string sender, string handle, uint code )
    {
        await Task
            .WhenAny( _replyReleased.Task, _stopped.Task )
            .ConfigureAwait( false );

        if ( _replyReleased.Task.IsCompleted )
        {
            SendResponse( false, sender, handle, null, code );
        }
    }

    /// <summary>
    /// Answers <c>OpenURI</c> like xdg-desktop-portal: <c>OpenFile</c> and <c>OpenDirectory</c> take a descriptor, recorded as the
    /// path it names, and <c>OpenURI</c> answers a file URI with response 2 because it opens only other schemes. Only the
    /// <see cref="FakeMode.RespondBeforeReply"/>, <see cref="FakeMode.RespondAfterReply"/> and <see cref="FakeMode.RespondWhenReleased"/> modes
    /// send a response here.
    /// </summary>
    private ValueTask AnswerOpenUri( MethodContext context )
    {
        var request = context.Request;
        var method = request.MemberAsString ?? "";
        var signature = method is "OpenFile" or "OpenDirectory" ? "sha{sv}" : method == "OpenURI" ? "ssa{sv}" : null;
        if ( signature is null )
        {
            context.ReplyUnknownMethodError( );

            return ValueTask.CompletedTask;
        }

        if ( request.SignatureAsString != signature )
        {
            context.ReplyError( "org.freedesktop.DBus.Error.InvalidArgs", $"{method} takes ({signature})." );

            return ValueTask.CompletedTask;
        }

        if ( behavior.Mode == FakeMode.ReplyError )
        {
            context.ReplyError( behavior.Error, "Not here." );

            return ValueTask.CompletedTask;
        }

        var reader = request.GetBodyReader( );
        var parent = reader.ReadString( );
        var uri = method == "OpenURI" ? reader.ReadString( ) : null;
        var (descriptor, writable) = uri is null ? ReadDescriptor( ref reader ) : (null, false);
        var options = reader.ReadDictionaryOfStringToVariantValue( );
        var token = options["handle_token"]
            .GetString( );

        var sender = request.SenderAsString ?? "";
        var handle = $"/org/freedesktop/portal/desktop/request/{sender.TrimStart( ':' ).Replace( '.', '_' )}/{token}";
        _openUriCalls.Enqueue( new OpenUriCall( handle, method, parent, uri, descriptor, [.. options.Keys.Order( StringComparer.Ordinal )], writable ) );

        var code = uri is not null && uri.StartsWith( "file:", StringComparison.OrdinalIgnoreCase ) ? 2u : behavior.Code;
        if ( behavior.Mode == FakeMode.RespondBeforeReply )
        {
            SendResponse( false, sender, handle, null, code );
        }

        Reply( context, handle );
        if ( behavior.Mode == FakeMode.RespondAfterReply )
        {
            SendResponse( false, sender, handle, null, code );
        }

        if ( behavior.Mode == FakeMode.RespondWhenReleased )
        {
            _ = RespondWhenReleasedAsync( sender, handle, code );
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>Takes the call's descriptor and reads the path it names through <c>/proc/self/fd</c>, as the portal does.</summary>
    /// <summary>The path a received descriptor names, and whether its access mode (the low bits of fdinfo's octal flags) is read-write.</summary>
    private static (string? Path, bool Writable) ReadDescriptor( ref Reader reader )
    {
        using var received = reader.ReadHandle<SafeFileHandle>( );
        var descriptor = received.DangerousGetHandle( );
        var flags = File
            .ReadLines( $"/proc/self/fdinfo/{descriptor}" )
            .First( line => line.StartsWith( "flags:", StringComparison.Ordinal ) );

        return (new FileInfo( $"/proc/self/fd/{descriptor}" ).LinkTarget, (Convert.ToInt32( flags["flags:".Length..].Trim( ), 8 ) & 3) == 2);
    }

    private void SendResponse( bool screenshot, string destination, string handle, string? uri, uint? code = null )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteSignalHeader( destination, handle, "org.freedesktop.portal.Request", "Response", "ua{sv}" );
        writer.WriteUInt32( code ?? behavior.Code );
        var results = new Dictionary<string, VariantValue>( );
        if ( uri is not null )
        {
            results[screenshot ? "uri" : "uris"] = screenshot ? uri : VariantValue.Array( new[] { uri } );
        }

        if ( behavior.Color is { } color )
        {
            results["color"] = color;
        }

        writer.WriteDictionary( results );
        connection.TrySendMessage( writer.CreateMessage( ) );
    }

    private static string Describe( VariantValue filter )
    {
        var patterns = filter.GetItem( 1 );

        return filter
                   .GetItem( 0 )
                   .GetString( ) +
               ":" +
               string.Join( ",", Enumerable
                   .Range( 0, patterns.Count )
                   .Select( index => patterns.GetItem( index ) )
                   .Select( pattern => $"{pattern.GetItem( 0 ).GetUInt32( )}:{pattern.GetItem( 1 ).GetString( )}" ) );
    }
}
