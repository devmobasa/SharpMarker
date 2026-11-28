using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed partial class PageMarkdownTests
{
    [Theory]
    [InlineData( "Build ###", "Build \\#\\#\\#" )]
    [InlineData( "*bold* &amp; [name] `code` <tag> \\ end", "\\*bold\\* \\&amp; \\[name\\] \\`code\\` \\<tag\\> \\\\ end" )]
    public void GeneratedHeadingDisplaysTheLiteralPageNameAndLeavesAuthoredMarkdownActive( string name, string escaped )
    {
        var page = Scene.Create( name ) with { Shapes = [Text( "**authored**", 100, 100 )] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        var parsed = CommonMarkChecks.Parse( actual );
        var heading = Assert.Single( parsed.Elements( "h2" ) );
        Assert.Equal( name, heading.Value );
        Assert.Empty( heading.Elements( ) );
        Assert.Equal( "authored", Assert.Single( parsed.Elements( "p" ) ).Element( "strong" )?.Value );
        Assert.Equal( "## " + escaped + "\n\n**authored**\n", actual );
    }
}
