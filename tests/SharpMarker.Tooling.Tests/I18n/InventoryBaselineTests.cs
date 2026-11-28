using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class InventoryBaselineTests
{
    [Fact]
    public void ReviewRowsIncludeReadableEscapedTextAndRejectByteOnlyChanges( )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var source = Directory.CreateDirectory( Path.Combine( root.FullName, "src" ) );
            File.WriteAllText( Path.Combine( source.FullName, "Panel.cs" ), "class Panel { string Caption => \"Help\\tline\\nnext\\\\end\"; }" );
            var report = StringInventory.Scan( root.FullName );
            var baseline = Path.Combine( root.FullName, "baseline.tsv" );
            InventoryBaseline.Write( report, baseline );
            var fields = File.ReadAllText( baseline ).TrimEnd( '\n' ).Split( '\t' );
            Assert.Equal( 4, fields.Length );
            Assert.Equal( "1", fields[1] );
            Assert.Equal( "src/Panel.cs", fields[2] );
            Assert.Equal( "\"Help\\tline\\nnext\\\\end\"", fields[3] );
            File.AppendAllText( baseline, "\n" );
            Assert.True( InventoryBaseline.HasChanges( report, baseline ) );
            InventoryBaseline.Write( report, baseline );
            File.WriteAllText( baseline, File.ReadAllText( baseline ).Replace( "\n", "\r\n", StringComparison.Ordinal ) );
            Assert.True( InventoryBaseline.HasChanges( report, baseline ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( "class Panel { string Caption => \"New literal\"; }" )]
    [InlineData( "class Panel { string Caption => \"Original\"; string Other => \"Another\"; }" )]
    [InlineData( "class Panel { }" )]
    [InlineData( "class Panel { string Caption => \"Original\"; string Other => \"Original\"; }" )]
    public void ANewChangedRemovedOrRepeatedLiteralRequiresAnExplicitBaselineReview( string changed )
    {
        var root = Directory.CreateTempSubdirectory( "wayscriber-inventory-baseline-" );
        try
        {
            var source = Directory.CreateDirectory( Path.Combine( root.FullName, "src" ) );
            var file = Path.Combine( source.FullName, "Panel.cs" );
            File.WriteAllText( file, "class Panel { string Caption => \"Original\"; }" );
            var report = StringInventory.Scan( root.FullName );
            var baseline = Path.Combine( root.FullName, "baseline.tsv" );
            InventoryBaseline.Write( report, baseline );
            Assert.False( InventoryBaseline.HasChanges( report, baseline ) );
            File.WriteAllText( file, changed );
            Assert.True( InventoryBaseline.HasChanges( StringInventory.Scan( root.FullName ), baseline ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
