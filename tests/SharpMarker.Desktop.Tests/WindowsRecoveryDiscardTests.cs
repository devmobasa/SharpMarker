using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using static SharpMarker.Desktop.Tests.WindowsSessionFixture;

namespace SharpMarker.Desktop.Tests;

/// <summary>Earlier Windows checkpoints the start defers: archiving them, and what a discarded drawing leaves for the next start.</summary>
public sealed class WindowsRecoveryDiscardTests
{
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task DisabledRestoreArchivesEarlierRecoveryAndCheckpointsNewWork( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        SaveConfiguration( directory, new( ) { RestoreOnStart = false, AutosaveIdleMs = 1000 } );
        var (previous, images) = SessionAssetTests.ImageDrawing( );
        await using ( var recovery = PreviewRecoveryStore.Open( directory.Root ) )
        {
            recovery.Load( );
            await recovery.SaveAsync( new( 1, previous, null, HasChanges: true ) { NewAssets = images.ToImmutableDictionary( ) }, discardPrevious: true );
        }

        var primary = directory.File( PreviewRecoveryStore.PrimaryFile );
        var backup = directory.File( PreviewRecoveryStore.BackupFile );
        var original = File.ReadAllBytes( primary );
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var panel = Panel( directory, session );
        try
        {
            await panel.InitializeRecoveryAsync( );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
            Assert.False( panel.IsInkVisible );
            Assert.Equal( original, File.ReadAllBytes( primary ) );
            session.AddTestScene( );
            time.Advance( 1000 );
            panel.CheckSessionAutosave( );
            await panel.SessionWork;
            Assert.True( File.Exists( AppPaths.ForProfile( directory.Root ).DefaultSession ) );
            Assert.True( await panel.FlushRecoveryAsync( discardPrevious: true ) );
            var current = PreviewRecoveryCodec.Decode( File.ReadAllBytes( primary ) );
            Assert.Equal( session.Snapshot.Info.Id, current.Drawing.Info.Id );
            Assert.Single( current.Drawing.Document.Active.Shapes );
            Assert.Equal( File.ReadAllBytes( primary ), File.ReadAllBytes( backup ) );

            var archivedPath = Assert.Single( Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" ) );
            using var archived = new SessionStore( archivedPath );
            using var copy = archived.ReadVerified( ).Value;
            Assert.NotNull( copy );
            Assert.Equal( previous.Document.Active.Background, copy.Session.Document.Active.Background );
            var retained = Assert.Single( copy.RetainedAssets );
            using var pixels = new MemoryStream( );
            retained.Value.CopyTo( pixels );
            Assert.Equal( images[retained.Key], pixels.ToArray( ) );
            var catalogue = new SessionCatalogue( AppPaths.ForProfile( directory.Root ).Catalogue );
            Assert.Contains( catalogue.Load( ).Entries, entry => entry.Entry.Path == archivedPath );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task ArchiveFailurePreservesOldRootsAndNewCheckpointCanRetry( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, images) = SessionAssetTests.ImageDrawing( );
        await using ( var recovery = PreviewRecoveryStore.Open( directory.Root ) )
        {
            recovery.Load( );
            await recovery.SaveAsync( new( 1, drawing, null, true ) { NewAssets = images.ToImmutableDictionary( ) }, discardPrevious: true );
        }

        var oldRoot = File.ReadAllBytes( directory.File( PreviewRecoveryStore.PrimaryFile ) );
        await using var reopened = PreviewRecoveryStore.Open( directory.Root );
        var deferred = Assert.IsType<PreviewRecoverySnapshot>( reopened.Load( ).Snapshot );
        reopened.DeferCheckpoint( deferred );
        var image = Assert.Single( images );
        var path = Assert.Single( Directory.GetFiles( directory.Root, image.Key.Sha256Hex, SearchOption.AllDirectories ) );
        File.WriteAllBytes( path, [0, 0, 0, 0] );
        var next = new PreviewRecoverySnapshot( 2, Session.Create( ), null, true );

        await Assert.ThrowsAsync<IOException>( ( ) => reopened.SaveAsync( next, discardPrevious: true ) );
        Assert.Equal( oldRoot, File.ReadAllBytes( directory.File( PreviewRecoveryStore.PrimaryFile ) ) );
        Assert.Equal( oldRoot, File.ReadAllBytes( directory.File( PreviewRecoveryStore.BackupFile ) ) );

        File.WriteAllBytes( path, image.Value );
        await reopened.SaveAsync( next, discardPrevious: true );
        Assert.NotNull( reopened.ArchivedCheckpoint );
        Assert.Equal( next.Revision, PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( PreviewRecoveryStore.PrimaryFile ) ) ).Revision );
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task DiscardedUntitledWorkDoesNotReopenFromAnOlderAutosave( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        using ( var drawing = new PreviewSession( ) )
        {
            using var saved = new SessionStore( AppPaths.ForProfile( directory.Root ).DefaultSession );
            drawing.AddTestScene( );
            using var older = saved.Save( drawing.Snapshot, 0 ).Value;
            Assert.NotNull( older );
        }

        using var session = new PreviewSession( );

        var discarded = new PreviewRecoverySnapshot( 1, session.Snapshot, AppPaths.ForProfile( directory.Root ).DefaultSession, HasChanges: false )
        {
            IsDefault = true,
            Discarded = true
        };

        await using ( var checkpoint = PreviewRecoveryStore.Open( directory.Root ) )
        {
            checkpoint.Load( );
            await checkpoint.SaveAsync( discarded, discardPrevious: true );
        }

        using var panel = Panel( directory, session );
        try
        {
            await panel.InitializeRecoveryAsync( );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [Trait( "Category", "Windows" )]
    public async Task DiscardWithSavingDisabledClearsOnlyTheCurrentDrawingsCheckpoint( bool priorDrawingDeferred, bool wroteLocally )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        SaveConfiguration( directory, new( ) { RestoreOnStart = !priorDrawingDeferred } );
        using var previous = new PreviewSession( );
        previous.AddTestScene( );
        if ( !wroteLocally )
        {
            await using var recovery = PreviewRecoveryStore.Open( directory.Root );
            recovery.Load( );
            await recovery.SaveAsync( new( 1, previous.Snapshot, null, HasChanges: true ), discardPrevious: true );
        }

        var primary = directory.File( PreviewRecoveryStore.PrimaryFile );
        var backup = directory.File( PreviewRecoveryStore.BackupFile );
        var oldBytes = File.Exists( primary ) ? File.ReadAllBytes( primary ) : null;
        using var session = new PreviewSession( );
        using var panel = Panel( directory, session, new SessionFeatureTests.SessionDialogs { Decision = UnsavedDecision.Discard } );
        await panel.InitializeRecoveryAsync( );
        if ( priorDrawingDeferred || wroteLocally )
        {
            session.AddTestScene( );
        }

        if ( wroteLocally )
        {
            Assert.True( await panel.FlushRecoveryAsync( ) );
        }

        var config = session.Preferences.Authored;
        session.ApplyPreferences( session.Preferences with { Authored = config with { Session = config.Session with { Save = false } } } );
        await panel.RequestQuitAsync( );
        Assert.Empty( Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" ) );
        Assert.Equal( File.ReadAllBytes( primary ), File.ReadAllBytes( backup ) );
        var result = PreviewRecoveryCodec.Decode( File.ReadAllBytes( primary ) );
        Assert.Equal( priorDrawingDeferred, result.HasChanges );
        if ( priorDrawingDeferred )
        {
            Assert.Equal( oldBytes, File.ReadAllBytes( primary ) );
        }
        else
        {
            Assert.Empty( result.Drawing.Document.Active.Shapes );
        }
    }

    [AvaloniaTheory]
    [InlineData( false, false, false )]
    [InlineData( false, true, false )]
    [InlineData( true, false, false )]
    [InlineData( true, true, false )]
    [InlineData( true, true, true )]
    [Trait( "Category", "Windows" )]
    public async Task ReplacementDiscardHonorsSavingAndKeepsEarlierDeferredWork( bool namedAction, bool priorDrawingDeferred, bool save )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        SaveConfiguration( directory, new( ) { Save = save, RestoreOnStart = !priorDrawingDeferred } );
        using var previous = new PreviewSession( );
        previous.AddTestScene( );
        await using ( var recovery = PreviewRecoveryStore.Open( directory.Root ) )
        {
            recovery.Load( );
            await recovery.SaveAsync( new( 1, previous.Snapshot, null, HasChanges: true ), discardPrevious: true );
        }

        var replacement = directory.File( "Open instead.wayscriber" );
        using var store = new SessionStore( replacement );
        using var blank = store.Save( Session.Create( ), 0 ).Value;
        Assert.NotNull( blank );
        var primary = directory.File( PreviewRecoveryStore.PrimaryFile );
        var backup = directory.File( PreviewRecoveryStore.BackupFile );
        var oldBytes = File.ReadAllBytes( primary );
        using var session = new PreviewSession( );
        var dialogs = new SessionFeatureTests.SessionDialogs { OpenPath = replacement, Decision = UnsavedDecision.Discard };
        using var panel = Panel( directory, session, dialogs );
        try
        {
            await panel.InitializeRecoveryAsync( );
            if ( priorDrawingDeferred )
            {
                session.AddTestScene( );
            }

            Assert.True( session.HasChanges );
            if ( namedAction )
            {
                var operation = session.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
                Assert.True( operation.Accepted );
                session.Apply( Outcome.With( new SessionFileRequest( operation.Id, SessionFileAction.New, "Created instead", session.Snapshot ) ) );
                await panel.SessionWork;
            }
            else
            {
                await panel.OpenDrawingAsync( );
            }

            Assert.False( session.HasChanges );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
            var copies = Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" );
            if ( save && priorDrawingDeferred )
            {
                using var archived = new SessionStore( Assert.Single( copies ) );
                using var old = archived.ReadVerified( ).Value;
                Assert.NotNull( old );
                Assert.Equal( previous.Snapshot.Document.Active.Shapes.Select( shape => shape.Id ),
                    old.Session.Document.Active.Shapes.Select( shape => shape.Id ) );
            }
            else
            {
                Assert.Empty( copies );
            }

            Assert.Equal( File.ReadAllBytes( primary ), File.ReadAllBytes( backup ) );
            if ( priorDrawingDeferred && !save )
            {
                Assert.Equal( oldBytes, File.ReadAllBytes( primary ) );
            }
            else
            {
                var current = PreviewRecoveryCodec.Decode( File.ReadAllBytes( primary ) );
                Assert.False( current.HasChanges );
                Assert.Equal( session.Snapshot.Info.Id, current.Drawing.Info.Id );
            }
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }
}
