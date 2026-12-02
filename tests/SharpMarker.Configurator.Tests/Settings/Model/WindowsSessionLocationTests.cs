using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The Windows preview's session location check runs without a window: an unchanged location is not checked, and a changed one must be a
/// file the preview admits before anything else is asked of it.
/// </summary>
public sealed class WindowsSessionLocationTests
{
    [Fact]
    public async Task AnUnchangedLocationIsNotChecked( )
    {
        await WithDocument( document =>
        {
            Assert.Same( Task.CompletedTask, WindowsSessionLocation.ValidateAsync( document ) );

            return Task.CompletedTask;
        } );
    }

    [Fact]
    public async Task AChangedLocationMustBeAFullyQualifiedSessionFile( )
    {
        await WithDocument( async document =>
        {
            document.Update( config => config with { Session = config.Session with { Path = "relative.wayscriber" } } );

            await Assert.ThrowsAsync<ArgumentException>( ( ) => WindowsSessionLocation.ValidateAsync( document ) );
        } );
    }

    /// <summary>
    /// The preview keeps the live lease of the session file it started with until it restarts. Going back to that file after saving another
    /// location is not refused as if another instance held it: its live lease is not checked, though the file must still be free to write.
    /// </summary>
    [Fact]
    public void TheRunningPreviewsOwnSessionFileIsNotCheckedForItsLiveLease( )
    {
        WithProfile( ( paths, folder ) =>
        {
            var started = WindowsSessionPath.Resolve( paths, null );
            var chosen = Path.Combine( folder, "Working.wayscriber" );

            Assert.Equal( (started, false), Checked( paths, draft: null, saved: chosen, ownerSession: started ) );
            Assert.Equal( (started, false), Checked( paths, draft: "", saved: chosen, ownerSession: started ) );
        } );
    }

    /// <summary>A session file other than the preview's own and the saved one is checked for another instance's live lease, as before.</summary>
    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void AnotherSessionFileIsStillCheckedForAnotherInstancesLease( )
    {
        WithProfile( ( paths, folder ) =>
        {
            var started = WindowsSessionPath.Resolve( paths, null );
            var chosen = Path.Combine( folder, "Working.wayscriber" );
            var other = Path.Combine( folder, "Other.wayscriber" );

            Assert.Equal( (other, true), Checked( paths, draft: other, saved: chosen, ownerSession: started ) );
            Assert.Equal( (started, true), Checked( paths, draft: null, saved: chosen, ownerSession: null ) );
        } );
    }

    /// <summary>The file the check is asked about and whether it checks the live lease, with Windows' own availability check left out.</summary>
    private static (string Path, bool LiveLease) Checked( AppPaths paths, string? draft, string? saved, string? ownerSession )
    {
        (string, bool)? asked = null;
        WindowsSessionLocation.Validate( paths, draft, saved, ownerSession, ( path, liveLease ) => asked = (path, liveLease) );

        return Assert.NotNull( asked );
    }

    private static void WithProfile( Action<AppPaths, string> test )
    {
        var directory = Directory.CreateTempSubdirectory( "windows-session-location-" );
        try
        {
            test( AppPaths.ForProfile( directory.FullName ), directory.FullName );
        }
        finally
        {
            directory.Delete( recursive: true );
        }
    }

    private static async Task WithDocument( Func<ConfigurationDocument, Task> test )
    {
        var directory = Directory.CreateTempSubdirectory( "windows-session-location-" );
        try
        {
            var document = new ConfigurationDocument( new ConfigurationStore( AppPaths.ForProfile( directory.FullName ) ) );
            await document.LoadAsync( );
            await test( document );
        }
        finally
        {
            directory.Delete( recursive: true );
        }
    }
}
