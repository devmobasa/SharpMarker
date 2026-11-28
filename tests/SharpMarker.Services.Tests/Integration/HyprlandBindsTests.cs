using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Text;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Tests;

/// <summary>Reading Hyprland's binds from a stand-in request socket: the request, the answer, a silent compositor and a missing socket.</summary>
[SupportedOSPlatform( "linux" )]
public sealed class HyprlandBindsTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds( 10 );

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-hyprland-binds-" );

    private string SocketPath => Path.Combine( _root.FullName, ".socket.sock" );

    [Fact]
    public async Task ReadingAsksForBindsAsJsonAndReadsTheWholeAnswer( )
    {
        using var listener = Listen( );
        var compositor = AnswerAsync( listener, HyprlandBindsFixture.Json );

        var reading = await HyprlandBinds.ReadAsync( SocketPath, Patience, TestContext.Current.CancellationToken );

        Assert.Equal( "j/binds", await compositor );
        Assert.Equal( HyprlandBindsStatus.Read, reading.Status );
        Assert.Equal( 17, reading.Binds.Length );
        Assert.Null( reading.Problem );
    }

    [Fact]
    public async Task ASilentCompositorMakesTheReadingUnavailableAfterTheTimeout( )
    {
        using var listener = Listen( );
        var pending = HyprlandBinds.ReadAsync( SocketPath, TimeSpan.FromMilliseconds( 200 ), TestContext.Current.CancellationToken );
        using var accepted = await ConnectedAsync( listener, pending );

        var reading = await accepted.Reading;

        Assert.Equal( HyprlandBindsStatus.Unavailable, reading.Status );
        Assert.Empty( reading.Binds );
        Assert.Contains( "in time", reading.Problem, StringComparison.Ordinal );
    }

    [Fact]
    public async Task AMissingSocketMakesTheReadingUnavailable( )
    {
        var reading = await HyprlandBinds.ReadAsync( SocketPath, Patience, TestContext.Current.CancellationToken );

        Assert.Equal( HyprlandBindsStatus.Unavailable, reading.Status );
        Assert.False( string.IsNullOrEmpty( reading.Problem ) );
    }

    [Theory]
    [InlineData( "{}" )]
    [InlineData( "null" )]
    [InlineData( "unknown request" )]
    public void AnythingButAListOfBindsIsUnavailable( string answer )
    {
        var reading = HyprlandBinds.Parse( answer );

        Assert.Equal( HyprlandBindsStatus.Unavailable, reading.Status );
        Assert.False( string.IsNullOrEmpty( reading.Problem ) );
    }

    [Fact]
    public void AUniversalSubmapFlagReadsAsABooleanOrAString( )
    {
        var reading = HyprlandBinds.Parse( """[{"submap":"resize","submap_universal":true,"key":"A"},{"submap_universal":"true"},{"key":"B"}]""" );

        Assert.Equal( [true, true, false], reading.Binds.Select( bind => bind.Universal ) );
        Assert.Equal( "", reading.Binds[1].Key );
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
        using var client = await listener.AcceptAsync( TestContext.Current.CancellationToken );
        var buffer = new byte[256];
        var read = await client.ReceiveAsync( buffer, SocketFlags.None, TestContext.Current.CancellationToken );
        await client.SendAsync( Encoding.UTF8.GetBytes( answer ), SocketFlags.None, TestContext.Current.CancellationToken );
        client.Shutdown( SocketShutdown.Both );

        return Encoding.ASCII.GetString( buffer, 0, read );
    }

    private static async Task<Accepted> ConnectedAsync( Socket listener, Task<HyprlandBindsReading> reading )
    {
        var client = await listener.AcceptAsync( TestContext.Current.CancellationToken );

        return new Accepted( client, reading );
    }

    /// <summary>A connection the stand-in compositor accepted and never answers, kept open until the reading gives up.</summary>
    private sealed record Accepted( Socket Client, Task<HyprlandBindsReading> Reading ) : IDisposable
    {
        public void Dispose( ) => Client.Dispose( );
    }

    public void Dispose( ) => _root.Delete( true );
}
