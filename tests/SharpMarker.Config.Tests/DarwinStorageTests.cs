using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed class DarwinStorageTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-darwin-storage-" ).FullName;

    [Fact]
    public void DarwinDescriptorsVerifyIdentityAndRefuseLinksDirectoriesAndOversizedReads( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "Darwin ABI regression." );
        var path = Path.Combine( _root, "file" );
        File.WriteAllBytes( path, [1, 2, 3] );
        using var handle = NativeFiles.OpenRegular( path );
        var identity = NativeFiles.Identity( handle );
        Assert.NotNull( identity );
        Assert.True( identity.Value.CanTrust );
        Assert.Equal( identity, NativeFiles.Identity( path ) );
        Assert.Equal( new byte[] { 1, 2, 3 }, NativeFiles.ReadRegular( path, 3 ) );
        Assert.Throws<FileTooLargeException>( ( ) => NativeFiles.ReadRegular( path, 2 ) );

        var link = Path.Combine( _root, "link" );
        File.CreateSymbolicLink( link, path );
        Assert.True( NativeFiles.Exists( link ) );
        Assert.False( NativeFiles.IsRegularFile( link ) );
        Assert.ThrowsAny<IOException>( ( ) => NativeFiles.OpenRegular( link ) );
        Assert.ThrowsAny<IOException>( ( ) => NativeFiles.ReadRegular( _root, 3 ) );

        FileOperations.Durable.Publish( path, new byte[] { 4, 5, 6 } );
        Assert.NotEqual( identity, NativeFiles.Identity( path ) );
        Assert.Equal( identity.Value.Inode, NativeFiles.Identity( handle )!.Value.Inode );
        Span<byte> retained = stackalloc byte[3];
        Assert.Equal( 3, NativeFiles.ReadAt( handle, retained, 0 ) );
        Assert.Equal( new byte[] { 1, 2, 3 }, retained.ToArray( ) );
    }

    [Fact]
    public void DarwinFlockContendsAndReleaseIsIdempotent( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "Darwin ABI regression." );
        var path = Path.Combine( _root, "file.lock" );
        var first = NativeFiles.TryLock( path );
        Assert.NotNull( first );
        try
        {
            Assert.True( NativeFiles.IsLocked( path ) );
            Assert.Null( NativeFiles.TryLock( path ) );
        }
        finally
        {
            first.Dispose( );
        }

        Assert.False( NativeFiles.IsLocked( path ) );
        using var second = NativeFiles.TryLock( path );
        Assert.NotNull( second );
        first.Dispose( );
        Assert.True( NativeFiles.IsLocked( path ) );
    }

    [Fact]
    public void DarwinStoresRoundTripAndRefuseConcurrentChanges( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "Darwin ABI regression." );
        var paths = new AppPaths( _root, _root, _root, _root );
        var store = new ConfigurationStore( paths );
        var initial = store.Load( );
        Assert.Null( initial.ReadPath );
        Assert.True( store.Save( new( ) ).Success );
        var observed = store.Load( );
        var other = new ConfigurationStore( paths );
        other.Load( );
        Assert.True( other.Save( new( ) { Toolbar = new( ) { RememberState = false } } ).Success );
        Assert.Equal( SettingsError.Conflict, store.Save( observed.Config, observed.Version ).Error );

        var ui = new UiPreferencesStore( paths, new( ) );
        ui.Load( );
        Assert.True( ui.Save( new( ) { Layout = ToolbarLayout.Advanced } ).Success );
        Assert.Equal( ToolbarLayout.Advanced, new UiPreferencesStore( paths, new( ) ).Load( ).Toolbar.Layout );

        var onboarding = new OnboardingStore( paths.Onboarding );
        onboarding.Load( existingProfile: true );
        Assert.True( onboarding.Save( new( ) { Tour = TourProgress.Skipped } ).Success );
        Assert.Equal( TourProgress.Skipped, new OnboardingStore( paths.Onboarding ).Load( false ).Tour );
        NativeFiles.FlushDirectory( Path.GetDirectoryName( paths.Config )! );
    }

    [Fact]
    public void DarwinConfigRefusesItsAuthoredLinkAndPreservesItsTarget( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "Darwin ABI regression." );
        if ( !OperatingSystem.IsMacOS( ) )
        {
            return;
        }

        var paths = AppPaths.ForProfile( _root );
        var target = Path.Combine( _root, "authored.json" );
        File.WriteAllText( target, """{"toolbar":{"rememberState":true}}""" );
        File.SetUnixFileMode( target, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead );
        File.CreateSymbolicLink( paths.Config, target );
        var config = new ConfigurationStore( paths );
        var read = config.Load( );
        Assert.Null( read.ReadPath );
        Assert.True( read.HasFileError );

        Assert.False( config.Save( read.Config with { Toolbar = read.Config.Toolbar with { RememberState = false } } ).Success );

        Assert.Equal( target, new FileInfo( paths.Config ).LinkTarget );
        Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead, File.GetUnixFileMode( target ) );
        Assert.Empty( Directory.GetFiles( _root, "config.json.*.bak" ) );
        Assert.Equal( """{"toolbar":{"rememberState":true}}""", File.ReadAllText( target ) );
    }

    [Fact]
    public void DarwinUiAndLockLinksNeverReplaceOrLockTheirTargets( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "Darwin ABI regression." );
        var paths = AppPaths.ForProfile( _root );
        var target = Path.Combine( _root, "untouched" );
        File.WriteAllText( target, "untouched" );
        File.CreateSymbolicLink( paths.Ui, target );
        var ui = new UiPreferencesStore( paths, new( ) );
        Assert.Equal( SettingsError.SymbolicLink, ui.Load( ).Error );
        Assert.Equal( SettingsError.SymbolicLink, ui.Save( new( ) ).Error );
        File.CreateSymbolicLink( paths.Config + ".lock", target );
        var config = new ConfigurationStore( paths );
        config.Load( );
        Assert.Equal( SettingsError.Io, config.Save( new( ) ).Error );
        Assert.Equal( "untouched", File.ReadAllText( target ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
