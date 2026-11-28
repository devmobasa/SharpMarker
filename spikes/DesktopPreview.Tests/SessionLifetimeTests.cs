using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SessionLifetimeTests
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

    [AvaloniaFact]
    public async Task SavingRecoveredUnsavedInkKeepsTheOriginalAndPublishesAConflictCopy( )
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

        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );

        await panel.SaveDrawingAsync( );

        Assert.False( session.HasChanges );
        Assert.Contains( "conflict", panel.DrawingStatus, StringComparison.Ordinal );
        Assert.Equal( bytes, File.ReadAllBytes( path ) );
        await panel.CloseRecoveryAsync( );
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
