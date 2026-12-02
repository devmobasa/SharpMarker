using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>The one classification Session info and <c>--session-info</c> share, read without changing any file.</summary>
public sealed partial class SessionStoreTests
{
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    [Fact]
    [Trait( "Category", "Unix" )]
    public void InspectionKeepsTheReadableSummaryWhenTheImageFolderCannotBeRead( )
    {
        Assert.SkipWhen( Environment.UserName == "root", "Root ignores directory permissions." );

        var image = PrepareInspected( Saved.Intact )!;
        var folder = Path.GetDirectoryName( image )!;
        File.SetUnixFileMode( folder, UnixFileMode.UserExecute );
        try
        {
            using var store = new SessionStore( PathFor( ) );
            using var inspection = store.InspectSaved( );

            Assert.Equal( SavedSessionState.Saved, inspection.State );
            Assert.False( inspection.FromBackup );
            Assert.NotNull( inspection.Summary );
            Assert.Equal( 2, inspection.Summary.Revision );
            Assert.Equal( 2, inspection.Summary.Session.Document.Scenes.Length );
            Assert.Single( inspection.Summary.Session.Document.Assets );
            Assert.True( inspection.PrimaryBytes > 0 );
            Assert.Null( inspection.MissingImages );
            Assert.Null( inspection.ImageBytes );
        }
        finally
        {
            File.SetUnixFileMode( folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    public enum Saved
    {
        Nothing, Intact, RootDamaged, BothDamaged, ImageMissing
    }

    [Theory]
    [InlineData( Saved.Nothing, SavedSessionState.NoFile, false, 0 )]
    [InlineData( Saved.Intact, SavedSessionState.Saved, false, 0 )]
    [InlineData( Saved.RootDamaged, SavedSessionState.BackupOnly, true, 0 )]
    [InlineData( Saved.BothDamaged, SavedSessionState.Unreadable, false, 0 )]
    [InlineData( Saved.ImageMissing, SavedSessionState.Saved, false, 1 )]
    public void InspectionClassifiesTheSavedFilesWithoutChangingThem( Saved saved, SavedSessionState state, bool fromBackup, int missing )
    {
        var image = PrepareInspected( saved );
        var before = Directory
            .EnumerateFiles( _root, "*", SearchOption.AllDirectories )
            .ToDictionary( file => file, File.ReadAllBytes );

        using var store = new SessionStore( PathFor( ) );
        using var inspection = store.InspectSaved( );

        Assert.Equal( (state, fromBackup, missing), (inspection.State, inspection.FromBackup, inspection.MissingImages) );
        Assert.Equal( state is SavedSessionState.NoFile or SavedSessionState.Unreadable, inspection.Summary is null );
        Assert.Equal( state == SavedSessionState.Unreadable ? LoadError.InvalidJson : null, inspection.Error );
        Assert.Equal( before.Keys.Order( StringComparer.Ordinal ), Directory.EnumerateFiles( _root, "*", SearchOption.AllDirectories )
            .Order( StringComparer.Ordinal ) );

        Assert.All( before, file => Assert.Equal( file.Value, File.ReadAllBytes( file.Key ) ) );
        Assert.Equal( saved is Saved.Nothing, image is null );
    }

    /// <summary>The saved files for <paramref name="saved"/>: a root showing an image over a backup, the revision before, that does not.</summary>
    private string? PrepareInspected( Saved saved )
    {
        if ( saved == Saved.Nothing )
        {
            return null;
        }

        var (session, id, bytes) = ImageSession( );
        using ( var store = new SessionStore( PathFor( ) ) )
        {
            using var first = store.Save( Session.Create( "Demo" ) with { Info = session.Info }, 0 )
                .Value!;

            using var second = store.Save( session, first.Revision, new Dictionary<AssetId, byte[]> { [id] = bytes } )
                .Value;

            Assert.NotNull( second );
        }

        var image = Path.Combine( _root, "Demo.assets", id.Sha256Hex );
        if ( saved is Saved.RootDamaged or Saved.BothDamaged )
        {
            File.WriteAllText( PathFor( ), "{ damaged" );
        }

        if ( saved == Saved.BothDamaged )
        {
            File.WriteAllText( PathFor( ) + ".bak", "{ damaged" );
        }

        if ( saved == Saved.ImageMissing )
        {
            File.Delete( image );
        }

        return image;
    }
}
