using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary><c>--session-info</c> classifies each saved state as the overlay's Session info does, from the same inspection.</summary>
public sealed partial class CommandLineTests
{
    [Fact]
    public async Task SessionInfoKeepsTheSavedSummaryWhenTheImageFolderCannotBeRead( )
    {
        Assert.SkipWhen( Environment.UserName == "root", "Root ignores directory permissions." );

        var image = SaveLayeredDefault( );
        var folder = Path.GetDirectoryName( image )!;
        File.SetUnixFileMode( folder, UnixFileMode.UserExecute );
        try
        {
            var result = await Run( "--session-info" );

            Assert.Equal( 0, result.ExitCode );
            Assert.Empty( result.Error );
            Assert.Contains( "State: saved\n", result.Output, StringComparison.Ordinal );
            Assert.Contains( "Summary source: primary\n", result.Output, StringComparison.Ordinal );
            Assert.Contains( "Revision: 2\n", result.Output, StringComparison.Ordinal );
            Assert.Contains( "Pages: 1\n", result.Output, StringComparison.Ordinal );
            Assert.Contains( "Missing images: unknown\n", result.Output, StringComparison.Ordinal );
        }
        finally
        {
            File.SetUnixFileMode( folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    public enum InfoState
    {
        NoFile, Saved, BackupOnly, Unreadable, MissingImage
    }

    [Theory]
    [InlineData( InfoState.NoFile, 0, "no file", null, null )]
    [InlineData( InfoState.Saved, 0, "saved", "primary", 0 )]
    [InlineData( InfoState.BackupOnly, 1, "backup only", "backup", 0 )]
    [InlineData( InfoState.Unreadable, 1, "unreadable", null, null )]
    [InlineData( InfoState.MissingImage, 0, "saved", "primary", 1 )]
    public async Task SessionInfoReportsEachSavedStateAsTheOverlayDoes( InfoState state, int exitCode, string token, string? source, int? missing )
    {
        Prepare( state );

        var result = await Run( "--session-info" );

        Assert.Equal( exitCode, result.ExitCode );
        Assert.Contains( "State: " + token + "\n", result.Output, StringComparison.Ordinal );
        if ( exitCode == 1 )
        {
            Assert.Contains( "Settings › System › Session", result.Error );
        }

        if ( source is null )
        {
            Assert.DoesNotContain( "Summary source:", result.Output, StringComparison.Ordinal );
            Assert.DoesNotContain( "Missing images:", result.Output, StringComparison.Ordinal );

            return;
        }

        Assert.Contains( "Summary source: " + source + "\n", result.Output, StringComparison.Ordinal );
        Assert.Contains( "Missing images: " + missing + "\n", result.Output, StringComparison.Ordinal );
    }

    private void Prepare( InfoState state )
    {
        if ( state == InfoState.NoFile )
        {
            return;
        }

        var image = SaveLayeredDefault( );
        if ( state is InfoState.BackupOnly or InfoState.Unreadable )
        {
            File.WriteAllText( _paths.DefaultSession, "{ damaged" );
        }

        if ( state == InfoState.Unreadable )
        {
            File.WriteAllText( _paths.DefaultSession + ".bak", "{ damaged" );
        }

        if ( state == InfoState.MissingImage )
        {
            File.Delete( image );
        }
    }

    /// <summary>The default session with a root showing an image over a backup, the revision before, that does not; returns the image.</summary>
    private string SaveLayeredDefault( )
    {
        var bytes = ScenePngBuilder.Padded( 256, 1 );
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( bytes ) ) );
        var plain = SavedDrawing( );
        var imported = ImageSceneEdits.Import( plain, new( id, "image/png", 1, 1, bytes.Length ), "Picture", KindCatalog.Create( ) );
        Assert.True( imported.Success );
        Directory.CreateDirectory( _paths.StateDirectory );
        using var store = new SessionStore( _paths.DefaultSession );
        using var first = store.Save( plain, 0 )
            .Value!;

        using var second = store.Save( imported.Value, first.Revision, new Dictionary<AssetId, byte[]> { [id] = bytes } )
            .Value;

        Assert.NotNull( second );

        return Path.Combine( _paths.StateDirectory, "default.assets", id.Sha256Hex );
    }
}
