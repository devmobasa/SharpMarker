using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class InventoryLookupTests
{
    private const string OldPath = "src/SharpMarker.Demo/Old/Panel.cs";

    private const string NewPath = "src/SharpMarker.Demo/New/Panel.cs";

    [Fact]
    public void ExplainPrintsTheLiteralBehindARowAndCallsAnUnknownKeyStale( )
    {
        using var workspace = new Workspace( );
        var key = workspace.Keys( NewPath )[0];
        File.WriteAllText( workspace.AllowList, key + "\tNot shown. Reviewed occurrence in " + NewPath + "\n" );

        var found = new StringWriter( );
        var stale = new StringWriter( );

        Assert.Equal( 0, InventoryLookup.Explain( workspace.Root, key, workspace.AllowList, found ) );
        Assert.Contains( NewPath + ":1:", found.ToString( ), StringComparison.Ordinal );
        Assert.Contains( "Internal name", found.ToString( ), StringComparison.Ordinal );
        Assert.Contains( "allow-list: Not shown.", found.ToString( ), StringComparison.Ordinal );
        Assert.Equal( 1, InventoryLookup.Explain( workspace.Root, new string( '0', 64 ), workspace.AllowList, stale ) );
        Assert.Contains( "stale", stale.ToString( ), StringComparison.Ordinal );
    }

    [Fact]
    public void FileListsEveryLiteralWithItsKeyAndWhetherARowReviewsIt( )
    {
        using var workspace = new Workspace( );
        var keys = workspace.Keys( NewPath );
        File.WriteAllText( workspace.AllowList, keys[0] + "\tNot shown.\n" );

        var output = new StringWriter( );

        Assert.Equal( 0, InventoryLookup.List( workspace.Root, NewPath, workspace.AllowList, output ) );

        var lines = output
            .ToString( )
            .Split( '\n', StringSplitOptions.RemoveEmptyEntries );

        Assert.Equal( 2, lines.Length );
        Assert.Contains( keys[0] + "\treviewed\tInternal name", lines[0], StringComparison.Ordinal );
        Assert.Contains( keys[1] + "\tunreviewed\tCaption", lines[1], StringComparison.Ordinal );
    }

    [Fact]
    public void AMovedFilesRowsTakeTheirNewKeysAndPathAndOtherRowsStay( )
    {
        using var workspace = new Workspace( );
        var oldKeys = workspace.Keys( OldPath );
        var newKeys = workspace.Keys( NewPath );
        var other = new string( 'a', 64 ) + "\tAnother file's row.";
        File.WriteAllText( workspace.AllowList, oldKeys[0] + "\tNot shown. Reviewed occurrence in " + OldPath + "\n" + other + "\n" );

        Assert.Equal( 0, InventoryLookup.Rekey( workspace.Root, NewPath, OldPath, workspace.AllowList, TextWriter.Null ) );

        Assert.Equal(
            newKeys[0] + "\tNot shown. Reviewed occurrence in " + NewPath + "\n" + other + "\n",
            File.ReadAllText( workspace.AllowList ) );
    }

    private sealed class Workspace : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "wayscriber-inventory-lookup-" );

        public Workspace( )
        {
            var file = Path.Combine( Root, NewPath );
            Directory.CreateDirectory( Path.GetDirectoryName( file )! );
            File.WriteAllText( file, "class Panel { string Name => \"Internal name\"; string Caption => \"Caption\"; }" );
        }

        public string Root => _root.FullName;

        public string AllowList => Path.Combine( Root, "allow.tsv" );

        public string[] Keys( string asPath ) => StringInventory
            .FileEntries( Root, NewPath, asPath )
            .Select( entry => entry.Key )
            .ToArray( );

        public void Dispose( ) => _root.Delete( recursive: true );
    }
}
