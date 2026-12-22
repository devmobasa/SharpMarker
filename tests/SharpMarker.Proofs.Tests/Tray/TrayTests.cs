using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Proofs.Tray;
using SharpMarker.Services.Tray;
using SharpMarker.TestSupport;
using Tmds.DBus.Protocol;

namespace SharpMarker.Proofs.Tests;

public sealed class TrayTests
{
    [Fact]
    public async Task MenuOpeningRequestsARefreshEvenWhenNoActionWasClicked( )
    {
        using var bus = PrivateBus.Start( );
        using var host = new TrayHost( bus.Address );
        await host.Start( );
        var opened = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var actions = new ConcurrentQueue<TrayAction>( );
        using var tray = new StatusNotifierTray( bus.Address, Snapshot( ), actions.Enqueue, NullLogger.Instance,
            menuOpened: ( ) => opened.TrySetResult( ) );
        await host.Registered( );

        await host.OpenMenu( );
        await opened.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Empty( actions );
    }

    [Fact]
    public async Task LateWatcherAndRestartRegisterTheSameItemAndDisposeRemovesIt( )
    {
        using var bus = PrivateBus.Start( );
        var actions = new ConcurrentQueue<TrayAction>( );
        var logger = new RecordingLogger( );
        using var tray = new StatusNotifierTray( bus.Address, Snapshot( ), actions.Enqueue, logger );
        await WaitFor( ( ) => logger.Entries.Any( entry => entry.Message.Contains( "waiting for StatusNotifierWatcher", StringComparison.Ordinal ) ) );
        Assert.False( tray.Completion.IsCompleted );
        using var first = new TrayHost( bus.Address );
        await first.Start( );
        var item = await first.Registered( );
        Assert.StartsWith( ":", item, StringComparison.Ordinal );
        await first.Activate( );
        Assert.Equal( "toggle", Assert.Single( actions )
            .Command );

        first.Dispose( );

        using var second = new TrayHost( bus.Address );
        await second.Start( );
        Assert.Equal( item, await second.Registered( ) );
        Assert.Single( logger.Entries );
        Assert.Equal( "wayscriber", (await second.Properties( ))["Id"]
            .GetString( ) );

        await second.Restart( );
        Assert.Equal( item, await second.Registered( ) );
        tray.Dispose( );
        await tray.Completion.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        await Assert.ThrowsAsync<DBusErrorReplyException>( second.Properties );
    }

    /// <summary>Without a tray host the bus is asked once for it, however long that lasts; the host that comes later gets the item.</summary>
    [Fact]
    public async Task WithoutAHostTheBusIsAskedOnlyOnce( )
    {
        using var bus = PrivateBus.Start( );
        var questions = new ConcurrentQueue<string>( );
        using var monitor = new DBusConnection( bus.Address );
        await monitor.ConnectAsync( );
        await monitor.BecomeMonitorAsync( ( error, message ) =>
        {
            // The end of the connection arrives as an error without a message.
            if ( error is null )
            {
                NoteOwnerQuestion( message, questions );
            }
        } );
        var logger = new RecordingLogger( );
        using var tray = new StatusNotifierTray( bus.Address, Snapshot( ), _ => { }, logger );
        await WaitFor( ( ) => logger.Entries.Count > 0 && !questions.IsEmpty );

        // Longer than the two seconds after which a host that is not ready yet is tried again.
        await Task.Delay( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken );
        var asked = questions.Count;
        using var host = new TrayHost( bus.Address );
        await host.Start( );
        await host.Registered( );

        Assert.Equal( 1, asked );
    }

    private static void NoteOwnerQuestion( DisposableMessage received, ConcurrentQueue<string> questions )
    {
        using ( received )
        {
            if ( received.Message is { MemberAsString: "GetNameOwner" } message )
            {
                questions.Enqueue( message.GetBodyReader( ).ReadString( ) );
            }
        }
    }

    [Fact]
    public async Task LayoutPropertiesIconsEventsAndSignalsFollowOwnerPublications( )
    {
        using var bus = PrivateBus.Start( );
        using var host = new TrayHost( bus.Address );
        await host.Start( );
        var actions = new ConcurrentQueue<TrayAction>( );
        using var tray = new StatusNotifierTray( bus.Address, Snapshot( ), actions.Enqueue, NullLogger.Instance );
        await host.Registered( );
        var properties = await host.Properties( );
        Assert.Equal( "/MenuBar", properties["Menu"]
            .GetObjectPathAsString( ) );

        Assert.Equal( "Active", properties["Status"]
            .GetString( ) );

        Assert.False( properties["ItemIsMenu"]
            .GetBool( ) );

        Assert.Equal( "Hidden · Transparent · Page 1/1", properties["ToolTip"]
            .GetItem( 3 )
            .GetString( ) );

        var icons = properties["IconPixmap"];
        Assert.Equal( 2, icons.Count );
        foreach ( var index in new[] { 0, 1 } )
        {
            var icon = icons.GetItem( index );
            var size = index == 0 ? 32 : 64;
            Assert.Equal( size, icon
                .GetItem( 0 )
                .GetInt32( ) );

            Assert.Equal( size, icon
                .GetItem( 1 )
                .GetInt32( ) );

            Assert.Equal( size * size * 4, icon
                .GetItem( 2 )
                .GetArray<byte>( )
                .Length );

            Assert.Contains( ( byte ) 255, icon
                .GetItem( 2 )
                .GetArray<byte>( ) );
        }

        var layout = await host.Layout( );
        Assert.Equal( new[] { 0, 1, 2, 4, 100 }, layout.Root.All.Select( node => node.Id ) );
        Assert.Equal( 1, layout
            .Root.All.Single( node => node.Id == 100 )
            .Properties["toggle-state"]
            .GetInt32( ) );

        Assert.Equal( "radio", layout
            .Root.All.Single( node => node.Id == 100 )
            .Properties["toggle-type"]
            .GetString( ) );

        Assert.Empty( (await host.Layout( depth: 0 )).Root.Children );
        Assert.Equal( new[] { "label" }, (await host.Layout( properties: ["label"] )).Root.Properties.Keys );
        await Assert.ThrowsAsync<DBusErrorReplyException>( ( ) => host.Layout( 999 ) );
        await host.Click( 2 );
        await host.Click( 999 );
        await host.Click( 1, "hovered" );
        Assert.Empty( actions );
        await host.Click( 100 );
        Assert.Equal( "board-a", Assert.Single( actions )
            .Value );

        actions.Clear( );

        var signals = new ConcurrentQueue<string>( );
        using var iconWatch = await host.Connection.WatchSignalAsync<string>( host.Item, "/StatusNotifierItem", "org.kde.StatusNotifierItem", "NewIcon",
            static ( _, _ ) => "icon", notification =>
            {
                if ( notification.HasValue )
                {
                    signals.Enqueue( notification.Value );
                }
            }, ObserverFlags.None, emitOnCapturedContext: false );

        tray.Publish( Snapshot( ) with { State = TrayIconState.Frozen, Description = "Frozen · Board · Page 2/3" } );
        var after = await host.Properties( );
        Assert.Equal( "Frozen · Board · Page 2/3", after["ToolTip"]
            .GetItem( 3 )
            .GetString( ) );

        Assert.NotEqual( icons
            .GetItem( 0 )
            .GetItem( 2 )
            .GetArray<byte>( ), after["IconPixmap"]
            .GetItem( 0 )
            .GetItem( 2 )
            .GetArray<byte>( ) );

        Assert.True( (await host.Layout( )).Revision > layout.Revision );
        Assert.Equal( "icon", Assert.Single( signals ) );
        tray.Publish( Snapshot( ) with { Items = [] } );
        await host.Click( 100 );
        Assert.Empty( actions );
    }

    [Theory]
    [InlineData( null )]
    [InlineData( "unix:path=/nonexistent-wayscriber-proof-bus" )]
    [InlineData( "invalid-bus-address" )]
    public async Task MissingBusLeavesTheDaemonRunningAndCanBeDisposed( string? address )
    {
        var logger = new RecordingLogger( );
        using var tray = new StatusNotifierTray( address, Snapshot( ), _ => throw new InvalidOperationException( ), logger );
        await tray.Completion.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        Assert.Single( logger.Entries );
    }

    [Fact]
    public async Task MenuProtocolSupportsGroupsIntrospectionAndRejectsUnknownRequests( )
    {
        using var bus = PrivateBus.Start( );
        using var host = new TrayHost( bus.Address );
        await host.Start( );
        var actions = new ConcurrentQueue<TrayAction>( );
        using var tray = new StatusNotifierTray( bus.Address, Snapshot( ), actions.Enqueue, NullLogger.Instance );
        await host.Registered( );
        foreach ( var path in new[] { "/StatusNotifierItem", "/MenuBar" } )
        {
            var xml = await host.Connection.CallMethodAsync( host.Call( path, "org.freedesktop.DBus.Introspectable", "Introspect" ), static ( message, _ ) =>
                message
                    .GetBodyReader( )
                    .ReadString( ) );

            Assert.Equal( "node", System.Xml.Linq.XDocument.Parse( xml )
                .Root!.Name.LocalName );

            await host.Connection.CallMethodAsync( host.Call( path, "org.freedesktop.DBus.Peer", "Ping" ) );
            await Assert.ThrowsAsync<DBusErrorReplyException>( ( ) => host.Connection.CallMethodAsync(
                host.Call( path, "cs.wayscriber.Unknown", "GetLayout" ) ) );

            await Assert.ThrowsAsync<DBusErrorReplyException>( ( ) => host.Connection.CallMethodAsync(
                host.Call( path, "org.freedesktop.DBus.Properties", "GetAll", "s", "unknown" ) ) );
        }

        var groups = await host.Connection.CallMethodAsync( GroupCall( host ), static ( message, _ ) => ReadGroup( message ) );
        Assert.Equal( new[] { 1, 100 }, groups.Select( group => group.Id ) );
        Assert.All( groups, group => Assert.Single( group.Properties ) );
        Assert.Equal( "Board__A", groups[1]
            .Properties["label"]
            .GetString( ) );

        var missing = await host.Connection.CallMethodAsync( EventsCall( host ), static ( message, _ ) => message
            .GetBodyReader( )
            .ReadArrayOfInt32( ) );

        Assert.Equal( new[] { 999 }, missing );
        Assert.Equal( "toggle", Assert.Single( actions )
            .Command );
    }

    [Fact]
    public async Task ConcurrentMenuUpdatesReturnTheRevisionOfTheReturnedLayout( )
    {
        using var bus = PrivateBus.Start( );
        using var host = new TrayHost( bus.Address );
        await host.Start( );

        static TraySnapshot Version( int number ) => new( TrayIconState.Shown, "Version " + number,
            [new( 1, number.ToString( System.Globalization.CultureInfo.InvariantCulture ) )] );

        using var tray = new StatusNotifierTray( bus.Address, Version( 0 ), _ => { }, NullLogger.Instance );

        await host.Registered( );
        var initialRevision = (await host.Layout( 1, 0 )).Revision;
        var publishing = Task.Run( async ( ) =>
        {
            for ( var number = 1; number <= 2000; number++ )
            {
                tray.Publish( Version( number ) );
                await Task.Yield( );
            }
        }, TestContext.Current.CancellationToken );

        for ( var request = 0; request < 200; request++ )
        {
            var layout = await host.Layout( 1, 0 );
            Assert.Equal( uint.Parse( layout.Root.Label, System.Globalization.CultureInfo.InvariantCulture ) + initialRevision, layout.Revision );
        }

        await publishing;
    }

    [Fact]
    public async Task BusDisconnectStopsOnlyTheTrayAndLatePublicationsRemainSafe( )
    {
        PrivateBus? bus = PrivateBus.Start( );
        try
        {
            using var host = new TrayHost( bus.Address );
            await host.Start( );
            var logger = new RecordingLogger( );
            using var tray = new StatusNotifierTray( bus.Address, Snapshot( ), _ => { }, logger );

            await host.Registered( );
            bus.Dispose( );
            bus = null;
            await tray.Completion.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
            tray.Publish( Snapshot( ) with { State = TrayIconState.Shown } );
            Assert.Single( logger.Warnings );
        }
        finally
        {
            bus?.Dispose( );
        }
    }

    private static MessageBuffer GroupCall( TrayHost host )
    {
        using var writer = host.Connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( host.Item, "/MenuBar", "com.canonical.dbusmenu", "GetGroupProperties", "aias" );
        writer.WriteArray( new[] { 1, 100, 999 } );
        writer.WriteArray( new[] { "label" } );

        return writer.CreateMessage( );
    }

    private static List<(int Id, Dictionary<string, VariantValue> Properties)> ReadGroup( Message message )
    {
        var reader = message.GetBodyReader( );
        var array = reader.ReadArrayStart( DBusType.Struct );
        var groups = new List<(int, Dictionary<string, VariantValue>)>( );
        while ( reader.HasNext( array ) )
        {
            reader.AlignStruct( );
            groups.Add( (reader.ReadInt32( ), reader.ReadDictionaryOfStringToVariantValue( )) );
        }

        return groups;
    }

    private static MessageBuffer EventsCall( TrayHost host )
    {
        using var writer = host.Connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( host.Item, "/MenuBar", "com.canonical.dbusmenu", "EventGroup", "a(isvu)" );
        var array = writer.WriteArrayStart( DBusType.Struct );
        foreach ( var id in new[] { 1, 2, 999 } )
        {
            writer.WriteStructureStart( );
            writer.WriteInt32( id );
            writer.WriteString( "clicked" );
            writer.WriteVariantInt32( 0 );
            writer.WriteUInt32( 0 );
        }

        writer.WriteArrayEnd( array );

        return writer.CreateMessage( );
    }

    private static TraySnapshot Snapshot( ) => new( TrayIconState.Hidden, "Hidden · Transparent · Page 1/1", [
        new( 1, "Show overlay", new( "toggle" ) ),
        new( 2, "Passthrough", new( "toggle_passthrough" ), Enabled: false ),
        new( 4, "Boards", Children: [new( 100, "Board_A", new( "switch_board", "board-a" ), Checked: true, Radio: true )] )
    ] );

    private static async Task WaitFor( Func<bool> ready )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        timeout.CancelAfter( TimeSpan.FromSeconds( 10 ) );
        while ( !ready( ) )
        {
            await Task.Delay( 20, timeout.Token );
        }
    }
}
