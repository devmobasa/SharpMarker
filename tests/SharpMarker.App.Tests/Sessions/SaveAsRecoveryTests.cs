using System.Security.Cryptography;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;
using static SharpMarker.App.Tests.LastingFailureTests;
using Daemon = SharpMarker.App.Tests.DaemonControlTests.Daemon;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class SaveAsRecoveryTests
{
    private const string RecoveryName = "Recovered";

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void KnownMissingImagesDoNotBlockRecoveryOfTheDrawingAndItsOtherPixels( bool historyOnly )
    {
        var root = Directory.CreateTempSubdirectory( "sm-recover-missing-" );
        try
        {
            var drawing = Drawing( );
            var originalFolder = Directory.CreateDirectory( Path.Combine( root.FullName, "original" ) ).FullName;
            var originalPath = Path.Combine( originalFolder, "Original.wayscriber" );
            SaveWithMissingImage( originalPath, drawing );

            using var app = new Daemon( launch: ["--daemon", "--session", originalPath], prepare: ( _, store ) =>
            {
                var config = store.Load( ).Config;
                Assert.True( store.Save( config with { Overlay = config.Overlay with { DecisionLater = DecisionLater.UntilChanged } } ).Success );
            } );

            Show( app );
            Assert.Equal( drawing.Missing.Id, Assert.Single( app.Controller.MissingImages ) );
            app.Run( Click( app, "Later" ) );
            Assert.DoesNotContain( "session images missing", Text( app ), StringComparison.Ordinal );

            var expected = PrepareEdits( app, drawing, historyOnly );
            FailOriginalSave( app, originalFolder, root.FullName );
            RecoverFromCard( app );

            AssertRecovered( app, drawing, expected, historyOnly );
            Assert.True( File.Exists( originalFolder ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AnUnavailableImageNotKnownMissingRefusesRecoveryWithoutPublishingOrWritingTheOriginal( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-recover-unknown-image-" );
        try
        {
            var drawing = Drawing( );
            var originalFolder = Path.Combine( root.FullName, "blocked-original" );
            const string sentinel = "Owned original folder blocker";
            File.WriteAllText( originalFolder, sentinel );
            var original = Path.Combine( originalFolder, "Original.wayscriber" );
            using var snapshot = new StoredSession( drawing.Session, 0, "original-assets", DateTimeOffset.UnixEpoch );
            var request = new SessionFileRequest( new( 1 ), SessionFileAction.SaveAs, RecoveryName, drawing.Session ) { SaveOriginal = false };
            var catalogue = new SessionCatalogue( Path.Combine( root.FullName, "catalogue.json" ) );
            var available = new Dictionary<AssetId, byte[]> { [drawing.Retained.Id] = drawing.Retained.Bytes };
            var input = new SessionFileInput( request, original, snapshot, available, root.FullName, catalogue );

            using var delivery = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.Equal( SaveError.MissingAsset, delivery.Result.SaveError );
            Assert.Null( delivery.Result.Active );
            Assert.False( File.Exists( Path.Combine( root.FullName, "Recovered.wayscriber" ) ) );
            Assert.Equal( sentinel, File.ReadAllText( originalFolder ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static Session PrepareEdits( Daemon app, RecoveryDrawing drawing, bool historyOnly )
    {
        if ( historyOnly )
        {
            app.Run( app.Controller.Execute( CommandNames.EnterSelectMode ) );
            app.Run( app.Controller.Execute( CommandNames.SelectAllObjects ) );
            Assert.Equal( drawing.Shape, Assert.Single( app.Controller.State.Selection ) );
            app.Run( app.Controller.Execute( CommandNames.DeleteSelected ) );
            Assert.DoesNotContain( app.Controller.State.Scene.Shapes, shape => shape is ImageShape image && image.Asset == drawing.Missing.Id );
            Assert.Single( app.Controller.State.Session.Histories[drawing.Session.Document.ActiveScene].Undo );
            app.Run( app.Controller.Execute( CommandNames.EnterPenMode ) );
        }

        var started = app.Controller.Execute( CommandNames.ImportImageScene );
        var import = Assert.Single( started.Effects.OfType<OpenFileDialog>( ) );
        app.Handle( new ServiceCompleted( import.Operation,
            OperationCompletion.Of( new ImportedImage( drawing.Pending.Info, drawing.Pending.Bytes, "Pending pixels" ) ) ) );

        var persistence = ( SessionPersistence ) app.Field( "_persistence" )!;
        Assert.Contains( drawing.Pending.Id, persistence.PendingAssets.Keys );

        app.Run( app.Controller.Handle( new PointerButton( 0, new( 300, 300 ), MouseButton.Left, true, Modifiers.None ) ) );
        app.Run( app.Controller.Handle( new PointerMoved( 0, new( 350, 350 ), PointerButtons.Left, Modifiers.None ) ) );
        app.Run( app.Controller.Handle( new PointerButton( 0, new( 350, 350 ), MouseButton.Left, false, Modifiers.None ) ) );

        return app.Controller.State.Session;
    }

    private static void FailOriginalSave( Daemon app, string originalFolder, string root )
    {
        Directory.Move( originalFolder, Path.Combine( root, "held-original" ) );
        File.WriteAllText( originalFolder, "Owned blocker prevents recreating the original folder." );
        app.Dispatch( new SaveSession( app.Controller.PersistenceSnapshot ) );
        app.DrainUntil<SaveCompleted>( result => !result.Result.Success );

        Assert.Contains( "Session save failed", Text( app ), StringComparison.Ordinal );
    }

    private static void RecoverFromCard( Daemon app )
    {
        app.Run( Click( app, "Save As…" ) );
        app.Run( app.Controller.Handle( new TextCommit( 0, RecoveryName, 0, 0 ) ) );
        var confirmed = app.Controller.Handle( new KeyEvent( 0, KeyCode.Enter, "", true, false, Modifiers.None ) );
        var request = Assert.Single( confirmed.Effects.OfType<SessionFileRequest>( ) );
        app.Run( confirmed );
        app.DrainUntil<ServiceCompleted>( result => result.Operation == request.Operation );
    }

    private static void AssertRecovered( Daemon app, RecoveryDrawing drawing, Session expected, bool historyOnly )
    {
        var paths = ( AppPaths ) app.Field( "_paths" )!;
        var persistence = ( SessionPersistence ) app.Field( "_persistence" )!;
        Assert.Equal( Path.Combine( paths.SessionsDirectory, "Recovered.wayscriber" ), persistence.ActivePath );
        Assert.NotEqual( expected.Info.Id, app.Controller.State.Session.Info.Id );
        Assert.Equal( expected.Document.Scenes, app.Controller.State.Session.Document.Scenes );
        Assert.DoesNotContain( "Session save failed", Text( app ), StringComparison.Ordinal );
        Assert.Equal( drawing.Missing.Id, Assert.Single( app.Controller.MissingImages ) );
        Assert.Contains( "1 session images missing", Text( app ), StringComparison.Ordinal );

        using var recovered = new SessionStore( persistence.ActivePath );
        var opened = recovered.Load( allowMissingImages: true );
        Assert.True( opened.Success );
        using var loaded = opened.Value!;
        Assert.Equivalent( expected.Document.Scenes, loaded.Session.Document.Scenes );
        Assert.Equal( drawing.Missing.Id, Assert.Single( loaded.MissingAssets ) );
        AssertPixels( loaded, drawing.Retained );
        AssertPixels( loaded, drawing.Pending );
        AssertHistory( loaded.Session, expected );
        if ( historyOnly )
        {
            AssertHistoricalImage( loaded.Session, drawing );
        }

        var retry = Click( app, "Retry" );
        var image = Assert.Single( retry.Effects.OfType<LoadImage>( ) );
        Assert.Equal( drawing.Missing.Id, image.Asset );
        Assert.Equal( historyOnly, image.AnySessionReference );
        app.Run( retry );
        app.DrainUntil<ServiceCompleted>( result => result.Operation == image.Operation );
        Assert.Equal( drawing.Missing.Id, Assert.Single( app.Controller.MissingImages ) );
        Assert.Contains( "Retry", Text( app ), StringComparison.Ordinal );
    }

    private static void AssertHistory( Session loaded, Session expected )
    {
        foreach ( var (page, history) in expected.Histories )
        {
            Assert.Equal( history.Undo.Length, loaded.Histories[page].Undo.Length );
            Assert.Equal( history.Redo.Length, loaded.Histories[page].Redo.Length );
        }

        var reopened = Scenario.StartCanvas( session: loaded );
        Assert.Single( reopened.Scene.Shapes );
        reopened.Command( CommandNames.Undo );
        Assert.Empty( reopened.Scene.Shapes );
        reopened.Command( CommandNames.Redo );
        Assert.Equivalent( expected.Document.Active.Shapes, reopened.Scene.Shapes );
    }

    private static void AssertHistoricalImage( Session loaded, RecoveryDrawing drawing )
    {
        var active = loaded with { Document = loaded.Document.Activate( drawing.Session.Document.ActiveScene ) };
        var reopened = Scenario.StartCanvas( session: active );
        Assert.Empty( reopened.Scene.Shapes );
        reopened.Command( CommandNames.Undo );
        Assert.Contains( reopened.Scene.Shapes, shape => shape is ImageShape image && image.Asset == drawing.Missing.Id );
        reopened.Command( CommandNames.Redo );
        Assert.Empty( reopened.Scene.Shapes );
    }

    private static void AssertPixels( StoredSession loaded, Picture picture )
    {
        Assert.Contains( picture.Id, loaded.RetainedAssets.Keys );
        using var bytes = new MemoryStream( );
        loaded.RetainedAssets[picture.Id].CopyTo( bytes, TestContext.Current.CancellationToken );

        Assert.Equal( picture.Bytes, bytes.ToArray( ) );
    }

    private static void SaveWithMissingImage( string path, RecoveryDrawing drawing )
    {
        using var store = new SessionStore( path );
        var assets = new Dictionary<AssetId, byte[]> { [drawing.Missing.Id] = drawing.Missing.Bytes, [drawing.Retained.Id] = drawing.Retained.Bytes };
        var saved = store.Save( drawing.Session, 0, assets );
        Assert.True( saved.Success );
        using var snapshot = saved.Value!;
        File.Delete( Path.Combine( Path.GetDirectoryName( path )!, snapshot.AssetsDir, drawing.Missing.Id.Sha256Hex ) );
    }

    private static RecoveryDrawing Drawing( )
    {
        var missing = EncodedPicture( 1 );
        var retained = EncodedPicture( 2 );
        var pending = EncodedPicture( 3 );
        var imported = ImageSceneEdits.Import( Session.Create( ), retained.Info, "Retained pixels", KindCatalog.Create( ) );
        Assert.True( imported.Success );
        var session = imported.Value;
        var shape = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = session.Tools.StyleFor( Tool.Image ),
            Asset = missing.Id,
            Size = new( 10, 10 )
        };

        var page = session.Document.Active with { Shapes = [shape] };
        var document = session.Document with
        {
            Scenes = session.Document.Scenes.Replace( session.Document.Active, page ),
            Assets = session.Document.Assets.Add( missing.Id, missing.Info )
        };

        return new( session with { Document = document }, shape.Id, missing, retained, pending );
    }

    private static Picture EncodedPicture( int seed )
    {
        var bytes = ScenePngBuilder.Padded( 200, seed );
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( bytes ) ) );

        return new( id, bytes );
    }

    private sealed record RecoveryDrawing( Session Session, ShapeId Shape, Picture Missing, Picture Retained, Picture Pending );

    private sealed record Picture( AssetId Id, byte[] Bytes )
    {
        internal AssetInfo Info => new( Id, "image/png", 1, 1, Bytes.Length );
    }
}
