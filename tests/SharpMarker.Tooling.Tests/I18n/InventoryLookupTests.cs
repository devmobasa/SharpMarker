using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class InventoryLookupTests
{
    private const string OldPath = "src/SharpMarker.Demo/Old/Panel.cs";

    private const string NewPath = "src/SharpMarker.Demo/New/Panel.cs";

    // The columns after the file for the first literal of the workspace, with a reason.
    private const string NameRow = "\tPanel\tliteral\t\"Internal name\"\tNot shown.\n";

    [Fact]
    public void FileListsEveryLiteralAsARowAndWhetherItIsReviewed( )
    {
        using var workspace = new Workspace( );
        File.WriteAllText( workspace.AllowList, NewPath + NameRow );

        var output = new StringWriter( );

        Assert.Equal( 0, InventoryLookup.List( workspace.Root, NewPath, workspace.AllowList, output ) );

        var lines = output
            .ToString( )
            .Split( output.NewLine, StringSplitOptions.RemoveEmptyEntries );

        string[] expected =
        [
            $"{NewPath}:1:30\treviewed\t{NewPath}\tPanel\tliteral\t\"Internal name\"",
            $"{NewPath}:1:65\tunreviewed\t{NewPath}\tPanel\tliteral\t\"Caption\""
        ];

        Assert.Equal( expected, lines );
    }

    [Fact]
    public void AMovedFilesRowsTakeItsNewPathAndOtherRowsStay( )
    {
        using var workspace = new Workspace( );
        const string header = "# Header\n";
        const string renamedType = OldPath + "\tOldPanel\tliteral\t\"Caption\"\tNot shown.\n";
        const string otherFile = "src/SharpMarker.Demo/Other.cs" + NameRow;
        File.WriteAllText( workspace.AllowList, header + OldPath + NameRow + renamedType + otherFile );

        var output = new StringWriter( );

        Assert.Equal( 0, InventoryLookup.MoveRows( workspace.Root, NewPath, OldPath, workspace.AllowList, output ) );

        Assert.Equal( header + NewPath + NameRow + renamedType + otherFile, File.ReadAllText( workspace.AllowList ) );
        Assert.Contains( "Moved 1 allow-list rows", output.ToString( ), StringComparison.Ordinal );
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

        public void Dispose( ) => _root.Delete( recursive: true );
    }
}
