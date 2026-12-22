using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SessionFeatureTests
{
    [Fact]
    public void SessionSettingsAreEffectiveAndAuthoredChangesArePersisted( )
    {
        using var session = new PreviewSession( );
        var authored = PreviewProfile.DefaultConfig;
        session.ApplyPreferences( PreviewPreferences.Defaults with { Authored = authored } );
        Assert.Equal( authored.Session, session.Controller.State.Config.Session );

        PreviewConfigChange? written = null;
        session.SettingsChanged += change => written = change as PreviewConfigChange;
        var changed = authored.Session with { Save = false, RestoreOnStart = false, AutosaveSeconds = 7 };
        session.Apply( Outcome.With( new SaveConfiguration( session.Controller.State.Config with { Session = changed } ) ) );

        Assert.NotNull( written );
        Assert.Equal( changed, written.Authored.Session );
    }

    [Theory]
    [InlineData( typeof( SaveSession ) )]
    [InlineData( typeof( SessionFileRequest ) )]
    [InlineData( typeof( SessionFileAccepted ) )]
    public void SessionEffectsHaveAnImplementedDisposition( Type effect ) =>
        Assert.NotEqual( MacEffectHandler.Pending, PreviewEffectExecutor.Coverage[effect].Handler );

    [Fact]
    public void ASessionRequestWithoutAStorageAdapterReleasesItsBusySlot( )
    {
        using var session = new PreviewSession( );
        var policy = session.Controller.State.Operations;
        var admission = policy.Admit( OperationSlot.SessionFile, UiText.English.Operations );

        session.Apply( Outcome.With( new SessionFileRequest( admission.Id, SessionFileAction.New, "Missing adapter", session.Snapshot ) ) );

        Assert.False( policy.IsBusy( OperationSlot.SessionFile ) );
        Assert.Contains( "Session file access is unavailable", session.Notice, StringComparison.Ordinal );
    }

    [AvaloniaFact]
    public async Task SaveDrawingPublishesASharedSessionWithAssetsAndCatalogue( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Named.wayscriber" );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, new SessionDialogs { SavePath = path },
            directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );
        session.AddTestScene( );

        await panel.SaveDrawingAsync( );

        using var store = new SessionStore( path );
        var loaded = store.Load( );
        using var stored = loaded.Value;
        Assert.True( loaded.Success );
        Assert.Equal( "Named.assets", stored!.AssetsDir );
        Assert.Equal( "Named", stored.Session.Info.Name );
        Assert.Equal( stored.Session.Info, session.Snapshot.Info );
        Assert.Single( new SessionCatalogue( AppPaths.ForProfile( directory.Root ).Catalogue ).Load( ).Entries );
        Assert.False( session.HasChanges );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( SessionFileAction.New )]
    [InlineData( SessionFileAction.SaveAs )]
    public async Task NamedActionsPublishAndAdoptOnlyThroughEngineAcceptance( SessionFileAction action )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session,
            new SessionDialogs { Decision = UnsavedDecision.Discard }, directory.File( "settings.json" ) );
        panel.Show( );
        await panel.InitializeRecoveryAsync( );
        session.Execute( CommandNames.ClearCanvas );
        session.AddTestScene( );
        var admission = session.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        session.Apply( Outcome.With( new SessionFileRequest( admission.Id, action, "Review", session.Snapshot ) ) );
        await WaitForSessionOperation( session );
        await panel.SessionWork;

        Assert.True( File.Exists( directory.File( "sessions/Review.wayscriber" ) ) );
        Assert.Contains( "Review.wayscriber", panel.DrawingStatus );
        Assert.Equal( action == SessionFileAction.New ? 0 : 1, session.Snapshot.Document.Active.Shapes.Length );
        Assert.False( session.HasChanges );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task RestoreOnStartControlsWhetherRecoveryIsInstalled( bool restore )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var original = new PreviewSession( );
        original.AddTestScene( );
        await using ( var recovery = PreviewRecoveryStore.Open( directory.Root ) )
        {
            recovery.Load( );
            await recovery.SaveAsync( new( 1, original.Snapshot, null, true ) );
        }

        var config = PreviewProfile.DefaultConfig;
        new PreviewProfile( directory.Root ).PrepareConfig( config with { Session = config.Session with { RestoreOnStart = restore } } )( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );

        Assert.Equal( restore ? 1 : 0, session.Snapshot.Document.Active.Shapes.Length );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task RestoreOffStillAllowsNewRecoveryToReplaceAHigherSavedRevision( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        await using ( var recovery = PreviewRecoveryStore.Open( directory.Root ) )
        {
            recovery.Load( );
            await recovery.SaveAsync( new( 42, SharpMarker.Domain.Session.Create( ), null, HasChanges: false ) );
        }

        var config = PreviewProfile.DefaultConfig;
        new PreviewProfile( directory.Root ).PrepareConfig( config with { Session = config.Session with { RestoreOnStart = false } } )( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );
        session.AddTestScene( );

        await panel.FlushRecoveryAsync( );

        var stored = PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( "recovery.json" ) ) );
        Assert.True( stored.Revision > 42 );
        Assert.Equal( session.Snapshot.Info.Id, stored.Drawing.Info.Id );
        Assert.Single( stored.Drawing.Document.Active.Shapes );
        await panel.CloseRecoveryAsync( );
    }

    internal static async Task WaitForSessionOperation( PreviewSession session )
    {
        var deadline = DateTime.UtcNow.AddSeconds( Timing.OperationTimeoutSeconds );
        while ( session.Controller.State.Operations.IsBusy( OperationSlot.SessionFile ) && DateTime.UtcNow < deadline )
        {
            await Task.Delay( Timing.PollMilliseconds, TestContext.Current.CancellationToken );
        }

        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.SessionFile ) );
    }

    internal sealed class SessionDialogs : IPreviewDialogs
    {
        internal string? SavePath { get; set; }

        internal string? OpenPath { get; set; }

        internal UnsavedDecision Decision { get; set; } = UnsavedDecision.Save;

        public Task<string?> SaveFileAsync( Avalonia.Controls.Window owner, string title, string extension, string suggestedPath ) =>
            Task.FromResult( SavePath );

        public Task<string?> OpenDrawingAsync( Avalonia.Controls.Window owner ) => Task.FromResult( OpenPath );

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Avalonia.Controls.Window owner ) => Task.FromResult( Decision );
    }

    private static class Timing
    {
        internal const int OperationTimeoutSeconds = 10;

        internal const int PollMilliseconds = 10;
    }
}
