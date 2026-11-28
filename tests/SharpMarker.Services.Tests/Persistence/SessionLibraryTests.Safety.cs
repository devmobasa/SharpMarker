using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>Settings' file actions leave a source they were not asked to change alone, and write what the session settings ask.</summary>
public sealed partial class SessionLibraryTests
{
    private static readonly SessionStorePolicy Compressed = new( ) { Compression = SessionCompression.On };

    /// <summary>Every file in the session folder with its bytes, so a test sees any file an action renamed, added or changed.</summary>
    private Dictionary<string, byte[]> Files( ) => Directory
        .EnumerateFiles( _root, "*", SearchOption.AllDirectories )
        .Where( IsSessionFile )
        .ToDictionary( file => file, File.ReadAllBytes );

    /// <summary>Saved data, not a lock or the recent list, which an action may create or change.</summary>
    private bool IsSessionFile( string file ) =>
        !file.EndsWith( ".lock", StringComparison.Ordinal ) && !file.StartsWith( Path.GetDirectoryName( Catalogue )!, StringComparison.Ordinal );

    [Fact]
    public void DuplicateMoveAndClearWriteTheirFilesAsTheSessionSettingsAsk( )
    {
        var library = new SessionLibrary( Catalogue );
        var path = Saved( "Lecture", "Lecture 4" );

        var duplicated = library.Duplicate( path, "Copy", Compressed );
        Assert.True( duplicated.Success, duplicated.Error?.ToString( ) );
        Assert.Equal( [0x1f, 0x8b], File.ReadAllBytes( duplicated.Path! )[..2] );

        var moved = library.Move( path, "Moved", Compressed );
        Assert.True( moved.Success, moved.Error?.ToString( ) );
        Assert.Equal( [0x1f, 0x8b], File.ReadAllBytes( moved.Path! )[..2] );

        var cleared = library.Clear( moved.Path!, Compressed );
        Assert.True( cleared.Success, cleared.Error?.ToString( ) );
        Assert.Equal( [0x1f, 0x8b], File.ReadAllBytes( cleared.Path! )[..2] );
        using var recovery = new SessionStore( cleared.Path! );
        Assert.True( recovery.Load( ).Success );
    }

    [Fact]
    public void ADuplicateOverTheConfiguredSizeCapIsRefusedWithNothingPublished( )
    {
        var library = new SessionLibrary( Catalogue );
        var path = Saved( "Lecture", "Lecture 4" );
        var capped = new SessionStorePolicy { MaximumFileBytes = 64 };

        var refused = library.Duplicate( path, "Copy", capped );

        Assert.Equal( SessionLibraryError.TooLarge, refused.Error );
        Assert.False( File.Exists( PathFor( "Copy" ) ) );
        Assert.True( File.Exists( path ) );
        Assert.Single( library.Load( ).Items );
    }
}
