using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop.Tests;

public sealed partial class SessionLifetimeTests
{
    [AvaloniaTheory]
    [InlineData( true, true )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( false, false )]
    public async Task LockedStartupKeepsCleanNamedRecoveryAwayFromDefault( bool saveSession, bool hasDefault )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Original.wayscriber" );
        var settings = directory.File( "settings.json" );
        var image = await SaveCleanCheckpointAsync( settings, path, withImage: hasDefault );
        var original = File.ReadAllBytes( path );

        var home = directory.File( "default.wayscriber" );
        var homeBytes = hasDefault ? SaveDefault( home ) : null;
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: settings, windowedSample: false );
        await InitializeWithLockedOriginalAsync( panel, path );

        IPreviewRecoveryHost host = panel;
        Assert.False( session.HasChanges );
        Assert.Single( session.Snapshot.Document.Active.Shapes );
        Assert.Equal( path, host.DrawingPath );
        Assert.Equal( path, host.SessionFiles.ActivePath );
        Assert.True( host.SessionFiles.IsRecoveredNamed );

        session.SetPassthrough( false );
        session.AddTestScene( );
        var edited = session.Snapshot;
        time.Advance( BeyondAutosaveIntervalMilliseconds );

        Assert.False( panel.CheckSessionAutosave( ) );
        Assert.True( session.HasChanges );
        Assert.Equal( 2, edited.Document.Active.Shapes.Length );

        await SessionActionTests.SaveAsync( panel, session, saveSession );

        var copy = Assert.Single( Directory.GetFiles( directory.Root, "Original (conflict *.wayscriber" ) );
        Assert.Equal( copy, host.DrawingPath );
        Assert.Equal( copy, host.SessionFiles.ActivePath );
        Assert.False( session.HasChanges );
        AssertSavedShapes( copy, edited );
        AssertSavedIdentity( copy, session );

        if ( image is not null )
        {
            AssertSavedImage( copy, image );
        }

        Assert.Equal( original, File.ReadAllBytes( path ) );
        Assert.Equal( homeBytes, File.Exists( home ) ? File.ReadAllBytes( home ) : null );
        Assert.Empty( Directory.GetFiles( directory.Root, "default (conflict *.wayscriber" ) );
        await panel.CloseRecoveryAsync( );
    }

    private const int BeyondAutosaveIntervalMilliseconds = 31_000;

    private static byte[] SaveDefault( string path )
    {
        using var store = new SessionStore( path );
        using var saved = store.Save( Session.Create( ), 0 ).Value;
        Assert.NotNull( saved );

        return File.ReadAllBytes( path );
    }

    private static async Task InitializeWithLockedOriginalAsync( PreviewPanel panel, string path )
    {
        using var lease = SessionStore.TryAcquireOwnership( path );
        Assert.NotNull( lease );

        await panel.InitializeRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task UnlockedStartupAdoptsTheSavedRevisionAndUpdatesTheOriginal( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Original.wayscriber" );
        var settings = directory.File( "settings.json" );
        await SaveCleanCheckpointAsync( settings, path, withImage: false );

        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: settings, windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        IPreviewRecoveryHost host = panel;
        Assert.False( host.SessionFiles.IsRecoveredNamed );
        session.SetPassthrough( false );
        session.AddTestScene( );

        await panel.SaveDrawingAsync( );

        Assert.False( session.HasChanges );
        Assert.Equal( path, Assert.Single( Directory.GetFiles( directory.Root, "*.wayscriber" ) ) );
        Assert.Equal( 2, session.Snapshot.Document.Active.Shapes.Length );
        AssertSavedShapes( path, session.Snapshot );
        await panel.CloseRecoveryAsync( );
    }

    private static async Task<byte[]?> SaveCleanCheckpointAsync( string settings, string path, bool withImage )
    {
        using var session = new PreviewSession( );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = path };
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, settings, windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        byte[]? image = null;
        if ( withImage )
        {
            ImageFeatureTests.ImportScene( session );
            image = Assert.Single( session.ImageAssets ).Value;
        }

        session.AddTestScene( );
        await panel.SaveDrawingAsync( );
        Assert.False( session.HasChanges );
        await panel.CloseRecoveryAsync( );

        return image;
    }

    [AvaloniaTheory]
    [InlineData( true, false )]
    [InlineData( false, false )]
    [InlineData( false, true )]
    public async Task ConflictAdoptionKeepsInputStartedDuringSave( bool text, bool commitBeforeSaveFinishes )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Original.wayscriber" );
        await CreateCheckpointAsync( directory, path );
        var bytes = File.ReadAllBytes( path );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        session.SetPassthrough( false );

        // Present the initial viewport before pressing. Resizing the canvas cancels an active stroke.
        EditingTestHost.Pump( );
        session.Execute( text ? CommandNames.EnterTextMode : CommandNames.EnterPenMode );
        var controller = session.Controller;
        var before = session.Snapshot;

        session.Execute( CommandNames.SaveSession );
        Assert.False( panel.SessionWork.IsCompleted );
        const string Draft = "Keep this draft";
        BeginInput( session, text, Draft );
        if ( commitBeforeSaveFinishes )
        {
            FinishStroke( session );
        }

        await panel.SessionWork;

        Assert.Same( controller, session.Controller );
        var copy = Assert.Single( Directory.GetFiles( directory.Root, "Original (conflict *.wayscriber" ) );
        AssertSavedIdentity( copy, session );
        AssertSavedShapes( copy, before );

        if ( text )
        {
            Assert.Equal( Draft, controller.Router.TextInput?.Text );
            session.Handle( new KeyEvent( session.Now, KeyCode.Enter, "", true, false, Modifiers.None ) );
            Assert.Equal( Draft, Assert.IsType<TextShape>( session.Snapshot.Document.Active.Shapes[^1] ).Text );
        }
        else if ( !commitBeforeSaveFinishes )
        {
            FinishStroke( session );
        }

        Assert.True( session.HasChanges );
        Assert.Equal( 3, session.Snapshot.Document.Active.Shapes.Length );

        session.Execute( CommandNames.SaveSession );
        await panel.SessionWork;

        Assert.False( session.HasChanges );
        AssertSavedShapes( copy, session.Snapshot );
        AssertSavedIdentity( copy, session );
        Assert.Equal( bytes, File.ReadAllBytes( path ) );
        await panel.CloseRecoveryAsync( );
    }

    private static void BeginInput( PreviewSession session, bool text, string draft )
    {
        session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, true, Modifiers.None ) );

        if ( text )
        {
            session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, false, Modifiers.None ) );
            session.Handle( new TextCommit( session.Now, draft, 0, 0 ) );
            Assert.Equal( draft, session.Controller.Router.TextInput?.Text );
        }
        else
        {
            session.Handle( new PointerMoved( session.Now, new( 350, 480 ), PointerButtons.Left, Modifiers.None ) );
            Assert.True( session.Controller.HasGesture );
            Assert.Equal( Tool.Pen, session.Snapshot.Tools.CurrentTool );
        }
    }

    private static void FinishStroke( PreviewSession session )
    {
        Assert.True( session.Controller.HasGesture );
        session.Handle( new PointerButton( session.Now, new( 350, 480 ), MouseButton.Left, false, Modifiers.None ) );

        Assert.Single( session.Snapshot.Document.Active.Shapes.OfType<StrokeShape>( ) );
    }

    private static void AssertSavedIdentity( string path, PreviewSession session )
    {
        using var store = new SessionStore( path );
        using var saved = store.Load( ).Value;

        Assert.Equal( saved!.Session.Info, session.Snapshot.Info );
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task ClearCannotFollowAConflictCopyPublishedWhileWaitingForTheWriter( bool automatic )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Original.wayscriber" );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = path, Decision = UnsavedDecision.Discard };
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        session.AddTestScene( );
        await panel.SaveDrawingAsync( );

        using var store = new SessionStore( path );
        using var first = store.Load( ).Value!;
        using var changed = store.Save( first.Session, first.Revision ).Value;
        Assert.NotNull( changed );
        var bytes = File.ReadAllBytes( path );
        session.SetPassthrough( false );
        session.AddTestScene( );
        var expected = session.Snapshot;
        Assert.Equal( 2, expected.Document.Active.Shapes.Length );

        Task saving;
        Task clearing;
        using ( var lease = NativeFiles.TryLock( path + PathNames.Lock ) )
        {
            Assert.NotNull( lease );
            if ( automatic )
            {
                time.Advance( BeyondAutosaveIntervalMilliseconds );
                Assert.True( panel.CheckSessionAutosave( ) );
            }
            else
            {
                session.Execute( CommandNames.SaveSession );
            }

            saving = panel.SessionWork;
            Assert.False( saving.IsCompleted );
            clearing = SessionActionTests.Request( session, panel, SessionFileAction.Clear, null );
        }

        await Task.WhenAll( saving, clearing );

        var copy = Assert.Single( Directory.GetFiles( directory.Root, "Original (conflict *.wayscriber" ) );
        AssertSavedShapes( copy, expected );
        AssertSavedIdentity( copy, session );
        Assert.Empty( Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" ) );
        Assert.Equal( expected.Document, session.Snapshot.Document );
        Assert.Equal( bytes, File.ReadAllBytes( path ) );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task DiscardBeforeClearCannotPublishRecoveredChanges( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Original.wayscriber" );
        await CreateCheckpointAsync( directory, path );
        var bytes = File.ReadAllBytes( path );
        var home = directory.File( "default.wayscriber" );
        using var store = new SessionStore( home );
        using var saved = store.Save( Session.Create( ), 0 ).Value;
        var homeBytes = File.ReadAllBytes( home );
        var dialogs = new SessionFeatureTests.SessionDialogs { Decision = UnsavedDecision.Discard };
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        var before = session.Snapshot;
        var checkpoint = File.ReadAllBytes( directory.File( "recovery.json" ) );

        await SessionActionTests.Request( session, panel, SessionFileAction.Clear, null );

        IPreviewRecoveryHost host = panel;
        Assert.Equal( path, host.SessionFiles.ActivePath );
        Assert.True( host.SessionFiles.IsRecoveredNamed );
        Assert.True( session.HasChanges );
        Assert.Same( before, session.Snapshot );
        Assert.Equal( 2, Directory.GetFiles( directory.Root, "*.wayscriber" ).Length );
        Assert.Equal( bytes, File.ReadAllBytes( path ) );
        Assert.Equal( homeBytes, File.ReadAllBytes( home ) );
        Assert.Equal( checkpoint, File.ReadAllBytes( directory.File( "recovery.json" ) ) );
        Assert.Contains( "reopen", session.Controller.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
        await panel.CloseRecoveryAsync( );
    }
}
