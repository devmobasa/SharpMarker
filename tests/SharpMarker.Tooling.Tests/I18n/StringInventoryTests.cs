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
            File.WriteAllLines( allow, report.Entries.Select( AllowListRow.Of ).Distinct( ).Select( row => $"{row}\ttest non-UI reason" ) );
            Assert.False( StringInventory.Scan( root.FullName, allow ).HasUnreviewed );
            File.WriteAllText( file, "\n" + code );
            Assert.False( StringInventory.Scan( root.FullName, allow ).HasUnreviewed );
            File.WriteAllText( file, code.Replace( "Help", "帮助", StringComparison.Ordinal ) );
            var changed = StringInventory.Scan( root.FullName, allow );
            Assert.True( changed.HasUnreviewed );
            Assert.Equal( ["src/SharpMarker.Interaction/Panels/Panel.cs\tPanel\tliteral\t\"Help\""], changed.StaleAllowList );
            Assert.Equal( 2, changed.Entries.Count( entry => !entry.Allowed ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AnAllowListRowIsStaleWhenARuleCoversEveryStringItNames( )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var source = Directory.CreateDirectory( Path.Combine( root.FullName, "src" ) );
            const string code = """
                class Panel
                {
                    void Fail() { throw new ArgumentException("diagnostic"); }
                    void FailToo() { throw new ArgumentException("shared"); }
                    string Title => "shared";
                }
                """;
            File.WriteAllText( Path.Combine( source.FullName, "Panel.cs" ), code );
            var allow = Path.Combine( root.FullName, "allow.tsv" );
            string[] rows = ["src/Panel.cs\tPanel\tliteral\t\"diagnostic\"", "src/Panel.cs\tPanel\tliteral\t\"shared\""];
            File.WriteAllLines( allow, rows.Select( row => row + "\ttest non-UI reason" ) );

            var report = StringInventory.Scan( root.FullName, allow );

            Assert.Equal( [rows[0]], report.StaleAllowList );
            Assert.All( report.Entries, entry => Assert.True( entry.Allowed ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void TheShippedHostsUnderSrcAreInventoriedAndTestProjectsAreNot( )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            string[] folders = ["SharpMarker.Desktop", "SharpMarker.App.Mac", "SharpMarker.App.Windows", "SharpMarker.WindowsLauncher"];
            foreach ( var folder in folders )
            {
                var host = Directory.CreateDirectory( Path.Combine( root.FullName, "src", folder ) );
                File.WriteAllText( Path.Combine( host.FullName, "Panel.cs" ), "class Panel { string Title => \"Help\"; }" );
            }

            var tests = Directory.CreateDirectory( Path.Combine( root.FullName, "tests", "SharpMarker.Desktop.Tests" ) );
            File.WriteAllText( Path.Combine( tests.FullName, "Panel.cs" ), "class Panel { string Title => \"Help\"; }" );

            var report = StringInventory.Scan( root.FullName );

            Assert.True( report.HasUnreviewed );
            Assert.Equal( ["SharpMarker.App.Mac", "SharpMarker.App.Windows", "SharpMarker.Desktop", "SharpMarker.WindowsLauncher"],
                report.Entries.Select( entry => entry.File.Split( '/' )[1] ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void ATextWithATabANewlineAQuoteAndABackslashStaysOnOneRowAndMatches( )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var source = Directory.CreateDirectory( Path.Combine( root.FullName, "src" ) );
            File.WriteAllText( Path.Combine( source.FullName, "Panel.cs" ), """class Panel { string Title => "One\ttwo\nthree \"four\" \\ five"; }""" );
            var allow = Path.Combine( root.FullName, "allow.tsv" );

            const string row = "src/Panel.cs\tPanel\tliteral\t" + """
                "One\ttwo\nthree \"four\" \\ five"
                """;

            File.WriteAllText( allow, row + "\ttest non-UI reason\n" );

            var report = StringInventory.Scan( root.FullName, allow );

            var entry = Assert.Single( report.Entries );
            Assert.Equal( "One\ttwo\nthree \"four\" \\ five", entry.Text );
            Assert.Equal( row, AllowListRow.Of( entry ).ToString( ) );
            Assert.Equal( [AllowListRow.Of( entry )], AllowListRow.Read( allow ) );
            Assert.False( report.HasUnreviewed );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\treason" )]
    [InlineData( "src/Panel.cs\tPanel\tliteral\t\"Help\"" )]
    [InlineData( "src/Panel.cs\tPanel\tliteral\t\"Help\"\t" )]
    [InlineData( "src/Panel.cs\t\tliteral\t\"Help\"\treason" )]
    [InlineData( "src/Panel.cs\tPanel\tliteral\t\"Help\"\treason\tmore" )]
    [InlineData( "src/Panel.cs\tPanel\tliteral\t\"Help\"\treason\nsrc/Panel.cs\tPanel\tliteral\t\"Help\"\tother reason" )]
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
