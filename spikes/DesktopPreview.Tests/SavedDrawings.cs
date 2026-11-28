using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>Drawings saved in the shared session store, as Save drawing saves them, and read back from the file as it was saved.</summary>
internal static class SavedDrawings
{
    internal static void Save( string path, Session drawing )
    {
        using var store = new SessionStore( path );
        var saved = store.Save( drawing, 0 );
        using var stored = saved.Value;

        Assert.True( saved.Success, saved.Error?.ToString( ) );
    }

    internal static Session Load( string path )
    {
        var loaded = SessionCodec.Decode( File.ReadAllBytes( path ) );
        using var stored = loaded.Value;

        Assert.NotNull( stored );
        Assert.Empty( loaded.HistoryWarnings );

        return stored.Session;
    }

    /// <summary>A copy of <paramref name="drawing"/> read back from its encoding: equal to it, but not the same instance.</summary>
    internal static Session Reread( Session drawing )
    {
        var loaded = SessionCodec.Decode( SessionCodec.Encode( drawing, 0, AssetsDirectory, DateTimeOffset.UnixEpoch ) );
        using var stored = loaded.Value;

        Assert.NotNull( stored );

        return stored.Session;
    }

    private const string AssetsDirectory = "Drawing.assets";
}
