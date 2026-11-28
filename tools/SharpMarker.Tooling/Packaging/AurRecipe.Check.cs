using System.Globalization;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

/// <summary>Reading a rendered PKGBUILD back and checking it, its .SRCINFO and its checksums against the identity.</summary>
public sealed partial record AurRecipe
{
    private const RegexOptions LineOptions = RegexOptions.Multiline | RegexOptions.CultureInvariant;

    private static readonly Regex VersionLine = new( "^pkgver=(.*)$", LineOptions );

    private static readonly Regex ReleaseLine = new( "^pkgrel=([1-9][0-9]{0,5})$", LineOptions );

    private static readonly Regex ChecksumLine = new( "^sha256sums_([a-z0-9_]+)=\\('([0-9a-f]{64}|SKIP)'\\)$", LineOptions );

    private static readonly Regex RelationLine = new( "^\\t(provides|conflicts|replaces) = (.*)$", LineOptions );

    /// <summary>The recipe a PKGBUILD was rendered from: its version, release and per-architecture checksums.</summary>
    public static AurRecipe Parse( PackageIdentity identity, string buildFile )
    {
        var version = PackageIdentity.RequireVersion( Single( VersionLine, buildFile, "pkgver" ) );
        var release = int.Parse( Single( ReleaseLine, buildFile, "pkgrel" ), CultureInfo.InvariantCulture );
        var sources = ChecksumLine
            .Matches( buildFile )
            .Select( match => new ArchiveSource( match.Groups[1].Value, Pinned( match.Groups[2].Value ) ) )
            .ToArray( );

        if ( sources.Length == 0 )
        {
            throw new InvalidDataException( BuildFileName + " has no sha256sums_<arch> line." );
        }

        return new AurRecipe( identity, version, release, sources );
    }

    /// <summary>Where the files differ from this rendering, and any relation to a Rust Wayscriber package the identity does not own.</summary>
    public IEnumerable<string> Problems( string buildFile, string sourceInfo )
    {
        if ( buildFile != BuildFile( ) )
        {
            yield return $"{BuildFileName} differs from the rendering for this identity; run `smtool package aur` instead of editing it.";
        }

        if ( sourceInfo != SourceInfo( ) )
        {
            yield return $"{SourceInfoFileName} differs from the rendering for this identity; run `smtool package aur` instead of editing it.";
        }

        foreach ( Match relation in RelationLine.Matches( sourceInfo ) )
        {
            if ( !Identity.IsWayscriber && PackageIdentity.IsWayscriberName( relation.Groups[2].Value ) )
            {
                yield return $"{SourceInfoFileName} {relation.Groups[1].Value} a Rust Wayscriber package: {relation.Groups[2].Value}";
            }
        }
    }

    /// <summary>Every checksum is pinned and equals the one the release's checksums.txt lists for that archive.</summary>
    public IEnumerable<string> ChecksumProblems( ReleaseChecksums checksums )
    {
        foreach ( var source in Sources )
        {
            var archive = ReleaseArchive.FileName( Identity, Version, source.Architecture );
            var listed = checksums.Find( archive );
            if ( source.Sha256 is null || source.Sha256 != listed )
            {
                yield return $"{ChecksumPrefix}{source.Architecture} is {Checksum( source )}, but checksums.txt lists {listed ?? "nothing"} for {archive}";
            }
        }
    }

    private static string Single( Regex pattern, string text, string field )
    {
        var matches = pattern.Matches( text );
        if ( matches.Count != 1 )
        {
            throw new InvalidDataException( $"{BuildFileName} needs exactly one valid {field} line." );
        }

        return matches[0].Groups[1].Value;
    }

    private static string? Pinned( string checksum ) => checksum == UnpinnedChecksum ? null : checksum;
}
