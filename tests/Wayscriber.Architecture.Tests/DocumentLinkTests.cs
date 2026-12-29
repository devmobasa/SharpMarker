using System.Text.RegularExpressions;

namespace Wayscriber.Architecture.Tests;

/// <summary>
/// A relative link in any published Markdown file must lead to a tracked file or folder, and its anchor to a heading of the Markdown
/// file it names. A link to a moved or deleted file, or to a renamed heading, fails here instead of sending the next reader to nothing.
/// Only tracked files count, so a local, untracked file beside them (a developer's own <c>AGENTS.md</c>) cannot make a link pass.
/// Vendored sources keep their upstream text and are not checked.
/// </summary>
public sealed partial class DocumentLinkTests
{
    [Theory]
    [MemberData( nameof( Documents ) )]
    public void EveryRelativeLinkResolves( string document )
    {
        var root = ProjectModel.RepositoryRoot( );
        var tracked = TrackedTree.Current;
        var broken = Links( File.ReadAllText( Path.Combine( root, document ) ) )
            .Where( link => !IsReachable( root, document, link, tracked ) )
            .Select( link => $"{document}: broken link '{link.Written}'" )
            .ToArray( );

        const string advice = "Every relative Markdown link must resolve to a git-tracked file or folder and an existing heading anchor. " +
                              "Fix the path or anchor in the Markdown file (or stage the target with 'git add') and re-run Wayscriber.Architecture.Tests.";

        Assert.True( broken.Length == 0, string.Join( Environment.NewLine, broken.Append( advice ) ) );
    }

    [Fact]
    public void TheCheckedDocumentsIncludeTheReadmeAndTheDocsFolder( )
    {
        var documents = PublishedDocuments( ProjectModel.TrackedPaths( ) );

        Assert.Contains( "README.md", documents );
        Assert.Contains( "docs/features.md", documents );
        Assert.DoesNotContain( documents, path => path.StartsWith( LocalNames.VendorFolder, StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( "See [the index](docs/README.md#where) and [a site](https://example.org).", "docs/README.md#where" )]
    [InlineData( "A [section](#rule) and a [folder](records/).", "#rule|records/" )]
    [InlineData( "An [angle target](<user guide.md#first-steps>) and a [titled one](cli.md \"Commands\").", "user guide.md#first-steps|cli.md" )]
    [InlineData( "A [mail](mailto:someone@example.org) and an [escaped path](my%20notes.md).", "my notes.md" )]
    [InlineData( "```\n[not a link](fenced.md)\n```\nAnd `[code](span.md)` is not one either.", "" )]
    [InlineData( "<!-- [hidden](gone.md) -->\nA [root link](/docs/install.md#install).", "/docs/install.md#install" )]
    [InlineData( "<!--\n```\n[hidden](gone.md)\n``` -->\nA [kept link](kept.md).", "kept.md" )]
    [InlineData( "[daemon]:\n  cli.md#daemon-commands", "cli.md#daemon-commands" )]
    [InlineData( "[Install][setup] and [more][].\n\n[setup]: missing.md#top\n  [more]: <other notes.md>", "missing.md#top|other notes.md" )]
    public void ALinkIsATargetAndItsAnchor( string text, string expected )
    {
        Assert.Equal( expected, string.Join( '|', Links( text ).Select( link => link.Written ) ) );
    }

    [Fact]
    public void ATargetMustBeTrackedAndResolvesAsGitHubResolvesIt( )
    {
        var tracked = new TrackedTree( ["README.md", "docs/features.md"] );
        var root = ProjectModel.RepositoryRoot( );

        Assert.True( IsReachable( root, "README.md", Links( "[features](docs/features.md)" ).Single( ), tracked ) );
        Assert.True( IsReachable( root, "README.md", Links( "[docs](docs/)" ).Single( ), tracked ) );
        Assert.False( IsReachable( root, "README.md", Links( "[agents](AGENTS.md)" ).Single( ), tracked ) );
        Assert.True( IsReachable( root, "docs/features.md", Links( "[home](../)" ).Single( ), tracked ) );
        Assert.True( IsReachable( root, "docs/features.md", Links( "[readme](/README.md)" ).Single( ), tracked ) );
        Assert.True( IsReachable( root, "docs/features.md", Links( "[install](../#installation)" ).Single( ), tracked ) );
        Assert.False( IsReachable( root, "docs/features.md", Links( "[install](../#installatio)" ).Single( ), tracked ) );
    }

    public static TheoryData<string> Documents( ) => new( PublishedDocuments( ProjectModel.TrackedPaths( ) ) );

    private static string[] PublishedDocuments( IEnumerable<string> tracked ) => tracked
        .Where( path => path.EndsWith( LocalNames.Markdown, StringComparison.Ordinal ) )
        .Where( path => !path.StartsWith( LocalNames.VendorFolder, StringComparison.Ordinal ) )
        .Order( StringComparer.Ordinal )
        .ToArray( );

    private static bool IsReachable( string root, string document, Link link, TrackedTree tracked )
    {
        var target = document;
        if ( link.Path.Length > 0 )
        {
            target = RepositoryPath( root, document, link.Path );
        }

        if ( tracked.HasFolder( target ) )
        {
            if ( link.Anchor is null )
            {
                return true;
            }

            // GitHub shows a folder's README below its listing, so an anchor on a folder names a heading of that README.
            target = ReadmeOf( target );
        }

        if ( !tracked.HasFile( target ) )
        {
            return false;
        }

        if ( link.Anchor is null || !target.EndsWith( LocalNames.Markdown, StringComparison.Ordinal ) )
        {
            return true;
        }

        var anchors = Anchors( File.ReadAllText( Path.Combine( root, target ) ) );

        return anchors.Contains( link.Anchor );
    }

    private static string ReadmeOf( string folder )
    {
        if ( folder == LocalNames.RepositoryRoot )
        {
            return LocalNames.Readme;
        }

        return folder.TrimEnd( '/' ) + "/" + LocalNames.Readme;
    }

    // GitHub reads a path that starts with a slash from the repository root, and any other from the document's folder.
    private static string RepositoryPath( string root, string document, string written )
    {
        var folder = Path.GetDirectoryName( Path.Combine( root, document ) )!;
        if ( written.StartsWith( '/' ) )
        {
            folder = root;
        }

        var full = Path.GetFullPath( Path.Combine( folder, written.TrimStart( '/' ) ) );

        return Path
            .GetRelativePath( root, full )
            .Replace( Path.DirectorySeparatorChar, '/' );
    }

    private static IEnumerable<Link> Links( string text )
    {
        var prose = CodeSpanPattern.Replace( WithoutBlocks( text ), string.Empty );
        var matches = LinkPattern
            .Matches( prose )
            .Concat( DefinitionPattern.Matches( prose ) );

        foreach ( var match in matches )
        {
            var written = match.Groups["angle"].Success ? match.Groups["angle"].Value : match.Groups["plain"].Value;
            if ( SchemePattern.IsMatch( written ) )
            {
                continue;
            }

            yield return Link.From( written );
        }
    }

    // Fenced code and HTML comments render no links and no headings. One pattern finds both, so whichever opens first contains the other.
    private static string WithoutBlocks( string text ) => BlockPattern.Replace( text, string.Empty );

    private static readonly Regex LinkPattern = new( @"\]\(\s*(?:<(?<angle>[^>\n]+)>|(?<plain>[^)\s]+))(?:\s+""[^""\n]*"")?\s*\)" );

    // A reference definition, whose destination may start on the next line.
    private static readonly Regex DefinitionPattern = new(
        @"^ {0,3}\[[^\]\n]+\]:[ \t]*\n?[ \t]*(?:<(?<angle>[^>\n]+)>|(?<plain>\S+))", RegexOptions.Multiline );

    private static readonly Regex SchemePattern = new( "^[a-zA-Z][a-zA-Z0-9+.-]*:" );

    private static readonly Regex CodeSpanPattern = new( "`[^`\n]*`" );

    private static readonly Regex BlockPattern = new( @"^(?<fence>```|~~~).*?^\k<fence>[^\n]*$|<!--.*?-->", RegexOptions.Multiline | RegexOptions.Singleline );

    /// <summary>A link as written: its unescaped path (empty for the same page) and its anchor, if it has one.</summary>
    private sealed record Link( string Path, string? Anchor, string Written )
    {
        internal static Link From( string written )
        {
            var hash = written.IndexOf( '#', StringComparison.Ordinal );
            if ( hash < 0 )
            {
                return new( Uri.UnescapeDataString( written ), null, Uri.UnescapeDataString( written ) );
            }

            var path = Uri.UnescapeDataString( written[..hash] );
            var anchor = Uri.UnescapeDataString( written[(hash + 1)..] );

            return new( path, anchor, path + "#" + anchor );
        }
    }

    /// <summary>The tracked files of the checkout, and every folder that holds one.</summary>
    private sealed class TrackedTree
    {
        private readonly HashSet<string> _files;

        private readonly HashSet<string> _folders = new( StringComparer.Ordinal );

        internal TrackedTree( IEnumerable<string> files )
        {
            _files = new HashSet<string>( files, StringComparer.Ordinal );
            foreach ( var file in _files )
            {
                AddFolders( file );
            }
        }

        internal static TrackedTree Current => Shared.Value;

        private static readonly Lazy<TrackedTree> Shared = new( ( ) => new TrackedTree( ProjectModel.TrackedPaths( ) ) );

        internal bool HasFile( string path ) => _files.Contains( path );

        internal bool HasFolder( string path ) => path == LocalNames.RepositoryRoot || _folders.Contains( path.TrimEnd( '/' ) );

        private void AddFolders( string file )
        {
            for ( var slash = file.LastIndexOf( '/' ); slash > 0; slash = file.LastIndexOf( '/', slash - 1 ) )
            {
                _folders.Add( file[..slash] );
            }
        }
    }

    private static class LocalNames
    {
        internal const string Markdown = ".md";

        internal const string Readme = "README.md";

        // What a path relative to the repository root is when it names the root itself.
        internal const string RepositoryRoot = ".";

        internal const string VendorFolder = "vendor/";
    }
}
