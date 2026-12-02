using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed class LiveConfigurationTests
{
    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task ARejectedReadCanBeRequestedAgainWithoutChangingTheFile( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-watch-republish-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( ) )
                .Success );

            var original = store.Load( );
            var changed = original.Config with { Drawing = original.Config.Drawing with { FontSize = 48 } };
            Assert.True( store.Save( changed )
                .Success );

            await using var watcher = new ConfigurationWatcher( store );
            var queued = store.Load( );

            // A newer owner publication rejects this queued observation. Its file version is still current.
            var newer = store.Load( ) with { Config = original.Config, Version = original.Version, ReadVersion = original.ReadVersion };
            var live = new LiveConfiguration( store, newer );
            Assert.False( live.TryReload( queued ) );
            Assert.NotEqual( 48, live.Snapshot.Config.Drawing.FontSize );
            watcher.RequestReload( );
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 2 ) );
            var fresh = await watcher.Reloads.ReadAsync( deadline.Token );
            Assert.Equal( queued.Version, fresh.Version );
            Assert.True( live.TryReload( fresh ) );
            Assert.Equal( 48, live.Snapshot.Config.Drawing.FontSize );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void APreWriteWatcherReadCannotRevertTheAcceptedToggle( bool exists )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-config-origin-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            if ( exists )
            {
                Assert.True( store.Save( new AppConfig( ) )
                    .Success );
            }

            var live = new LiveConfiguration( store, store.Load( ) );
            var oldEcho = store.Load( );
            var config = live.Snapshot.Config with { Session = live.Snapshot.Config.Session with { Save = false } };
            var result = live
                .PrepareSave( config )( );

            live.AcceptSave( config, result );
            Assert.False( live.TryReload( oldEcho ), "A pre-write observation cannot undo a durable toggle" );
            Assert.False( live.Snapshot.Config.Session.Save );
            Assert.Equal( result.Version, live.Snapshot.Version );

            // A later genuine deletion must still apply, even when the original revision was 'missing'.
            File.Delete( paths.Config );
            Assert.True( live.TryReload( store.Load( ) ) );
            Assert.True( live.Snapshot.Config.Session.Save );
            var recreated = live
                .PrepareSave( config )( );

            Assert.True( recreated.Success );
            live.AcceptSave( config, recreated );
            Assert.False( live.Snapshot.Config.Session.Save );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task AnExternalReloadDoesNotWaitBehindABlockedOwnerWrite( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-config-blocked-" );
        using var entered = new ManualResetEventSlim( );
        using var release = new ManualResetEventSlim( );
        Task<SettingsWriteResult>? worker = null;
        Task? delayedRelease = null;
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var files = FileOperations.Durable with
            {
                WriteNewFile = ( _, _ ) =>
                {
                    entered.Set( );
                    release.Wait( TimeSpan.FromSeconds( 5 ) );

                    throw new IOException( "Held publication failed" );
                }
            };

            var store = new ConfigurationStore( paths, files: files );
            var live = new LiveConfiguration( store, store.Load( ) );
            worker = Task.Run( live.PrepareSave( live.Snapshot.Config ), TestContext.Current.CancellationToken );
            Assert.True( entered.Wait( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );
            File.WriteAllText( paths.Config, "{\"schemaVersion\":1,\"drawing\":{\"fontSize\":48}}" );
            var external = store.Load( );
            delayedRelease = Task.Run( async ( ) =>
            {
                await Task.Delay( 750, TestContext.Current.CancellationToken );
                release.Set( );
            }, TestContext.Current.CancellationToken );

            var clock = Stopwatch.StartNew( );
            Assert.True( live.TryReload( external ) );
            Assert.True( clock.Elapsed < TimeSpan.FromMilliseconds( 200 ), "Owner reload must not wait for disk publication" );
            Assert.Equal( 48, live.Snapshot.Config.Drawing.FontSize );
            Assert.False( (await worker).Success );
        }
        finally
        {
            release.Set( );
            if ( worker is not null )
            {
                await worker;
            }

            if ( delayedRelease is not null )
            {
                await delayedRelease;
            }

            root.Delete( true );
        }
    }

    [Fact]
    public void AnUnchangedWatcherReadCannotInvalidateAnInFlightOwnerWrite( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-config-echo-" );
        try
        {
            var store = new ConfigurationStore( new( root.FullName, root.FullName, root.FullName, root.FullName ) );
            var live = new LiveConfiguration( store, store.Load( ) );
            var config = live.Snapshot.Config with { Session = live.Snapshot.Config.Session with { Save = false } };
            var write = live.PrepareSave( config );
            Assert.False( live.TryReload( store.Load( ) ), "An unchanged file does not replace the owner's accepted revision" );
            var result = write( );
            Assert.True( result.Success );
            live.AcceptSave( config, result );
            Assert.Equal( result.Version, live.Snapshot.Version );
            Assert.False( live.Snapshot.Config.Session.Save );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void ThreeQueuedOwnerWritesStayOnTheirOwnChainAcrossAnIntermediateAcknowledgement( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-config-chain-" );
        try
        {
            var store = new ConfigurationStore( new( root.FullName, root.FullName, root.FullName, root.FullName ) );
            var live = new LiveConfiguration( store, store.Load( ) );
            var first = live.Snapshot.Config with { Session = live.Snapshot.Config.Session with { Save = false } };
            var firstResult = live
                .PrepareSave( first )( );

            Assert.True( firstResult.Success );
            live.AcceptSave( first, firstResult );
            var firstEcho = store.Load( );
            var second = first with { Session = first.Session with { RestoreOnStart = false } };
            var secondResult = live
                .PrepareSave( second )( );

            Assert.True( secondResult.Success );

            // The second write is durable but its owner acknowledgement is still queued.
            var third = second with { Drawing = second.Drawing with { FontSize = 48 } };
            var thirdResult = live
                .PrepareSave( third )( );

            Assert.True( thirdResult.Success, "A known own intermediate revision must advance to the latest own write" );
            live.AcceptSave( third, thirdResult );
            live.AcceptSave( second, secondResult );
            Assert.False( live.TryReload( firstEcho ) );
            Assert.Equal( thirdResult.Version, live.Snapshot.Version );
            Assert.Equal( third, live.Snapshot.Config );
            var durable = store.Load( ).Config;

            Assert.False( durable.Session.Save );
            Assert.False( durable.Session.RestoreOnStart );
            Assert.Equal( 48, durable.Drawing.FontSize );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void DelayedOwnAcknowledgementsAndWatcherEchoesCannotRewindAnAcceptedExternalRevision( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-config-order-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            var live = new LiveConfiguration( store, store.Load( ) );
            var ownConfig = live.Snapshot.Config with { Session = live.Snapshot.Config.Session with { Save = false } };
            var written = live
                .PrepareSave( ownConfig )( );

            Assert.True( written.Success );
            var delayedEcho = store.Load( );
            var external = new ConfigurationStore( paths );
            Assert.True( external.Save( new AppConfig { Drawing = new( ) { FontSize = 48 } } )
                .Success );

            var accepted = external.Load( );
            Assert.True( live.TryReload( accepted ) );
            live.AcceptSave( ownConfig, written );
            Assert.Equal( accepted.Version, live.Snapshot.Version );
            Assert.Equal( 48, live.Snapshot.Config.Drawing.FontSize );
            Assert.False( live.TryReload( delayedEcho ) );
            Assert.Equal( accepted.Version, live.Snapshot.Version );
            var edit = live.Snapshot.Config with { Session = live.Snapshot.Config.Session with { RestoreOnStart = false } };
            Assert.True( live
                .PrepareSave( edit )( )
                .Success );

            Assert.Equal( 48, store.Load( )
                .Config.Drawing.FontSize );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void LaunchModeStaysRuntimeOnlyWhenToolbarSettingsAreSaved( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-runtime-mode-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            var live = new LiveConfiguration( store, store.Load( ) );
            var runtime = live.ForRuntime( "whiteboard" );
            runtime = runtime with { Session = runtime.Session with { Save = false } };
            var saved = live
                .PrepareSave( runtime, "whiteboard" )( );

            Assert.True( saved.Success );
            live.AcceptSave( live.PersistedConfig( runtime, "whiteboard" ), saved );
            Assert.Null( store.Load( )
                .Config.Boards.Start );

            Assert.Equal( saved.Version, live.Snapshot.Version );
            Assert.False( live.Snapshot.Config.Session.Save );
            Assert.Equal( "whiteboard", live.ForRuntime( "whiteboard" )
                .Boards.Start );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void ConsecutiveOwnerWritesDoNotNeedAWatcherEchoButStillRefuseAnExternalEdit( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-own-writes-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            var live = new LiveConfiguration( store, store.Load( ) );
            var first = live.Snapshot.Config with { Session = live.Snapshot.Config.Session with { Save = false } };
            var second = first with { Session = first.Session with { RestoreOnStart = false } };
            var firstWrite = live.PrepareSave( first );
            var secondWrite = live.PrepareSave( second );
            Assert.True( firstWrite( )
                .Success );

            Assert.True( secondWrite( )
                .Success );

            Assert.False( store.Load( )
                .Config.Session.RestoreOnStart );

            var external = new ConfigurationStore( paths );
            Assert.True( external.Save( new AppConfig { Drawing = new( ) { FontSize = 48 } } )
                .Success );

            Assert.Equal( SettingsError.Conflict, live
                .PrepareSave( second )( )
                .Error );

            Assert.Equal( 48, external.Load( )
                .Config.Drawing.FontSize );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void WholeFileErrorsKeepTheLastGoodSettingsButPerKeyErrorsApplyOtherValidChanges( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-live-config-error-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new AppConfig { Drawing = new( ) { DefaultThickness = 18 } } )
                .Success );

            var live = new LiveConfiguration( store, store.Load( ) );
            File.WriteAllText( paths.Config, "{ broken" );
            var broken = store.Load( );
            Assert.False( live.TryReload( broken ) );
            Assert.Contains( Path.GetFileName( paths.Config ), broken.FileError );
            Assert.Equal( 18, live.Snapshot.Config.Drawing.DefaultThickness );
            File.WriteAllText( paths.Config, "{\"schemaVersion\":1,\"drawing\":{\"defaultThickness\":\"bad\",\"fontSize\":48}}" );
            Assert.True( live.TryReload( store.Load( ) ) );
            Assert.Equal( 48, live.Snapshot.Config.Drawing.FontSize );
            Assert.Equal( new AppConfig( ).Drawing.DefaultThickness, live.Snapshot.Config.Drawing.DefaultThickness );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AWatcherReadCannotAuthorizeWritingOverSettingsTheOwnerHasNotApplied( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-config-publication-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            var live = new LiveConfiguration( store, store.Load( ) );
            var external = new ConfigurationStore( paths );
            Assert.True( external.Save( new AppConfig { Drawing = new( ) { DefaultThickness = 18 } } )
                .Success );

            var watcherRead = store.Load( );
            var toggle = live.Snapshot.Config with { Session = live.Snapshot.Config.Session with { Save = false } };
            var write = live.PrepareSave( toggle );
            Assert.Equal( SettingsError.Conflict, write( )
                .Error );

            Assert.Equal( 18, external.Load( )
                .Config.Drawing.DefaultThickness );

            Assert.True( live.TryReload( watcherRead ) );
            Assert.True( live
                .PrepareSave( watcherRead.Config with { Session = watcherRead.Config.Session with { Save = false } } )( )
                .Success );

            Assert.Equal( 18, store.Load( )
                .Config.Drawing.DefaultThickness );

            Assert.False( store.Load( )
                .Config.Session.Save );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
