namespace SharpMarker.Config.Tests;

public sealed class DesktopEntriesTests
{
    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void TheUsersEntryWinsAndAPackagesEntryIsFoundOnTheDataPath( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-desktop-entries-" );
        try
        {
            var user = Path.Combine( root.FullName, "home", "applications", "wayscriber.desktop" );
            var packaged = Path.Combine( root.FullName, "second", "applications", "wayscriber.desktop" );
            Directory.CreateDirectory( Path.GetDirectoryName( packaged )! );
            File.WriteAllText( packaged, "" );
            var value = $"relative:{Path.Combine( root.FullName, "first" )}:{Path.Combine( root.FullName, "second" )}";
            var dataDirectories = DesktopEntries.DataDirectories( value );

            Assert.Equal( packaged, DesktopEntries.Find( user, dataDirectories ) );

            Directory.CreateDirectory( Path.GetDirectoryName( user )! );
            File.WriteAllText( user, "" );

            Assert.Equal( user, DesktopEntries.Find( user, dataDirectories ) );
            Assert.Null( DesktopEntries.Find( Path.Combine( root.FullName, "other.desktop" ), dataDirectories ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AnUnsetDataPathIsTheXdgDefaultAndRelativeDirectoriesAreIgnored( )
    {
        var unset = DesktopEntries.DataDirectories( null );
        var empty = DesktopEntries.DataDirectories( " " );
        var given = DesktopEntries.DataDirectories( "relative/share:/opt/share::/usr/share" );

        Assert.Equal( ["/usr/local/share/", "/usr/share/"], unset );
        Assert.Equal( unset, empty );
        Assert.Equal( ["/opt/share", "/usr/share"], given );
    }

    /// <summary>A profile made for given folders never finds a package installed on the machine, so tests and hosts stay on their own.</summary>
    [Fact]
    public void AProfileForGivenFoldersSearchesOnlyTheDataDirectoriesItIsGiven( )
    {
        var root = Path.Combine( Path.GetTempPath( ), "sm-profile" );

        var given = new AppPaths( root, root, root, root );
        var hosted = AppPaths.ForProfile( root );
        var packaged = new AppPaths( root, root, root, root, ["/opt/share"] );

        Assert.Empty( given.DataDirectories );
        Assert.Empty( hosted.DataDirectories );
        Assert.Equal( ["/opt/share"], packaged.DataDirectories );
    }
}
