namespace SharpMarker.DesktopPreview.Tests;

public sealed class PreviewTemporaryDirectoryTests
{
    private const string CaptureFolder = "capture";

    [Fact]
    public void ExportsAvoidFoldersThatTheFileSaverWouldExpand( )
    {
        using var sandbox = PreviewTemporaryDirectory.ForExports( );
        var variable = $"SHARPMARKER_EXPORT_{Guid.NewGuid( ):N}";
        var token = sandbox.File( $"%{variable}%" );
        Directory.CreateDirectory( token );
        Environment.SetEnvironmentVariable( variable, "expanded" );

        try
        {
            using var exports = PreviewTemporaryDirectory.ForExports( CaptureFolder, token, sandbox.Root );

            Assert.Equal( sandbox.File( CaptureFolder ), exports.Root );
            Assert.Empty( Directory.EnumerateFileSystemEntries( token ) );
        }
        finally
        {
            Environment.SetEnvironmentVariable( variable, null );
        }
    }

    [Fact]
    public void ExportsTryTheNextParentWhenCreatingTheFolderFails( )
    {
        using var sandbox = PreviewTemporaryDirectory.ForExports( );
        var blocked = Directory.CreateDirectory( sandbox.File( "blocked" ) );
        var existing = Path.Combine( blocked.FullName, CaptureFolder );
        File.WriteAllText( existing, "keep" );

        using ( var exports = PreviewTemporaryDirectory.ForExports( CaptureFolder, blocked.FullName, sandbox.Root ) )
        {
            Assert.Equal( sandbox.File( CaptureFolder ), exports.Root );
            Assert.True( Directory.Exists( exports.Root ) );
        }

        Assert.False( Directory.Exists( sandbox.File( CaptureFolder ) ) );
        Assert.Equal( "keep", File.ReadAllText( existing ) );
    }
}
