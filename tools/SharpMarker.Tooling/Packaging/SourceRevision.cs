using System.Globalization;

namespace SharpMarker.Tooling;

/// <summary>
/// The source revision a release archive is built from. A release comes from a clean tree whose commit carries the tag
/// <c>v&lt;version&gt;</c> or that the caller names with <c>--revision</c>; a modified tree is refused unless the caller asks for a
/// development build, which the archive's manifest and notes then mark.
/// </summary>
public sealed record SourceRevision( string Commit, string? Tag, bool Development, DateTimeOffset CommitTime )
{
    private const string TagPrefix = "v";

    private const int MaximumListedChanges = 20;

    /// <summary>
    /// Reads the revision of the tree at <paramref name="root"/> and refuses it unless it may be packaged: a clean tree, tagged or named by
    /// <paramref name="named"/>, or any tree when <paramref name="development"/> is set.
    /// </summary>
    public static async Task<SourceRevision> Read( string root, string version, string? named, bool development )
    {
        var commit = await Git( root, "rev-parse", "--verify", "HEAD^{commit}" )
            .ConfigureAwait( false );

        var changes = await Changes( root )
            .ConfigureAwait( false );

        var tag = await ReleaseTag( root, version )
            .ConfigureAwait( false );

        var time = await CommitTimeOf( root )
            .ConfigureAwait( false );

        if ( changes.Count > 0 && !development )
        {
            throw new InvalidOperationException( DirtyMessage( changes ) );
        }

        if ( named is not null )
        {
            await RequireNamed( root, named, commit )
                .ConfigureAwait( false );
        }
        else if ( tag is null && !development )
        {
            throw new InvalidOperationException( $"HEAD {commit} is not tagged {TagPrefix}{version}; name the revision to package with " +
                                                 $"{PackageOptions.Revision}, or build a marked development archive with {PackageOptions.Development}." );
        }

        return new SourceRevision( commit, tag, development, time );
    }

    /// <summary>The lines of <c>git status --porcelain</c>: modified, staged and untracked files, ignored ones excepted.</summary>
    public static async Task<IReadOnlyList<string>> Changes( string root )
    {
        var status = await Git( root, "status", "--porcelain=v1", "--untracked-files=normal" )
            .ConfigureAwait( false );

        return status.Split( '\n', StringSplitOptions.RemoveEmptyEntries );
    }

    private static string DirtyMessage( IReadOnlyList<string> changes )
    {
        var listed = string.Join( '\n', changes.Take( MaximumListedChanges ) );

        return $"The source tree has {changes.Count} uncommitted change(s); a release is built only from a clean, tagged or named " +
               $"revision. Commit them, or build a marked development archive with {PackageOptions.Development}.\n{listed}";
    }

    private static async Task<string?> ReleaseTag( string root, string version )
    {
        var tags = await Git( root, "tag", "--points-at", "HEAD" )
            .ConfigureAwait( false );

        var expected = TagPrefix + version;

        return tags
            .Split( '\n', StringSplitOptions.RemoveEmptyEntries )
            .FirstOrDefault( tag => tag == expected );
    }

    private static async Task<DateTimeOffset> CommitTimeOf( string root )
    {
        var seconds = await Git( root, "show", "--no-patch", "--format=%ct", "HEAD" )
            .ConfigureAwait( false );

        return DateTimeOffset.FromUnixTimeSeconds( long.Parse( seconds, NumberStyles.None, CultureInfo.InvariantCulture ) );
    }

    private static async Task RequireNamed( string root, string named, string commit )
    {
        var resolved = await Git( root, "rev-parse", "--verify", named + "^{commit}" )
            .ConfigureAwait( false );

        if ( resolved != commit )
        {
            throw new InvalidOperationException( $"{PackageOptions.Revision} {named} is {resolved}, but the tree at {root} is at {commit}." );
        }
    }

    private static async Task<string> Git( string root, params string[] arguments )
    {
        var result = await ToolProcess
            .Run( LocalNames.GitProgram, ["-C", root, .. arguments] )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new InvalidOperationException( $"git {string.Join( ' ', arguments )} failed in {root}: {result.Error.Trim( )}" );
        }

        return result.Output.Trim( );
    }
}

file static class LocalNames
{
    internal const string GitProgram = "git";
}
