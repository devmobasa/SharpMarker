using Wayscriber.Tooling;

namespace Wayscriber.Tooling.Tests;

public sealed class DecisionIndexTests
{
    [Theory]
    [InlineData( "Main merged into the Mac preview again — 2026-11-09", "main-merged-into-the-mac-preview-again--2026-11-09" )]
    [InlineData( "2026-11-08 — On Sway, hold the drawing keyboard", "2026-11-08--on-sway-hold-the-drawing-keyboard" )]
    [InlineData( "Phase 5 cadence re-check (G-2)", "phase-5-cadence-re-check-g-2" )]
    [InlineData( "`smtool` reads snake_case names", "smtool-reads-snake_case-names" )]
    public void AnAnchorIsTheHeadingAsGitHubSpellsIt( string heading, string anchor )
    {
        Assert.Equal( anchor, DecisionIndex.Anchor( heading ) );
    }

    [Fact]
    public void EachEntryHasItsDateTitleAndAnchorAndRepeatsAreNumberedAsGitHubDoes( )
    {
        string[] record =
        [
            "# Rewrite decisions",
            "## Later entry — 2026-11-09",
            "### Switch-over",
            "## 2026-11-08 — Earlier entry",
            "```",
            "## Not a heading inside a fence",
            "```",
            "## Switch-over"
        ];

        var entries = DecisionIndex.Entries( record );

        Assert.Equal(
        [
            new DecisionIndex.Entry( "2026-11-09", "Later entry", "later-entry--2026-11-09" ),
            new DecisionIndex.Entry( "2026-11-08", "Earlier entry", "2026-11-08--earlier-entry" ),
            new DecisionIndex.Entry( "—", "Switch-over", "switch-over-1" )
        ], entries );
    }

    [Fact]
    public void TheIndexLinksEveryEntryInTheRecordsOrder( )
    {
        string[] record = ["# Rewrite decisions", "## Pipes | and [brackets] — 2026-11-09", "## Older — 2026-11-01"];

        var index = DecisionIndex.Render( record );

        Assert.EndsWith(
            "| 2026-11-09 | [Pipes \\| and \\[brackets\\]](decisions.md#pipes--and-brackets--2026-11-09) |\n" +
            "| 2026-11-01 | [Older](decisions.md#older--2026-11-01) |\n",
            index );
    }

    [Fact]
    public void TheCheckFailsWhenTheIndexDoesNotMatchTheRecordAndPassesOnceWritten( )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var docs = Directory.CreateDirectory( Path.Combine( root.FullName, "docs" ) );
            File.WriteAllText( Path.Combine( docs.FullName, "decisions.md" ), "# Rewrite decisions\n\n## First — 2026-11-09\n" );

            var check = new CommandArguments( ["--root", root.FullName, "--check"], ["--root"], ["--check"] );
            var write = new CommandArguments( ["--root", root.FullName], ["--root"], ["--check"] );

            Assert.Equal( 1, DecisionIndex.Run( check ) );
            Assert.Equal( 0, DecisionIndex.Run( write ) );
            Assert.Equal( 0, DecisionIndex.Run( check ) );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    [Fact]
    public void RunThrowsArgumentExceptionNamingRootWhenDecisionsFileIsMissing( )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var options = new CommandArguments( ["--root", root.FullName, "--check"], ["--root"], ["--check"] );

            var error = Assert.Throws<ArgumentException>( ( ) => DecisionIndex.Run( options ) );

            Assert.Contains( "--root", error.Message, StringComparison.Ordinal );
            Assert.Contains( DecisionIndex.RecordPath, error.Message, StringComparison.Ordinal );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }
}
