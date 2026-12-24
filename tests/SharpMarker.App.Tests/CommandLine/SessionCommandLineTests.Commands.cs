using System.Runtime.Versioning;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class CommandLineTests
{
    [Fact]
    public async Task MissingSessionInfoIsScriptableAndCreatesNothing( )
    {
        var result = await Run( "--session-info" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Empty( result.Error );
        Assert.Contains( "Session file: " + _paths.DefaultSession, result.Output );
        Assert.Contains( "Status: NotFound", result.Output );
        Assert.Contains( "Backup status: NotFound", result.Output );
        Assert.False( Directory.Exists( _paths.StateDirectory ) );
    }

    [Fact]
    public async Task SessionInfoSummarizesTheNewerBackupWithoutPublishingOrMovingEitherRoot( )
    {
        var session = SavedDrawing( );
        SaveSession( _paths.DefaultSession, session );
        var newer = session with { Info = session.Info with { Name = "Backup latest" } };
        var backup = SessionCodec.Encode( newer, 5, "default.assets", DateTimeOffset.UtcNow );
        File.WriteAllBytes( _paths.DefaultSession + ".bak", backup );
        var primary = File.ReadAllBytes( _paths.DefaultSession );

        var result = await Run( "--session-info" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "Summary source: backup", result.Output );
        Assert.Contains( "Revision: 5", result.Output );
        Assert.Contains( "Name: Backup latest", result.Output );
        Assert.Equal( primary, File.ReadAllBytes( _paths.DefaultSession ) );
        Assert.Equal( backup, File.ReadAllBytes( _paths.DefaultSession + ".bak" ) );
    }

    [Theory]
    [InlineData( "--clear-session" )]
    [InlineData( "--clear-tool-state" )]
    public async Task ClearingAMissingSessionIsASuccessfulNoOp( string command )
    {
        var result = await Run( command );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "No session file present.", result.Output );
        Assert.False( File.Exists( _paths.DefaultSession ) );
        Assert.Empty( Directory.GetFiles( _paths.StateDirectory, "*.wayscriber" ) );
    }

    [Fact]
    public async Task ClearRetainsImageBytesAlongsideTheRecoverableSession( )
    {
        var bytes = ScenePngBuilder.Padded( 256, 1 );
        var id = new AssetId( Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( bytes ) ) );
        var imported = ImageSceneEdits.Import( SavedDrawing( ), new( id, "image/png", 1, 1, bytes.Length ), "Picture",
            SharpMarker.Domain.Kinds.KindCatalog.Create( ) );

        Assert.True( imported.Success );
        SaveSession( _paths.DefaultSession, imported.Value, new Dictionary<AssetId, byte[]> { [id] = bytes } );

        var result = await Run( "--clear-session" );

        Assert.Equal( 0, result.ExitCode );
        var recovery = Assert.Single( Directory.GetFiles( _paths.StateDirectory, "*.recovery-*.wayscriber" ) );
        using var store = new SessionStore( recovery );
        using var restored = store.Load( ).Value;

        Assert.NotNull( restored );
        Assert.Equal( id, Assert.IsType<ImageBackground>( restored.Session.Document.Active.Background )
            .Asset );

        Assert.Equal( bytes, File.ReadAllBytes( Path.Combine( _paths.StateDirectory, restored.AssetsDir, id.Sha256Hex ) ) );
        Assert.Equal( 1, restored.Session.Histories.Values.Sum( history => history.Undo.Length ) );
        Assert.False( Directory.Exists( Path.Combine( _paths.StateDirectory, "default.assets" ) ) );
    }

    [Fact]
    public async Task ClearReportsIncompleteCleanupAndPreservesUnfamiliarFilesAndTheSource( )
    {
        SaveSession( _paths.DefaultSession, SavedDrawing( ) );
        var before = File.ReadAllBytes( _paths.DefaultSession );
        var unfamiliar = Path.Combine( _paths.StateDirectory, "default.assets", "unfamiliar" );
        File.WriteAllText( unfamiliar, "keep" );

        var result = await Run( "--clear-session" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "cleanup pending", result.Error );
        Assert.Equal( before, File.ReadAllBytes( _paths.DefaultSession ) );
        Assert.Equal( "keep", File.ReadAllText( unfamiliar ) );
        Assert.Single( Directory.GetFiles( _paths.StateDirectory, "*.recovery-*.wayscriber" ) );
    }

    [Fact]
    public async Task PartialCleanupFailureReportsTheDurableRecoveryWithoutClaimingTheSourceStillExists( )
    {
        SaveSession( _paths.DefaultSession, SavedDrawing( ) );
        var assets = Path.Combine( _paths.StateDirectory, "default.assets" );
        File.SetUnixFileMode( assets, UnixFileMode.UserRead | UnixFileMode.UserExecute );
        try
        {
            var result = await Run( "--clear-session" );

            Assert.Equal( 1, result.ExitCode );
            Assert.Contains( "check remaining source artifacts", result.Error );
            Assert.False( File.Exists( _paths.DefaultSession ) );
            var recovery = Assert.Single( Directory.GetFiles( _paths.StateDirectory, "*.recovery-*.wayscriber" ) );
            Assert.Contains( "Recovery file: " + recovery, result.Error );
            using var store = new SessionStore( recovery );
            using var restored = store.Load( ).Value;

            Assert.NotNull( restored );
            Assert.Single( restored.Session.Document.Active.Shapes );
        }
        finally
        {
            File.SetUnixFileMode( assets, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    [Fact]
    public async Task ARecoveryPublicationFailurePreservesTheSourceAndReportsThatNoCopyWasPublished( )
    {
        var parent = Directory.CreateDirectory( Path.Combine( Profile( "HOME" ), "readonly" ) ).FullName;

        var target = Path.Combine( parent, "lecture.wayscriber" );
        SaveSession( target, SavedDrawing( ) );
        var before = File.ReadAllBytes( target );
        using ( var store = new SessionStore( target ) )
        {
            using var lease = store.TryAcquireOwnership( );
            Assert.NotNull( lease );
        }

        File.SetUnixFileMode( parent, UnixFileMode.UserRead | UnixFileMode.UserExecute );
        try
        {
            var result = await Run( "--clear-session", "--session", target );

            Assert.Equal( 1, result.ExitCode );
            Assert.Contains( "No recovery file was published.", result.Error );
            Assert.Equal( before, File.ReadAllBytes( target ) );
            Assert.Empty( Directory.GetFiles( parent, "*.recovery-*.wayscriber" ) );
        }
        finally
        {
            File.SetUnixFileMode( parent, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    [Fact]
    public async Task RenameRefusesASessionOutsideTheCatalogue( )
    {
        SaveSession( _paths.DefaultSession, SavedDrawing( ) );
        var before = File.ReadAllBytes( _paths.DefaultSession );

        var result = await Run( "--rename-session=Meeting", "--session", _paths.DefaultSession );

        Assert.Equal( 3, result.ExitCode );
        Assert.Contains( "not renamed", result.Error );
        Assert.Equal( before, File.ReadAllBytes( _paths.DefaultSession ) );
        Assert.False( File.Exists( _paths.Catalogue ) );
    }

    [Fact]
    public async Task SessionInfoDescribesBoardsPagesAndHistoryBesideARunningDaemonWithoutChangingFiles( )
    {
        var session = SavedDrawing( );
        SaveSession( _paths.DefaultSession, session );
        using var daemon = DaemonInstance.TryAcquire( _paths.StateDirectory, daemon: true );
        Assert.NotNull( daemon );
        var before = File.ReadAllBytes( _paths.DefaultSession );
        var files = Directory
            .GetFiles( _paths.StateDirectory, "*", SearchOption.AllDirectories )
            .Order( )
            .ToArray( );

        var result = await Run( "--session-info" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "Schema: 2", result.Output );
        Assert.Contains( "Boards: 3", result.Output );
        Assert.Contains( "Pages: 1", result.Output );
        Assert.Contains( "Shapes: 1", result.Output );
        Assert.Contains( "Undo: 1", result.Output );
        Assert.Contains( "Redo: 0", result.Output );
        Assert.Contains( "Board: Whiteboard | Pages: 0", result.Output );
        Assert.Equal( before, File.ReadAllBytes( _paths.DefaultSession ) );
        Assert.Equal( files, Directory
            .GetFiles( _paths.StateDirectory, "*", SearchOption.AllDirectories )
            .Order( ) );
    }

    [Fact]
    public async Task SessionFileAliasAndSelectedConfigResolveTheSamePrivateTarget( )
    {
        var target = Path.Combine( Profile( "HOME" ), "selected.wayscriber" );
        SaveSession( target, SavedDrawing( ) );
        var config = Path.Combine( Profile( "HOME" ), "selected.json" );
        WriteConfig( config, "{\"schemaVersion\":1,\"session\":{\"path\":\"~/selected.wayscriber\"}}" );

        var selected = await Run( "--session-info", "--config=~/selected.json" );
        var alias = await Run( "--session-info", "--session-file=~/selected.wayscriber" );
        var existing = await Run( "--session-info", "--session", target );

        Assert.Equal( 0, selected.ExitCode );
        Assert.Equal( 0, alias.ExitCode );
        Assert.Equal( 0, existing.ExitCode );
        Assert.Equal( existing.Output, alias.Output );
        Assert.Equal( existing.Output, selected.Output );
        Assert.False( File.Exists( _paths.DefaultSession ) );
    }

    [Fact]
    public async Task ClearKeepsARestorableDrawingAndHistoryAndAllowsAFreshSessionAtTheOriginalTarget( )
    {
        var original = SavedDrawing( );
        SaveSession( _paths.DefaultSession, original );
        using ( var store = new SessionStore( _paths.DefaultSession ) )
        {
            using var previous = store.Load( ).Value!;

            using var saved = store.Save( original, previous.Revision ).Value;

            Assert.NotNull( saved );
        }

        var result = await Run( "--clear-session" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "Session file: " + _paths.DefaultSession, result.Output );
        var recovery = Assert.Single( Directory.GetFiles( _paths.StateDirectory, "*.recovery-*.wayscriber" ) );
        Assert.Contains( "Recovery file: " + recovery, result.Output );
        Assert.False( File.Exists( _paths.DefaultSession ) );
        Assert.False( File.Exists( _paths.DefaultSession + ".bak" ) );
        using var backupStore = new SessionStore( recovery );
        using var restored = backupStore.Load( ).Value;

        Assert.NotNull( restored );
        Assert.Single( restored.Session.Document.Active.Shapes );
        Assert.Single( restored.Session.Histories[restored.Session.Document.ActiveScene].Undo );
        using var fresh = new SessionStore( _paths.DefaultSession );
        using var created = fresh.Save( Session.Create( ), 0 ).Value;

        Assert.NotNull( created );
        Assert.NotEqual( original.Info.Id, created.Session.Info.Id );
    }

    [Theory]
    [InlineData( "--clear-session", true )]
    [InlineData( "--clear-session", false )]
    [InlineData( "--clear-tool-state", true )]
    [InlineData( "--rename-session", true )]
    public async Task SessionMutationRefusesAProfileHolderAndPreservesTheSavedRoot( string command, bool daemon )
    {
        SaveSession( _paths.DefaultSession, SavedDrawing( ) );
        var before = File.ReadAllBytes( _paths.DefaultSession );
        using var holder = DaemonInstance.TryAcquire( _paths.StateDirectory, daemon );
        Assert.NotNull( holder );
        var arguments = command == "--rename-session" ? new[] { command, "Meeting", "--session", _paths.DefaultSession } : [command];

        var result = await Run( arguments );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "already running", result.Error );
        Assert.Equal( before, File.ReadAllBytes( _paths.DefaultSession ) );
        Assert.Empty( Directory.GetFiles( _paths.StateDirectory, "*.recovery-*.wayscriber" ) );
    }

    [Theory]
    [InlineData( "--clear-session" )]
    [InlineData( "--clear-tool-state" )]
    public async Task SessionMutationRefusesAWriterLockWithoutChangingTheRoot( string command )
    {
        SaveSession( _paths.DefaultSession, SavedDrawing( ) );
        var before = File.ReadAllBytes( _paths.DefaultSession );
        using var held = NativeFiles.TryLock( _paths.DefaultSession + ".lock" );
        Assert.NotNull( held );

        var result = await Run( command );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "Locked", result.Error );
        Assert.Equal( before, File.ReadAllBytes( _paths.DefaultSession ) );
    }

    [Theory]
    [InlineData( "--clear-session" )]
    [InlineData( "--clear-tool-state" )]
    public async Task ASessionOwnerInAnotherProfilePreventsOfflineMutation( string command )
    {
        SaveSession( _paths.DefaultSession, SavedDrawing( ) );
        var before = File.ReadAllBytes( _paths.DefaultSession );
        using var completions = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var liveSession = new SessionPersistence( _paths.DefaultSession, TimeProvider.System, result => completions.Post( result ) );
        liveSession.Restore( load: false );

        var result = await Run( command );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "session is active in another", result.Error );
        Assert.Equal( before, File.ReadAllBytes( _paths.DefaultSession ) );
        Assert.Empty( Directory.GetFiles( _paths.StateDirectory, "*.recovery-*.wayscriber" ) );
    }

    [Theory]
    [InlineData( "--session-info" )]
    [InlineData( "--clear-session" )]
    [InlineData( "--clear-tool-state" )]
    public async Task CorruptRootsAreReportedWithoutRecoverySideEffects( string command )
    {
        SaveSession( _paths.DefaultSession, SavedDrawing( ) );
        File.Copy( _paths.DefaultSession, _paths.DefaultSession + ".bak" );
        File.WriteAllText( _paths.DefaultSession, "broken root" );
        var backup = File.ReadAllBytes( _paths.DefaultSession + ".bak" );

        var result = await Run( command );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "InvalidJson", result.Output + result.Error );
        Assert.Equal( "broken root", File.ReadAllText( _paths.DefaultSession ) );
        Assert.Equal( backup, File.ReadAllBytes( _paths.DefaultSession + ".bak" ) );
        Assert.Empty( Directory.GetFiles( _paths.StateDirectory, "*.damaged-*" ) );
    }

    [Theory]
    [InlineData( "{ not json", "--clear-session" )]
    [InlineData( "{ not json", "--clear-tool-state" )]
    [InlineData( "{ not json", "--rename-session" )]
    [InlineData( "{\"schemaVersion\":1,\"session\":{\"path\":15}}", "--clear-session" )]
    [InlineData( "{\"schemaVersion\":1,\"session\":{\"path\":15}}", "--clear-tool-state" )]
    [InlineData( "{\"schemaVersion\":1,\"session\":{\"path\":15}}", "--rename-session" )]
    public async Task InvalidConfigurationCannotRetargetADestructiveCommandToTheDefaultSession( string config, string command )
    {
        SaveSession( _paths.DefaultSession, SavedDrawing( ) );
        var before = File.ReadAllBytes( _paths.DefaultSession );
        WriteConfig( _paths.Config, config );

        var result = await Run( command == "--rename-session" ? [command, "New label", "--session", _paths.DefaultSession] : [command] );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "refusing to select a fallback session target", result.Error );
        Assert.Equal( before, File.ReadAllBytes( _paths.DefaultSession ) );
    }
}
