using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop.Tests;

public sealed partial class SessionLifetimeTests
{
    [AvaloniaFact]
    public async Task AnOpenChooserFromAReplacedControllerCannotAdoptItsFile( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Other.wayscriber" );
        using var other = new SessionStore( path );
        using var saved = other.Save( Session.Create( "Other" ), 0 ).Value;
        var session = new PreviewSession( );
        var dialogs = new DeferredDialogs( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        panel.Show( );
        await panel.InitializeRecoveryAsync( );
        session.Execute( CommandNames.ClearCanvas );
        session.MarkSaved( session.Snapshot );
        var admission = session.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations, choosing: true );
        session.Apply( Outcome.With( new SessionFileRequest( admission.Id, SessionFileAction.Open, null, session.Snapshot ) ) );
        Assert.True( dialogs.Opened );

        var replacement = Session.Create( "Replacement" );
        session.Restore( replacement );
        dialogs.Choice.SetResult( path );
        await panel.SessionWork;

        Assert.Same( replacement.Document, session.Snapshot.Document );
        Assert.DoesNotContain( "Other.wayscriber", panel.DrawingStatus, StringComparison.Ordinal );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.SessionFile ) );
        await panel.CloseRecoveryAsync( );
    }

    [Fact]
    public void AnUnacceptedDeliveryKeepsItsDestinationReservedAndDisposalReleasesIt( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var files = new PreviewSessionFiles( directory.Root );
        using var snapshot = files.Capture( Session.Create( ) );
        var path = directory.File( "Unaccepted.wayscriber" );
        var delivery = files.Save( snapshot, path, SessionStorePolicy.Default, TestContext.Current.CancellationToken );
        Assert.True( delivery.Result.Success );
        Assert.NotEqual( SessionStore.ResolvePath( path ), files.ActivePath );
        Assert.Null( SessionStore.TryAcquireOwnership( path ) );

        delivery.Dispose( );

        using var released = SessionStore.TryAcquireOwnership( path );
        Assert.NotNull( released );
        Assert.NotEqual( SessionStore.ResolvePath( path ), files.ActivePath );
    }

    [AvaloniaFact]
    public async Task InfoReportsSavedContentsAndLeavesTheRootUnchanged( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Info.wayscriber" );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session,
            new SessionFeatureTests.SessionDialogs { SavePath = path }, directory.File( "settings.json" ) );
        panel.Show( );
        await panel.InitializeRecoveryAsync( );
        await panel.SaveDrawingAsync( );
        var bytes = File.ReadAllBytes( path );
        var before = session.Snapshot;
        var admission = session.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        session.Apply( Outcome.With( new SessionFileRequest( admission.Id, SessionFileAction.Info, null, before ) ) );
        await panel.SessionWork;

        Assert.Same( before.Document, session.Snapshot.Document );
        Assert.Equal( bytes, File.ReadAllBytes( path ) );
        Assert.Contains( "1 shape", session.Controller.State.Notices.Text, StringComparison.Ordinal );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task StartupRestoresTheSharedDefaultWhenMacRecoveryIsAbsent( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var original = new PreviewSession( );
        original.AddTestScene( );
        using var store = new SessionStore( directory.File( "default.wayscriber" ) );
        using var value = store.Save( original.Snapshot, 0 ).Value;
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );

        await panel.InitializeRecoveryAsync( );

        Assert.Single( session.Snapshot.Document.Active.Shapes );
        Assert.False( session.HasChanges );
        Assert.False( panel.IsInkVisible );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public async Task SavingRecoveredUnsavedInkKeepsTheOriginalAndPublishesAConflictCopy( bool delayed, bool hasDefault )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var original = new PreviewSession( );
        original.AddTestScene( );
        var path = directory.File( "Original.wayscriber" );
        using var store = new SessionStore( path );
        using var value = store.Save( original.Snapshot, 0 ).Value;
        var bytes = File.ReadAllBytes( path );
        original.AddTestScene( );
        await using ( var recovery = PreviewRecoveryStore.Open( directory.Root ) )
        {
            recovery.Load( );
            await recovery.SaveAsync( new( 1, original.Snapshot, path, true ) );
        }

        var home = directory.File( "default.wayscriber" );
        if ( hasDefault )
        {
            using var homeStore = new SessionStore( home );
            using var existing = homeStore.Save( Session.Create( ), 0 ).Value;
        }

        var homeBytes = hasDefault ? File.ReadAllBytes( home ) : null;
        var before = Directory.GetFiles( directory.Root, "*.wayscriber" );
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );

        await panel.InitializeRecoveryAsync( );
        if ( delayed )
        {
            time.Advance( 31_000 );
            panel.CheckSessionAutosave( );
            await panel.SessionWork;
        }

        Assert.Equal( before.Order( ), Directory.GetFiles( directory.Root, "*.wayscriber" ).Order( ) );
        Assert.True( session.HasChanges );

        await panel.SaveDrawingAsync( );

        Assert.False( session.HasChanges );
        Assert.Contains( "conflict", panel.DrawingStatus, StringComparison.Ordinal );
        var copy = Assert.Single( Directory.GetFiles( directory.Root, "Original (conflict *.wayscriber" ) );
        AssertSavedShapes( copy, original.Snapshot );

        session.SetPassthrough( false );
        session.AddTestScene( );
        Assert.Equal( 3, session.Snapshot.Document.Active.Shapes.Length );
        await panel.SaveDrawingAsync( );

        Assert.False( session.HasChanges );
        AssertSavedShapes( copy, session.Snapshot );
        Assert.Equal( before.Length + 1, Directory.GetFiles( directory.Root, "*.wayscriber" ).Length );
        Assert.Equal( bytes, File.ReadAllBytes( path ) );
        Assert.Equal( homeBytes, File.Exists( home ) ? File.ReadAllBytes( home ) : null );
        await panel.CloseRecoveryAsync( );
    }

    private static void AssertSavedShapes( string path, Session expected )
    {
        using var store = new SessionStore( path );
        using var loaded = store.Load( ).Value;

        Assert.NotNull( loaded );
        Assert.Equal( expected.Document.Active.Shapes.Select( shape => shape.Id ), loaded.Session.Document.Active.Shapes.Select( shape => shape.Id ) );
    }

    [AvaloniaFact]
    public async Task RecoveredWorkSurvivesCancellationAndAnOriginalHeldByAnotherWriter( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var original = directory.File( "Original.wayscriber" );
        var destination = directory.File( "New.wayscriber" );
        await CreateCheckpointAsync( directory, original );
        var bytes = File.ReadAllBytes( original );
        var dialogs = new SessionFeatureTests.SessionDialogs( );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        IPreviewRecoveryHost host = panel;
        await panel.InitializeRecoveryAsync( );

        await panel.SaveDrawingAsync( saveAs: true );
        Assert.True( host.SessionFiles.IsRecoveredNamed );
        Assert.True( session.HasChanges );

        dialogs.SavePath = destination;
        using ( var lease = SessionStore.TryAcquireOwnership( original ) )
        {
            Assert.NotNull( lease );
            await panel.SaveDrawingAsync( );

            Assert.True( host.SessionFiles.IsRecoveredNamed );
            Assert.True( session.HasChanges );
            Assert.False( File.Exists( destination ) );
            Assert.Equal( original, host.SessionFiles.ActivePath );
        }

        session.SetPassthrough( false );
        session.AddTestScene( );
        Assert.Equal( 3, session.Snapshot.Document.Active.Shapes.Length );
        await panel.FlushRecoveryAsync( );

        using ( var lease = SessionStore.TryAcquireOwnership( destination ) )
        {
            Assert.NotNull( lease );
            await panel.SaveDrawingAsync( saveAs: true );

            Assert.True( host.SessionFiles.IsRecoveredNamed );
            Assert.True( session.HasChanges );
            Assert.False( File.Exists( destination ) );
        }

        using ( var lease = SessionStore.TryAcquireOwnership( original ) )
        {
            Assert.NotNull( lease );
            await panel.SaveDrawingAsync( saveAs: true );
        }

        Assert.False( session.HasChanges );
        Assert.False( host.SessionFiles.IsRecoveredNamed );
        Assert.Equal( destination, host.SessionFiles.ActivePath );
        AssertSavedShapes( destination, session.Snapshot );
        Assert.Equal( bytes, File.ReadAllBytes( original ) );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task ExplicitSaveSessionKeepsEditingTheRecoveredDrawingAfterTheTimer( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var original = directory.File( "Original.wayscriber" );
        await CreateCheckpointAsync( directory, original );
        var bytes = File.ReadAllBytes( original );
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        session.SetPassthrough( false );
        session.AddTestScene( );
        time.Advance( 31_000 );
        Assert.False( panel.CheckSessionAutosave( ) );

        session.Execute( CommandNames.SaveSession );
        await panel.SessionWork;

        Assert.False( session.HasChanges );
        Assert.Equal( 3, session.Snapshot.Document.Active.Shapes.Length );
        Assert.Equal( bytes, File.ReadAllBytes( original ) );
        var copy = Assert.Single( Directory.GetFiles( directory.Root, "Original (conflict *.wayscriber" ) );
        AssertSavedShapes( copy, session.Snapshot );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task RecoveredSessionInfoAndCleanupReferOnlyToTheNamedFile( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var original = directory.File( "Original.wayscriber" );
        var home = directory.File( "default.wayscriber" );
        await CreateCheckpointAsync( directory, original );
        using var store = new SessionStore( home );
        using var saved = store.Save( Session.Create( ), 0 ).Value;
        var homeBytes = File.ReadAllBytes( home );
        var bytes = File.ReadAllBytes( original );
        var damaged = $"{original}.damaged-{Guid.NewGuid( ):N}";
        var unrelated = $"{home}.damaged-{Guid.NewGuid( ):N}";
        File.WriteAllText( damaged, "original" );
        File.WriteAllText( unrelated, "home" );

        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        IPreviewRecoveryHost host = panel;
        await panel.InitializeRecoveryAsync( );
        var files = host.SessionFiles;
        using var captured = files.Capture( session.Snapshot );
        var stop = TestContext.Current.CancellationToken;

        using var info = files.Run( captured, SessionFileAction.Info, null, null, SessionStorePolicy.Default, stop );

        Assert.Equal( "Original", info.Summary?.Name );
        Assert.Equal( original, files.ActivePath );
        Assert.Equal( damaged, Assert.Single( info.DamagedCopies.Copies ).Path );

        // A recovery checkpoint cannot authorize a save over the original revision, even with the right damaged copy selected.
        using var cleanup = files.Run( captured, SessionFileAction.RemoveDamagedCopies, null, null, SessionStorePolicy.Default, stop,
            damagedCopies: info.DamagedCopies );

        Assert.False( cleanup.Result.Success );
        Assert.True( File.Exists( damaged ) );
        Assert.True( File.Exists( unrelated ) );
        Assert.Equal( homeBytes, File.ReadAllBytes( home ) );
        Assert.Equal( bytes, File.ReadAllBytes( original ) );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task SavingDuringClearCannotClearTheNewConflictCopy( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var original = directory.File( "Original.wayscriber" );
        await CreateCheckpointAsync( directory, original );
        var bytes = File.ReadAllBytes( original );
        var dialogs = new SessionFeatureTests.SessionDialogs { Decision = UnsavedDecision.Save };
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        var expected = session.Snapshot;

        var admission = session.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        session.Apply( Outcome.With( new SessionFileRequest( admission.Id, SessionFileAction.Clear, null, expected ) ) );
        await panel.SessionWork;

        Assert.Equal( bytes, File.ReadAllBytes( original ) );
        var copy = Assert.Single( Directory.GetFiles( directory.Root, "Original (conflict *.wayscriber" ) );
        AssertSavedShapes( copy, expected );
        AssertSavedIdentity( copy, session );
        Assert.Equal( 2, session.Snapshot.Document.Active.Shapes.Length );
        await panel.CloseRecoveryAsync( );
    }

    internal static async Task CreateCheckpointAsync( PreviewTemporaryDirectory directory, string path )
    {
        using var original = new PreviewSession( );
        original.AddTestScene( );
        using var store = new SessionStore( path );
        using var saved = store.Save( original.Snapshot, 0 ).Value;
        original.AddTestScene( );

        await using var recovery = PreviewRecoveryStore.Open( directory.Root );
        recovery.Load( );
        await recovery.SaveAsync( new( 1, original.Snapshot, path, true ) );
    }

    private sealed class DeferredDialogs : IPreviewDialogs
    {
        internal TaskCompletionSource<string?> Choice { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal bool Opened { get; private set; }

        public Task<string?> OpenDrawingAsync( Window owner )
        {
            Opened = true;

            return Choice.Task;
        }

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath ) => Task.FromResult<string?>( null );

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner ) => Task.FromResult( UnsavedDecision.Discard );
    }
}
