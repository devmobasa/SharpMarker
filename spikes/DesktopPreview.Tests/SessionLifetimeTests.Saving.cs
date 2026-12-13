using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed partial class SessionLifetimeTests
{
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
        using var session = new PreviewSession( time );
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

        if ( automatic )
        {
            time.Advance( 31_000 );
            Assert.True( panel.CheckSessionAutosave( ) );
        }
        else
        {
            session.Execute( CommandNames.SaveSession );
        }

        var saving = panel.SessionWork;
        Assert.False( saving.IsCompleted );
        await SessionActionTests.Request( session, panel, SessionFileAction.Clear, null );
        await saving;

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
