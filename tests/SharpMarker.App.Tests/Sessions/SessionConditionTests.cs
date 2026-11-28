using System.Security.Cryptography;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Notices;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Styles;
using SharpMarker.TestSupport;
using static SharpMarker.App.Tests.LastingFailureTests;
using Daemon = SharpMarker.App.Tests.DaemonControlTests.Daemon;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class SessionConditionTests
{
    private const int PrunedUndoLimit = 10;

    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    public void SaveAsRecoveryPublishesOrKeepsTheDrawingWhenBothFoldersAreUnavailable( bool blockDestination, bool retryInFlight )
    {
        var root = Directory.CreateTempSubdirectory( "sm-save-as-recovery-" );
        try
        {
            var originalFolder = Directory.CreateDirectory( Path.Combine( root.FullName, "original" ) ).FullName;
            var originalPath = Path.Combine( originalFolder, "Original.wayscriber" );
            var png = ScenePngBuilder.Padded( 200, 1 );
            var asset = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );
            using ( var store = new SessionStore( originalPath ) )
            {
                var saved = store.Save( ImageSession( asset, png.Length ), 0, new Dictionary<AssetId, byte[]> { [asset] = png } );
                Assert.True( saved.Success );
                saved.Value!.Dispose( );
            }

            using var app = new Daemon( launch: ["--daemon", "--session", originalPath] );
            Show( app );
            app.Run( app.Controller.Execute( CommandNames.NewScene ) );
            DrawStroke( app );
            var expected = app.Controller.State.Session;
            Assert.Single( expected.Histories[expected.Document.ActiveScene].Undo );
            Directory.Move( originalFolder, Path.Combine( root.FullName, "held-original" ) );
            File.WriteAllText( originalFolder, "This owned fixture prevents the original folder from being recreated." );
            app.Dispatch( new SaveSession( app.Controller.PersistenceSnapshot ) );
            app.DrainUntil<SaveCompleted>( result => !result.Result.Success );
            Assert.Contains( "Session save failed", Text( app ), StringComparison.Ordinal );
            var persistence = ( SessionPersistence ) app.Field( "_persistence" )!;
            if ( retryInFlight )
            {
                app.Dispatch( new SaveSession( app.Controller.PersistenceSnapshot ) );
                Assert.True( persistence.Saving );
            }

            var paths = ( AppPaths ) app.Field( "_paths" )!;
            if ( blockDestination )
            {
                if ( Directory.Exists( paths.SessionsDirectory ) )
                {
                    Directory.Delete( paths.SessionsDirectory, true );
                }

                File.WriteAllText( paths.SessionsDirectory, "This owned fixture also blocks the destination folder." );
            }

            app.Run( Click( app, "Save As…" ) );
            app.Run( app.Controller.Handle( new TextCommit( 0, "Recovered", 0, 0 ) ) );
            var confirmed = app.Controller.Handle( new KeyEvent( 0, KeyCode.Enter, "", true, false, Modifiers.None ) );
            var request = Assert.Single( confirmed.Effects.OfType<SessionFileRequest>( ) );
            app.Run( confirmed );
            app.DrainUntil<ServiceCompleted>( result => result.Operation == request.Operation );

            if ( blockDestination )
            {
                Assert.Equal( originalPath, persistence.ActivePath );
                Assert.Same( expected.Document, app.Controller.State.Session.Document );
                Assert.Contains( "Session save failed", Text( app ), StringComparison.Ordinal );
                Assert.Contains( "Save As…", Text( app ), StringComparison.Ordinal );

                return;
            }

            Assert.Equal( Path.Combine( paths.SessionsDirectory, "Recovered.wayscriber" ), persistence.ActivePath );
            Assert.NotEqual( expected.Info.Id, app.Controller.State.Session.Info.Id );
            Assert.Equal( expected.Document.Scenes, app.Controller.State.Session.Document.Scenes );
            Assert.DoesNotContain( "Session save failed", Text( app ), StringComparison.Ordinal );
            using var recovered = new SessionStore( persistence.ActivePath );
            using var loaded = recovered.Load( ).Value!;
            Assert.Equivalent( expected.Document.Scenes, loaded.Session.Document.Scenes );
            foreach ( var (page, history) in expected.Histories )
            {
                Assert.Equal( history.Undo.Length, loaded.Session.Histories[page].Undo.Length );
                Assert.Equal( history.Redo.Length, loaded.Session.Histories[page].Redo.Length );
            }

            var reopened = Scenario.StartCanvas( session: loaded.Session );
            reopened.Command( CommandNames.Undo );
            Assert.Empty( reopened.Scene.Shapes );
            reopened.Command( CommandNames.Redo );
            Assert.Equivalent( expected.Document.Active.Shapes, reopened.Scene.Shapes );
            Assert.Contains( asset, loaded.RetainedAssets.Keys );
            using var bytes = new MemoryStream( );
            loaded.RetainedAssets[asset].CopyTo( bytes, TestContext.Current.CancellationToken );
            Assert.Equal( png, bytes.ToArray( ) );
            Assert.True( File.Exists( originalFolder ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AnUnavailableImageDoesNotBlockRetryingAnotherMissingImage( )
    {
        var firstPng = ScenePngBuilder.Padded( 200, 1 );
        var secondPng = ScenePngBuilder.Padded( 201, 1 );
        var first = new AssetId( Convert.ToHexStringLower( SHA256.HashData( firstPng ) ) );
        var second = new AssetId( Convert.ToHexStringLower( SHA256.HashData( secondPng ) ) );
        var session = ImageSession( first, firstPng.Length );
        var other = ImageSession( second, secondPng.Length );
        var page = session.Document.Active;
        session = session with
        {
            Document = session.Document with
            {
                Scenes = [page with { Shapes = [.. page.Shapes, .. other.Document.Active.Shapes] }],
                Assets = session.Document.Assets.SetItems( other.Document.Assets )
            }
        };
        var images = new Dictionary<AssetId, byte[]> { [first] = firstPng, [second] = secondPng };
        string? folder = null;
        using var app = new Daemon( prepare: ( paths, _ ) =>
        {
            using var store = new SessionStore( paths.DefaultSession );
            using var saved = store.Save( session, 0, images ).Value!;
            folder = Path.Combine( paths.StateDirectory, saved.AssetsDir );
            File.Delete( Path.Combine( folder, first.Sha256Hex ) );
            File.Delete( Path.Combine( folder, second.Sha256Hex ) );
        } );
        Show( app );
        var failed = Click( app, "Retry" );
        var firstRequest = Assert.Single( failed.Effects.OfType<LoadImage>( ) );
        Assert.NotNull( firstRequest.Asset );
        app.Run( failed );
        app.DrainUntil<ServiceCompleted>( result => result.Operation == firstRequest.Operation );

        var available = firstRequest.Asset == first ? second : first;
        File.WriteAllBytes( Path.Combine( folder!, available.Sha256Hex ), images[available] );
        var retry = Click( app, "Retry" );
        var next = Assert.Single( retry.Effects.OfType<LoadImage>( ) );
        Assert.Equal( available, next.Asset );
        app.Run( retry );
        app.DrainUntil<ServiceCompleted>( result => result.Operation == next.Operation );

        var persistence = ( SessionPersistence ) app.Field( "_persistence" )!;
        Assert.Contains( available, persistence.PendingAssets.Keys );
        Assert.Contains( "1 session images missing", Text( app ), StringComparison.Ordinal );
    }

    [Fact]
    public void AWorkerRetiresMissingImagesAfterTheirLastUndoReferenceIsPruned( )
    {
        var png = ScenePngBuilder.Padded( 200, 1 );
        var asset = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );
        using var app = new Daemon( prepare: ( paths, store ) =>
        {
            var config = store.Load( ).Config;
            Assert.True( store.Save( config with { Drawing = config.Drawing with { UndoLimit = PrunedUndoLimit } } ).Success );
            using var sessions = new SessionStore( paths.DefaultSession );
            using var saved = sessions.Save( ImageSession( asset, png.Length ), 0, new Dictionary<AssetId, byte[]> { [asset] = png } ).Value!;
            File.Delete( Path.Combine( paths.StateDirectory, saved.AssetsDir, asset.Sha256Hex ) );
        } );
        Show( app );
        app.Run( app.Controller.Execute( CommandNames.ClearCanvas ) );
        Assert.Contains( "session images missing", Text( app ), StringComparison.Ordinal );
        for ( var index = 0; index < PrunedUndoLimit; index++ )
        {
            DrawStroke( app );
        }

        var current = app.Controller.State.Session;
        Assert.Equal( PrunedUndoLimit, current.Histories[current.Document.ActiveScene].Undo.Length );
        app.Sessions.Observe( );
        app.DrainUntil<PendingAssetsChecked>( result =>
        {
            // The owner loop observes again after each receipt, including one superseded by the edit above.
            app.Sessions.Observe( );

            return ReferenceEquals( result.Observed.Document, current.Document );
        } );

        Assert.DoesNotContain( "session images missing", Text( app ), StringComparison.Ordinal );
    }

    private static void DrawStroke( Daemon app )
    {
        app.Run( app.Controller.Handle( new PointerButton( 0, new( 300, 300 ), MouseButton.Left, true, Modifiers.None ) ) );
        app.Run( app.Controller.Handle( new PointerMoved( 0, new( 350, 350 ), PointerButtons.Left, Modifiers.None ) ) );
        app.Run( app.Controller.Handle( new PointerButton( 0, new( 350, 350 ), MouseButton.Left, false, Modifiers.None ) ) );
    }

    [Fact]
    public void RestoringAnOverfullPageOffersItsLimitFieldAndAReloadCanResolveIt( )
    {
        var drawn = Scenario.StartCanvas( );
        for ( var index = 0; index < 3; index++ )
        {
            drawn
                .Press( 300, 100 + index * 30 )
                .Move( 350, 120 + index * 30 )
                .Release( );
        }

        using var app = new Daemon( launch: ["--active"], saved: drawn.Session, prepare: ( _, store ) =>
        {
            var config = store.Load( ).Config;
            Assert.True( store.Save( config with { Session = config.Session with { MaxShapesPerPage = 1 } } ).Success );
        } );
        Show( app );

        Assert.Contains( "This page has 3 shapes, above the limit of 1", Text( app ), StringComparison.Ordinal );
        Assert.Contains( "1 of 2", Text( app ), StringComparison.Ordinal );
        var result = Click( app, "Settings" );
        var launch = Assert.Single( result.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( "session.maxShapesPerPage", launch.Field?.ToString( ) );
        var store = ( ConfigurationStore ) app.Field( "_configStore" )!;
        var current = store.Load( ).Config;
        Assert.True( store.Save( current with { Session = current.Session with { MaxShapesPerPage = 3 } } ).Success );
        app.Handle( new ConfigChanged( store.Load( ) ) );

        Assert.DoesNotContain( "above the limit", Text( app ), StringComparison.Ordinal );
    }

    [Fact]
    public void TheStorageWarningOpensSessionsAndALaterSmallSaveRemovesIt( )
    {
        string? imagePath = null;
        using var app = new Daemon( prepare: ( paths, _ ) =>
        {
            using var store = new SessionStore( paths.DefaultSession );
            using var saved = store.Save( Session.Create( ), 0 ).Value!;
            imagePath = Path.Combine( paths.StateDirectory, saved.AssetsDir, new string( 'a', 64 ) );
            using var image = File.Create( imagePath );
            image.SetLength( 512L * 1024 * 1024 );
        } );
        Show( app );

        Assert.Contains( "512 MiB", Text( app ), StringComparison.Ordinal );
        Assert.False( app.Controller.NoticeToastShown );
        app.Run( Click( app, "Open sessions" ) );
        Assert.Contains( app.Controller.State.Surfaces.Items, surface => surface.Id.Value == "sessions" );
        File.Delete( imagePath! );
        app.SaveSessionAndWait( );

        Assert.DoesNotContain( "512 MiB", Text( app ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RetryActuallyInstallsTheRestoredFileAndWithdrawsTheMissingImageCard( bool historical )
    {
        var png = ScenePngBuilder.Padded( 200, 1 );
        var asset = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );
        var session = ImageSession( asset, png.Length );
        if ( historical )
        {
            var deleted = session.Document.Active;
            var current = Scene.Create( "Current" );
            var document = session.Document with
            {
                Scenes = [current],
                DeletedScenes = [new( deleted, 0, DateTimeOffset.UnixEpoch )]
            };
            var histories = session.Histories.Add( current.Id, new( [], [] ) );
            session = session with { Document = document.Activate( current.Id ), Histories = histories };
        }

        string? imagePath = null;
        using var app = new Daemon( prepare: ( paths, _ ) =>
        {
            using var store = new SessionStore( paths.DefaultSession );
            var result = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [asset] = png } );
            Assert.Null( result.Error );
            using var saved = result.Value!;
            imagePath = Path.Combine( paths.StateDirectory, saved.AssetsDir, asset.Sha256Hex );
            File.Delete( imagePath );
        } );
        Show( app );

        Assert.Contains( "1 session images missing", Text( app ), StringComparison.Ordinal );
        Assert.False( app.Controller.NoticeToastShown );
        File.WriteAllBytes( imagePath!, png );
        var shown = app.Controller.State.Session.Document;
        var retry = Click( app, "Retry" );
        var request = Assert.Single( retry.Effects.OfType<LoadImage>( ) );
        app.Run( retry );
        var persistence = ( SessionPersistence ) app.Field( "_persistence" )!;
        app.DrainUntil<ServiceCompleted>( result => result.Operation == request.Operation );

        Assert.True( persistence.PendingAssets.ContainsKey( asset ) );
        Assert.Same( shown, app.Controller.State.Session.Document );
        Assert.DoesNotContain( "session images missing", Text( app ), StringComparison.Ordinal );
    }

    [Fact]
    public void OnlyASuccessfulWriteOfTheFailedKindRetiresItsCondition( )
    {
        using var app = new Daemon( );
        Show( app );
        app.Handle( new SettingWritten( SettingsWriteKind.ToolbarPreferences, new( SettingsError.Io ), Failure: SettingsButton.Settings ) );
        Assert.Contains( "could not be saved", Text( app ), StringComparison.Ordinal );
        app.Handle( new SettingWritten( SettingsWriteKind.TourProgress, new( null ) ) );
        Assert.Contains( "could not be saved", Text( app ), StringComparison.Ordinal );
        app.Handle( new SettingWritten( SettingsWriteKind.ToolbarPreferences, new( null ) ) );

        Assert.DoesNotContain( "could not be saved", Text( app ), StringComparison.Ordinal );
    }

    [Fact]
    public void AnOlderSaveCompletionCannotClearANewerUnreadableStyleObservation( )
    {
        using var app = new Daemon( );
        Show( app );
        var styles = app.Controller.State.StyleLibrary;
        app.Dispatch( new SaveStyleLibrary( styles.Presets, styles.Palettes, styles.PresetSlots ) );
        ShutdownWait.For( app.Settings.Work, TimeSpan.FromSeconds( 10 ) );
        var paths = ( AppPaths ) app.Field( "_paths" )!;
        File.WriteAllText( paths.Styles, "{broken" );
        app.Handle( new StyleLibraryChanged( new StyleLibraryStore( paths.Styles ).Load( ) ) );
        app.DrainUntil<SettingWritten>( result => result is { Kind: SettingsWriteKind.StyleLibrary, Result.Success: true } );

        Assert.Contains( "Style library not applied", Text( app ), StringComparison.Ordinal );
    }

    private static Session ImageSession( AssetId asset, int bytes )
    {
        var session = Session.Create( );
        ImageShape image = new( )
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = session.Tools.StyleFor( Tool.Image ),
            Asset = asset,
            Size = new( 10, 10 )
        };
        var scene = session.Document.Active with { Shapes = [image] };
        var document = session.Document with
        {
            Scenes = [scene],
            Assets = session.Document.Assets.Add( asset, new( asset, "image/png", 1, 1, bytes ) )
        };

        return session with { Document = document };
    }

}
