using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class StringInventoryTests
{
    [Fact]
    public void InventoryJsonKeepsChineseAndQuotesReadableAndIsByteStable( )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var source = Path.Combine( root.FullName, "src" );
            Directory.CreateDirectory( source );
            File.WriteAllText( Path.Combine( source, "Panel.cs" ), "class Panel { string Title => \"帮助\"; }" );
            var output = Path.Combine( root.FullName, "inventory.json" );
            var options = new CommandArguments( ["--root", root.FullName, "--output", output], ["--root", "--output"], [] );
            Assert.Equal( 0, I18nCommands.Inventory( options ) );
            var first = File.ReadAllBytes( output );
            var json = File.ReadAllText( output );
            Assert.Contains( "\"Text\": \"帮助\"", json, StringComparison.Ordinal );
            Assert.DoesNotContain( "\\u", json, StringComparison.Ordinal );
            Assert.Equal( 0, I18nCommands.Inventory( options ) );
            Assert.Equal( first, File.ReadAllBytes( output ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void BothBuildConfigurationsAndUtf8LiteralsAreInventoriedAndUnknownConditionsFail( )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var source = Path.Combine( root.FullName, "src", "SharpMarker.Rendering" );
            Directory.CreateDirectory( source );
            var file = Path.Combine( source, "Panel.cs" );
            const string code = """
                class Panel
                {
                #if WAYSCRIBER_DIAGNOSTICS
                    string Title => "Diagnostic";
                #else
                    string Title => "Release";
                #endif
                    object Bytes => "raw"u8;
                }
                """;
            File.WriteAllText( file, code );
            var report = StringInventory.Scan( root.FullName );
            Assert.Equal( ["Diagnostic", "Release", "raw"], report.Entries.Select( entry => entry.Text ) );
            File.WriteAllText( file, code.Replace( "WAYSCRIBER_DIAGNOSTICS", "UNKNOWN_BUILD", StringComparison.Ordinal ) );
            Assert.Throws<InvalidDataException>( ( ) => StringInventory.Scan( root.FullName ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void InventoryFindsFormsAndDuplicatesWithoutLosingStableReviewKeys( )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var source = Path.Combine( root.FullName, "src", "SharpMarker.Interaction", "Panels" );
            Directory.CreateDirectory( source );
            var file = Path.Combine( source, "Panel.cs" );
            const string code = """
                class Panel
                {
                    string Show(int count, string path) => "Help";
                    string Again() => "Help";
                    string Saved(string path) => $"Saved {path}";
                    string Page(int count) => "Page " + count;
                }
                """;
            File.WriteAllText( file, code );
            var report = StringInventory.Scan( root.FullName );
            Assert.Equal( 4, report.Entries.Count );
            Assert.Equal( ["literal", "literal", "interpolated", "concatenated"], report.Entries.Select( entry => entry.Kind ) );
            Assert.Equal( new( "Interaction/Panels", 4, 3, 4 ), Assert.Single( report.Surfaces ) );
            Assert.Equal( 3, report.Entries[0].Line );
            Assert.True( report.HasUnreviewed );
            var allow = Path.Combine( root.FullName, "allow.tsv" );
            File.WriteAllLines( allow, report.Entries.Select( entry => entry.Key ).Distinct( ).Select( key => key + "\ttest non-UI reason" ) );
            Assert.False( StringInventory.Scan( root.FullName, allow ).HasUnreviewed );
            File.WriteAllText( file, "\n" + code );
            Assert.False( StringInventory.Scan( root.FullName, allow ).HasUnreviewed );
            File.WriteAllText( file, code.Replace( "Help", "帮助", StringComparison.Ordinal ) );
            var changed = StringInventory.Scan( root.FullName, allow );
            Assert.True( changed.HasUnreviewed );
            Assert.Single( changed.StaleAllowList );
            Assert.Equal( 2, changed.Entries.Count( entry => !entry.Allowed ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void TheShippedHostsUnderSpikesAreInventoriedAndTheirTestsAndExperimentsAreNot( )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            Directory.CreateDirectory( Path.Combine( root.FullName, "src" ) );
            string[] folders = ["DesktopPreview", "DesktopPreview.Mac", "WindowsProof", "WindowsLauncher", "DesktopPreview.Tests", "Experiment"];
            foreach ( var folder in folders )
            {
                var host = Directory.CreateDirectory( Path.Combine( root.FullName, "spikes", folder ) );
                File.WriteAllText( Path.Combine( host.FullName, "Panel.cs" ), "class Panel { string Title => \"Help\"; }" );
            }

            var report = StringInventory.Scan( root.FullName );

            Assert.True( report.HasUnreviewed );
            Assert.Equal( ["DesktopPreview.Mac", "DesktopPreview", "WindowsLauncher", "WindowsProof"],
                report.Entries.Select( entry => entry.File.Split( '/' )[1] ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( "not-a-key\treason" )]
    [InlineData( "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\t" )]
    public void InvalidAllowListsCannotSilentlyHideStrings( string entry )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            Directory.CreateDirectory( Path.Combine( root.FullName, "src" ) );
            var allow = Path.Combine( root.FullName, "allow.tsv" );
            File.WriteAllText( allow, entry );
            Assert.Throws<InvalidDataException>( ( ) => StringInventory.Scan( root.FullName, allow ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
