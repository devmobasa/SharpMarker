using SharpMarker.TestSupport;
using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Tests;

public sealed class PortalFixtureTests
{
    [Theory( Timeout = 10_000 )]
    [InlineData( 0 )]
    [InlineData( 1 )]
    [InlineData( 3 )]
    public async Task PrivatePortalSendsTheScreenshotResponseAndAcceptsClose( int mode )
    {
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, new FakeBehavior( ( FakeMode ) mode, 0, "file:///tmp/fixture.png" ) );
        using var client = new DBusConnection( bus.Address );
        await client.ConnectAsync( );
        var response = new TaskCompletionSource<(string Path, uint Code, string Uri)>( TaskCreationOptions.RunContinuationsAsynchronously );
        using var watch = await client.WatchSignalAsync<(string Path, uint Code, string Uri)>( "org.freedesktop.portal.Desktop", null,
            "org.freedesktop.portal.Request", "Response", static ( message, _ ) =>
            {
                var reader = message.GetBodyReader( );
                var code = reader.ReadUInt32( );
                var data = reader.ReadDictionaryOfStringToVariantValue( );

                return (message.PathAsString!, code, data["uri"]
                    .GetString( ));
            }, notification =>
            {
                if ( !notification.HasValue )
                {
                    response.TrySetException( notification.Exception ?? new IOException( "Signal failed." ) );
                }
                else
                {
                    response.TrySetResult( notification.Value );
                }
            }, ObserverFlags.None, emitOnCapturedContext: false );

        var handle = await client.CallMethodAsync( Screenshot( client ), static ( message, _ ) => message
            .GetBodyReader( )
            .ReadObjectPathAsString( ) );

        var signal = await response.Task.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken );
        Assert.Equal( handle, signal.Path );
        Assert.Equal( 0u, signal.Code );
        Assert.Equal( "file:///tmp/fixture.png", signal.Uri );
        Assert.True( (await portal.Call).Interactive );
        await client.CallMethodAsync( Close( client, handle ) );
        Assert.Equal( handle, await portal.Closed.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken ) );
    }

    private static MessageBuffer Screenshot( DBusConnection client )
    {
        using var writer = client.GetMessageWriter( );
        writer.WriteMethodCallHeader( "org.freedesktop.portal.Desktop", "/org/freedesktop/portal/desktop", "org.freedesktop.portal.Screenshot", "Screenshot",
            "sa{sv}" );

        writer.WriteString( "" );
        writer.WriteDictionary( new Dictionary<string, VariantValue> { { "handle_token", "fixture" }, { "interactive", true } } );

        return writer.CreateMessage( );
    }

    private static MessageBuffer Close( DBusConnection client, string handle )
    {
        using var writer = client.GetMessageWriter( );
        writer.WriteMethodCallHeader( "org.freedesktop.portal.Desktop", handle, "org.freedesktop.portal.Request", "Close" );

        return writer.CreateMessage( );
    }
}
