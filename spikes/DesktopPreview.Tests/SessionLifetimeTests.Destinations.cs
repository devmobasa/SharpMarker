using Avalonia.Headless.XUnit;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed partial class SessionLifetimeTests
{
    [AvaloniaTheory]
    [InlineData( SessionFileAction.New, false )]
    [InlineData( SessionFileAction.Open, false )]
    [InlineData( SessionFileAction.Home, false )]
    [InlineData( SessionFileAction.New, true )]
    [InlineData( SessionFileAction.Open, true )]
    [InlineData( SessionFileAction.Home, true )]
    public async Task ReplacingRecoveredWorkAfterDiscardOnlyNeedsTheDestination( SessionFileAction action, bool missing )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var parent = Directory.CreateDirectory( directory.File( "source" ) ).FullName;
        var original = Path.Combine( parent, "Original.wayscriber" );
        await CreateCheckpointAsync( directory, original );
        var bytes = File.ReadAllBytes( original );
        using var lease = HoldOrMoveSource( directory, parent, original, missing );

        var other = directory.File( "Other.wayscriber" );
        using var store = new SessionStore( other );
        using var saved = store.Save( Session.Create( "Other" ), 0 ).Value;
        var dialogs = new SessionFeatureTests.SessionDialogs { Decision = UnsavedDecision.Discard };
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        IPreviewRecoveryHost host = panel;
        Assert.True( host.SessionFiles.IsRecoveredNamed );

        string? target = action switch
        {
            SessionFileAction.Open => other,
            SessionFileAction.New => "New",
            _ => null
        };

        await SessionActionTests.Request( session, panel, action, target );

        var expected = action switch
        {
            SessionFileAction.Open => other,
            SessionFileAction.New => directory.File( Path.Combine( "sessions", "New.wayscriber" ) ),
            _ => host.SessionFiles.DefaultPath
        };

        Assert.Equal( expected, host.SessionFiles.ActivePath );
        Assert.False( host.SessionFiles.IsRecoveredNamed );
        Assert.Empty( session.Snapshot.Document.Active.Shapes );
        Assert.False( session.HasChanges );
        AssertOriginalUnchanged( parent, original, missing, bytes );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task SaveAsUsesCheckpointImagesEvenWhenOriginalIsUnavailable( bool missing )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var parent = Directory.CreateDirectory( directory.File( "source" ) ).FullName;
        var original = Path.Combine( parent, "Original.wayscriber" );
        var image = await CheckpointWithImageAsync( directory, original );
        var bytes = File.ReadAllBytes( original );
        using var lease = HoldOrMoveSource( directory, parent, original, missing );

        var destination = directory.File( "New.wayscriber" );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = destination };
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        await panel.InitializeRecoveryAsync( );

        await panel.SaveDrawingAsync( saveAs: true );

        Assert.False( session.HasChanges );
        AssertSavedIdentity( destination, session );
        AssertSavedImage( destination, image );
        AssertOriginalUnchanged( parent, original, missing, bytes );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( true, true )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( false, false )]
    public async Task RecoveredSaveAsRefusesAnOccupiedDestination( bool dialog, bool locked )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var original = directory.File( "Original.wayscriber" );
        await CreateCheckpointAsync( directory, original );
        var bytes = File.ReadAllBytes( original );
        using var lease = locked ? SessionStore.TryAcquireOwnership( original ) : null;
        if ( locked )
        {
            Assert.NotNull( lease );
        }

        var folder = Directory.CreateDirectory( directory.File( "sessions" ) ).FullName;
        var destination = Path.Combine( folder, "Other.wayscriber" );
        using var store = new SessionStore( destination );
        using var saved = store.Save( Session.Create( "Other" ), 0 ).Value;
        var occupied = File.ReadAllBytes( destination );

        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = destination };
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        var before = session.Snapshot;

        if ( dialog )
        {
            await panel.SaveDrawingAsync( saveAs: true );
        }
        else
        {
            await SessionActionTests.Request( session, panel, SessionFileAction.SaveAs, "Other" );
        }

        IPreviewRecoveryHost host = panel;
        var notice = dialog ? panel.DisplayStatus : session.Controller.State.Notices.Text;

        Assert.Contains( nameof( SessionOperationError.DestinationExists ), notice, StringComparison.Ordinal );
        Assert.Equal( original, host.SessionFiles.ActivePath );
        Assert.Equal( original, host.DrawingPath );
        Assert.True( host.SessionFiles.IsRecoveredNamed );
        Assert.True( session.HasChanges );
        Assert.Same( before, session.Snapshot );
        Assert.Equal( destination, Assert.Single( Directory.GetFiles( folder, "*.wayscriber" ) ) );
        Assert.Equal( occupied, File.ReadAllBytes( destination ) );
        Assert.Equal( bytes, File.ReadAllBytes( original ) );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task SaveAsCannotUpdateTheActiveFileInPlace( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var original = directory.File( "Original.wayscriber" );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = original };
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        session.AddTestScene( );
        await panel.SaveDrawingAsync( );
        var bytes = File.ReadAllBytes( original );
        session.SetPassthrough( false );
        session.AddTestScene( );

        await panel.SaveDrawingAsync( saveAs: true );

        Assert.Contains( nameof( SessionOperationError.DestinationExists ), panel.DisplayStatus, StringComparison.Ordinal );
        Assert.True( session.HasChanges );
        Assert.Equal( bytes, File.ReadAllBytes( original ) );

        await panel.SaveDrawingAsync( );

        Assert.False( session.HasChanges );
        AssertSavedShapes( original, session.Snapshot );
        await panel.CloseRecoveryAsync( );
    }

    private static IDisposable? HoldOrMoveSource( PreviewTemporaryDirectory directory, string parent, string original, bool missing )
    {
        if ( missing )
        {
            Directory.Move( parent, directory.File( "moved" ) );

            return null;
        }

        var lease = SessionStore.TryAcquireOwnership( original );
        Assert.NotNull( lease );

        return lease;
    }

    private static void AssertOriginalUnchanged( string parent, string original, bool missing, byte[] bytes )
    {
        if ( missing )
        {
            Assert.False( Directory.Exists( parent ) );
        }
        else
        {
            Assert.Equal( bytes, File.ReadAllBytes( original ) );
        }
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task RecoveredImageMovesWithItsDrawingAndNamedSiblingFolder( bool occupied )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var original = directory.File( "Original.wayscriber" );
        var image = await CheckpointWithImageAsync( directory, original );
        var bytes = File.ReadAllBytes( original );
        if ( !occupied )
        {
            File.Move( original, directory.File( "Previous.wayscriber" ) );
            Directory.Move( directory.File( "Original.assets" ), directory.File( "Previous.assets" ) );
        }

        string path;
        using ( var session = new PreviewSession( ) )
        {
            using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
            await panel.InitializeRecoveryAsync( );

            await panel.SaveDrawingAsync( );

            Assert.False( session.HasChanges );
            path = (( IPreviewRecoveryHost ) panel).SessionFiles.ActivePath;
            Assert.Equal( occupied, path != original );
            AssertSavedImage( path, image );
            await panel.CloseRecoveryAsync( );
        }

        var moved = Directory.CreateDirectory( directory.File( "moved" ) ).FullName;
        var destination = Path.Combine( moved, Path.GetFileName( path ) );
        File.Move( path, destination );
        Directory.Move( Path.ChangeExtension( path, ".assets" ), Path.ChangeExtension( destination, ".assets" ) );

        AssertSavedImage( destination, image );
        if ( occupied )
        {
            Assert.Equal( bytes, File.ReadAllBytes( original ) );
        }
    }

    private static async Task<byte[]> CheckpointWithImageAsync( PreviewTemporaryDirectory directory, string path )
    {
        using var source = new PreviewSession( );
        ImageFeatureTests.ImportScene( source );
        var image = Assert.Single( source.ImageAssets ).Value;
        source.AddTestScene( );
        using var writer = new SessionStore( path );
        using var saved = writer.Save( source.Snapshot, 0, source.ImageAssets ).Value;
        Assert.NotNull( saved );
        source.AddTestScene( );
        Assert.Equal( 2, source.Snapshot.Document.Active.Shapes.Length );

        await using var recovery = PreviewRecoveryStore.Open( directory.Root );
        recovery.Load( );
        await recovery.SaveAsync( new( 1, source.Snapshot, path, true ) { Retained = saved } );

        return image;
    }

    private static void AssertSavedImage( string path, byte[] image )
    {
        using var store = new SessionStore( path );
        using var saved = store.Load( ).Value;

        Assert.NotNull( saved );
        Assert.Equal( 2, saved.Session.Document.Active.Shapes.Length );
        Assert.Equal( Path.ChangeExtension( Path.GetFileName( path ), ".assets" ), saved.AssetsDir );

        using var pixels = new MemoryStream( );
        Assert.Single( saved.RetainedAssets ).Value.CopyTo( pixels, TestContext.Current.CancellationToken );

        Assert.Equal( image, pixels.ToArray( ) );
    }
}
