using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using static SharpMarker.Desktop.Tests.WindowsSessionFixture;

namespace SharpMarker.Desktop.Tests;

/// <summary>A default session file that Windows Settings moves away from the profile.</summary>
public sealed class WindowsCustomSessionPathTests
{
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task AChangedDefaultRestoresItsOwnRootAndImportsLegacyCheckpointWithImages( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        using var destinations = new PreviewTemporaryDirectory( );
        var first = destinations.File( "First.wayscriber" );
        var second = destinations.File( "Second.wayscriber" );
        var (drawing, images) = SessionAssetTests.ImageDrawing( );
        SaveDrawing( first, drawing, images );
        var before = File.ReadAllBytes( first );
        var image = Assert.Single( images );
        var imagePath = destinations.File( Path.Combine( "First.assets", image.Key.Sha256Hex ) );
        using var saved = new PreviewSession( );
        saved.AddTestScene( );
        SaveDrawing( second, saved.Snapshot );

        var checkpoints = Path.Combine( directory.Root, "recovery-sessions" );
        Directory.CreateDirectory( checkpoints );
        var checkpointPath = Path.Combine( checkpoints, $"{drawing.Info.Id:N}-1.{PreviewSessionFileNames.Extension}" );
        using ( var store = new SessionStore( checkpointPath ) )
        {
            var result = store.Save( drawing, 0, images.ToImmutableDictionary( ) );
            Assert.True( result.Success );
            result.Value!.Dispose( );
        }

        var snapshot = new PreviewRecoverySnapshot( 1, drawing, first, HasChanges: true ) { IsDefault = true };
        var encoded = PreviewRecoveryCodec.Encode( snapshot );
        File.WriteAllBytes( directory.File( LegacyCheckpointImporter.PrimaryFile ), encoded );
        File.WriteAllBytes( directory.File( LegacyCheckpointImporter.BackupFile ), encoded );

        SaveConfiguration( directory, new( ) { Path = second } );
        for ( var attempt = 0; attempt < 2; attempt++ )
        {
            using var session = new PreviewSession( );
            using var panel = Panel( directory, session );
            await panel.InitializeRecoveryAsync( );
            Assert.Equal( saved.Snapshot.Info.Id, session.Snapshot.Info.Id );
            Assert.Single( session.Snapshot.Document.Active.Shapes );
            Assert.Contains( "Second.wayscriber", panel.DrawingStatus );
            var sessionsDir = AppPaths.ForProfile( directory.Root ).SessionsDirectory;
            var archivePath = Assert.Single( Directory.GetFiles( sessionsDir, "*.recovery-*.wayscriber" ) );
            using var archive = new SessionStore( archivePath );
            using var restored = archive.ReadVerified( ).Value;
            Assert.NotNull( restored );
            var retained = Assert.Single( restored.RetainedAssets );
            using var pixels = new MemoryStream( );
            retained.Value.CopyTo( pixels, TestContext.Current.CancellationToken );
            Assert.Equal( image.Value, pixels.ToArray( ) );
            Assert.Equal( before, File.ReadAllBytes( first ) );
            Assert.Equal( image.Value, File.ReadAllBytes( imagePath ) );
            Assert.True( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task DefaultPathChangesTakeEffectOnlyOnRestartAndSilentQuitSavesToOldDefault( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        using var destinations = new PreviewTemporaryDirectory( );
        var builtin = AppPaths.ForProfile( directory.Root ).DefaultSession;
        var overrides = destinations.File( "Working.wayscriber" );
        using var saved = new PreviewSession( );
        saved.AddTestScene( );
        SaveDrawing( builtin, saved.Snapshot );
        var builtinBefore = File.ReadAllBytes( builtin );

        SaveConfiguration( directory, new( ) { Path = overrides } );
        using ( var session = new PreviewSession( ) )
        {
            using var panel = Panel( directory, session );
            await panel.InitializeRecoveryAsync( );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );

            SaveConfiguration( directory, new( ) );
            await panel.ReloadProfileAsync( );

            await PreviewTestDispatcher.WaitUntilAsync( ( ) => session.Preferences.Authored.Session.Path is null, "the built-in session setting" );

            session.AddTestScene( );
            await panel.RequestQuitAsync( );
        }

        Assert.True( File.Exists( overrides ) );
        using ( var oldStore = new SessionStore( overrides ) )
        {
            using var oldSaved = oldStore.ReadVerified( ).Value;
            Assert.NotNull( oldSaved );
            Assert.Single( oldSaved.Session.Document.Active.Shapes );
        }

        Assert.Equal( builtinBefore, File.ReadAllBytes( builtin ) );

        using var reopened = new PreviewSession( );
        using var restart = Panel( directory, reopened );
        await restart.InitializeRecoveryAsync( );
        Assert.Equal( saved.Snapshot.Info.Id, reopened.Snapshot.Info.Id );
        await restart.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task UnreadableDefaultBlocksManualAndDialogSavesAndRetainsLiveEdits( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var paths = AppPaths.ForProfile( directory.Root );
        var custom = directory.File( "Working.wayscriber" );
        SaveConfiguration( directory, new( ) { Path = custom } );
        SaveDrawing( custom, Session.Create( ) );
        SaveDrawing( paths.DefaultSession, Session.Create( ) );
        var customBefore = File.ReadAllBytes( custom );
        var builtinBefore = File.ReadAllBytes( paths.DefaultSession );

        using var session = new PreviewSession( );
        using var panel = Panel( directory, session, new SessionFeatureTests.SessionDialogs { SavePath = custom } );
        try
        {
            using ( var configLock = new FileStream( paths.Config, FileMode.Open, FileAccess.ReadWrite, FileShare.None ) )
            {
                await panel.InitializeRecoveryAsync( );
                session.AddTestScene( );
                session.Execute( CommandNames.SaveSession );
                await panel.SessionWork;
                await panel.SaveDrawingAsync( saveAs: true );
                Assert.Equal( customBefore, File.ReadAllBytes( custom ) );
                Assert.Equal( builtinBefore, File.ReadAllBytes( paths.DefaultSession ) );
                Assert.Equal( 2, Directory.GetFiles( directory.Root, "*.wayscriber" ).Length );
            }

            var live = session.Snapshot.Info.Id;
            await panel.ReloadProfileAsync( );
            await WaitForRecoveryAsync( panel, session );

            Assert.Equal( live, session.Snapshot.Info.Id );
            Assert.Single( session.Snapshot.Document.Active.Shapes );
            Assert.True( session.HasChanges );
            Assert.Equal( customBefore, File.ReadAllBytes( custom ) );
            Assert.Equal( builtinBefore, File.ReadAllBytes( paths.DefaultSession ) );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task AReappearingDefaultFolderResumesRecoveryWithoutReloadingSettingsManually( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var parent = directory.File( "Unavailable" );
        var custom = Path.Combine( parent, "Working.wayscriber" );
        SaveConfiguration( directory, new( ) { Path = custom } );
        using var session = new PreviewSession( );
        using var panel = Panel( directory, session );
        try
        {
            await panel.InitializeRecoveryAsync( );
            session.AddTestScene( );
            var live = session.Snapshot.Info.Id;
            Directory.CreateDirectory( parent );
            SaveDrawing( custom, Session.Create( ) );
            var previous = File.ReadAllBytes( custom );

            await WaitForRecoveryAsync( panel, session );

            Assert.Contains( "Working.wayscriber", panel.DrawingStatus );
            Assert.Single( session.Snapshot.Document.Active.Shapes );
            Assert.Equal( live, session.Snapshot.Info.Id );
            Assert.Equal( previous, File.ReadAllBytes( custom ) );
            Assert.False( File.Exists( AppPaths.ForProfile( directory.Root ).DefaultSession ) );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [Fact]
    [Trait( "Category", "Windows" )]
    public void ResolvesExpandedLocationsAndRejectsUnsupportedPaths( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var profile = AppPaths.ForProfile( directory.Root );
        var configured = WindowsSessionPath.Resolve( profile, "~/Drawing.wayscriber", home: directory.Root );
        Assert.Equal( directory.File( "Drawing.wayscriber" ), configured, ignoreCase: true );
        Assert.Equal( Path.Combine( Path.GetTempPath( ), "Drawing.wayscriber" ),
            WindowsSessionPath.Resolve( profile, "%TEMP%\\Drawing.wayscriber" ), ignoreCase: true );
        Assert.Equal( profile.DefaultSession, WindowsSessionPath.Resolve( profile, "" ), ignoreCase: true );
        Assert.Throws<ArgumentException>( ( ) => WindowsSessionPath.Resolve( profile, "Drawing.wayscriber" ) );
        Assert.Throws<ArgumentException>( ( ) => WindowsSessionPath.Resolve( profile, @"C:Drawing.wayscriber" ) );
        Assert.Throws<IOException>( ( ) => WindowsSessionPath.Resolve( profile, @"\\server\share\Drawing.wayscriber" ) );
        Assert.Throws<IOException>( ( ) => WindowsSessionPath.Resolve( profile, directory.File( "NUL.wayscriber" ) ) );
        Assert.ThrowsAny<IOException>( ( ) => WindowsSessionPath.Resolve( profile, directory.File( "Missing/Draw.wayscriber" ) ) );
        Assert.Throws<ArgumentException>( ( ) => WindowsSessionPath.Resolve( profile, directory.File( ".wayscriber" ) ) );
        Directory.CreateDirectory( configured );
        Assert.Throws<IOException>( ( ) => WindowsSessionPath.Resolve( profile, configured ) );
    }
}
