using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Text;
using SharpMarker.Domain;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>
/// Hyprland tells the focused monitor and the pointer over its request socket, so a showing starts no process. A stand-in socket answers, and
/// a stand-in <c>hyprctl</c> records whether it was asked after all.
/// </summary>
[Collection( ReceivedCommandSocketCollection.Name )]
[Trait( "Category", "Linux" )]
[SupportedOSPlatform( "linux" )]
public sealed class HyprlandOutputLookupTests : IDisposable
{
    private const string RecordCall = "printf '%s\\n' \"$*\" >> \"$0.calls\"\n";

    private const string FocusedByTool = """[{"name":"TOOL","focused":true}]""";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds( 10 );

    private readonly DirectoryInfo _runtime = Directory.CreateTempSubdirectory( "sm-hypr-" );

    private readonly StandInTool _hyprctl = new( RecordCall + "printf '%s' '" + FocusedByTool + "'", "hyprctl" );

    private readonly Dictionary<string, string?> _previous;

    public HyprlandOutputLookupTests( )
    {
        var instance = _runtime.CreateSubdirectory( "hypr" ).CreateSubdirectory( "test" );
        SocketPath = Path.Combine( instance.FullName, ".socket.sock" );
        var environment = new Dictionary<string, string?>
        {
            ["PATH"] = _hyprctl.Folder,
            ["XDG_RUNTIME_DIR"] = _runtime.FullName,
            ["HYPRLAND_INSTANCE_SIGNATURE"] = "test",
            ["SWAYSOCK"] = null
        };

        _previous = environment.Keys.ToDictionary( name => name, Environment.GetEnvironmentVariable );
        SetEnvironment( environment );
    }

    private string SocketPath { get; }

    [Fact]
    public async Task TheFocusedMonitorComesFromTheSocketWithoutAProcess( )
    {
        using var listener = Listen( );
        var compositor = AnswerAsync( listener, """[{"name":"LEFT","focused":false},{"name":"RIGHT","focused":true}]""" );

        var output = await Locator( ).FindAsync( TestContext.Current.CancellationToken );

        Assert.Equal( "RIGHT", output );
        Assert.False( _hyprctl.Called( ) );
        Assert.Equal( "j/monitors", await compositor );
    }

    [Fact]
    public async Task ThePointerComesFromTheSocketWithoutAProcess( )
    {
        using var listener = Listen( );
        var compositor = AnswerAsync( listener, """{"x":-1400,"y":32}""" );

        var pointer = await Locator( ).FindPointerAsync( TestContext.Current.CancellationToken );

        Assert.Equal( new Point2( -1400, 32 ), pointer );
        Assert.False( _hyprctl.Called( ) );
        Assert.Equal( "j/cursorpos", await compositor );
    }

    [Fact]
    public async Task AMissingSocketLeavesTheQuestionToHyprctl( )
    {
        var output = await Locator( ).FindAsync( TestContext.Current.CancellationToken );

        Assert.Equal( "TOOL", output );
        Assert.Equal( ["-j monitors"], _hyprctl.Calls( ) );
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "unknown request" )]
    public async Task AnUnreadableAnswerLeavesTheQuestionToHyprctl( string answer )
    {
        using var listener = Listen( );
        var compositor = AnswerAsync( listener, answer );

        var output = await Locator( ).FindAsync( TestContext.Current.CancellationToken );

        Assert.Equal( "TOOL", output );
        await compositor;
    }

    /// <summary>The silent compositor would keep hyprctl waiting on the same socket, so the overlay opens on the default monitor instead.</summary>
    [Fact]
    public async Task ASilentCompositorIsNotAskedAgainThroughHyprctl( )
    {
        using var listener = Listen( );
        var lookup = Locator( ).FindAsync( TestContext.Current.CancellationToken );
        using var client = await AcceptAsync( listener );

        var output = await lookup.WaitAsync( Patience, TestContext.Current.CancellationToken );

        Assert.Null( output );
        Assert.False( _hyprctl.Called( ) );
    }

    [Fact]
    public async Task ACancelledLookupAsksNobodyElse( )
    {
        using var listener = Listen( );
        using var showing = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var lookup = Locator( ).FindAsync( showing.Token );
        using var client = await AcceptAsync( listener );

        await showing.CancelAsync( );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => lookup );
        Assert.False( _hyprctl.Called( ) );
    }

    private static ActiveOutputLocator Locator( ) => new( TimeProvider.System );

    /// <summary>The next connection. The wait is bounded, so a lookup that never connects fails its test.</summary>
    private static async Task<Socket> AcceptAsync( Socket listener )
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        patience.CancelAfter( Patience );

        return await listener.AcceptAsync( patience.Token );
    }

    private Socket Listen( )
    {
        var listener = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        listener.Bind( new UnixDomainSocketEndPoint( SocketPath ) );
        listener.Listen( 1 );

        return listener;
    }

    /// <summary>Accepts one request, answers it with <paramref name="answer"/> and closes, as Hyprland does; returns the request.</summary>
    private static async Task<string> AnswerAsync( Socket listener, string answer )
    {
        using var client = await AcceptAsync( listener );
        var buffer = new byte[256];
        var read = await client.ReceiveAsync( buffer, SocketFlags.None, TestContext.Current.CancellationToken );
        await client.SendAsync( Encoding.UTF8.GetBytes( answer ), SocketFlags.None, TestContext.Current.CancellationToken );
        client.Shutdown( SocketShutdown.Both );

        return Encoding.ASCII.GetString( buffer, 0, read );
    }

    private static void SetEnvironment( Dictionary<string, string?> environment )
    {
        foreach ( var (name, value) in environment )
        {
            Environment.SetEnvironmentVariable( name, value );
        }
    }

    public void Dispose( )
    {
        SetEnvironment( _previous );
        _hyprctl.Dispose( );
        _runtime.Delete( true );
    }
}
