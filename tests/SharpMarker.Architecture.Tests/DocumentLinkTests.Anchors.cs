using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// The anchors GitHub gives a Markdown file's headings: the heading's text without code marks, link targets or markup, lowercased,
/// with punctuation and symbols dropped and each space turned into a hyphen; a repeated anchor gains <c>-1</c>, <c>-2</c> and so on.
/// </summary>
public sealed partial class DocumentLinkTests
{
    [Theory]
    [InlineData( "## Readable ink: a halo around strokes and shapes — 2026-10-21", "readable-ink-a-halo-around-strokes-and-shapes--2026-10-21" )]
    [InlineData( "### `--toggle` and **bold** [links](cli.md)", "--toggle-and-bold-links" )]
    [InlineData( "## 安装", "安装" )]
    [InlineData( "## Session commands ##", "session-commands" )]
    [InlineData( "## _Daemon commands_", "daemon-commands" )]
    [InlineData( "## `__init__` and snake_case", "__init__-and-snake_case" )]
    public void AHeadingsAnchorFollowsGitHub( string heading, string expected )
    {
        Assert.Equal( [expected], Anchors( heading ) );
    }

    [Fact]
    public void AnHtmlAnchorNamesAPlace( )
    {
        Assert.Contains( "coming-from-0-9", Anchors( "## Notes\n\n<a id=\"coming-from-0-9\"></a>\n<details>\n" ) );
    }

    [Fact]
    public void ARepeatedHeadingGetsANumberedAnchorAndCodeOrCommentsHaveNone( )
    {
        var anchors = Anchors( "## Notes\n\n```sh\n# not a heading\n```\n\n<!--\n## Hidden\n```\ncode\n``` -->\n\n## Notes\n" );

        Assert.Equal( ["notes", "notes-1"], anchors );
    }

    private static List<string> Anchors( string markdown )
    {
        var text = WithoutBlocks( markdown );
        var anchors = new List<string>( );
        var seen = new Dictionary<string, int>( StringComparer.Ordinal );
        foreach ( Match heading in HeadingPattern.Matches( text ) )
        {
            var slug = Slug( heading.Groups["text"].Value );
            var anchor = slug;
            if ( seen.TryGetValue( slug, out var count ) )
            {
                anchor = slug + "-" + count.ToString( CultureInfo.InvariantCulture );
            }

            seen[slug] = count + 1;
            anchors.Add( anchor );
        }

        // An HTML anchor names a place directly, as `<a id="coming-from-0-9"></a>` does before a block that has no heading.
        anchors.AddRange( HtmlAnchorPattern
            .Matches( text )
            .Select( match => match.Groups["id"].Value ) );

        return anchors;
    }

    private static string Slug( string heading )
    {
        var text = RenderedText( heading );

        var slug = new StringBuilder( );
        foreach ( var character in text.Trim( ).ToLowerInvariant( ) )
        {
            if ( character == ' ' )
            {
                slug.Append( '-' );
            }
            else if ( IsKeptInAnAnchor( character ) )
            {
                slug.Append( character );
            }
        }

        return slug.ToString( );
    }

    // Code keeps every character; outside it, links read as their text and markup and emphasis marks are not text.
    private static string RenderedText( string heading )
    {
        var parts = CodeSpanSplitPattern.Split( heading );
        var text = new StringBuilder( );
        for ( var index = 0; index < parts.Length; index++ )
        {
            text.Append( index % 2 == 1 ? parts[index].Trim( '`' ) : PlainText( parts[index] ) );
        }

        return text.ToString( );
    }

    private static string PlainText( string markdown )
    {
        var text = InlineLinkPattern.Replace( markdown, "$1" );
        text = HtmlTagPattern.Replace( text, string.Empty );

        return EmphasisPattern.Replace( text, "$2" );
    }

    private static bool IsKeptInAnAnchor( char character ) => character is '-' or '_'
        || char.IsLetterOrDigit( character )
        || CharUnicodeInfo.GetUnicodeCategory( character ) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;

    private static readonly Regex HeadingPattern = new( @"^#{1,6}[ \t]+(?<text>.+?)(?:[ \t]+#+)?[ \t]*$", RegexOptions.Multiline );

    private static readonly Regex CodeSpanSplitPattern = new( "(`[^`]*`)" );

    private static readonly Regex EmphasisPattern = new( @"(?<![\p{L}\p{N}_*])(\*{1,3}|_{1,3})(?=\S)(.+?)(?<=\S)\1(?![\p{L}\p{N}_*])" );

    private static readonly Regex InlineLinkPattern = new( @"\[([^\]]*)\]\([^)]*\)" );

    private static readonly Regex HtmlTagPattern = new( "<[^>]+>" );

    private static readonly Regex HtmlAnchorPattern = new( """<a\s+(?:id|name)="(?<id>[^"]+)"[^>]*>""" );
}
