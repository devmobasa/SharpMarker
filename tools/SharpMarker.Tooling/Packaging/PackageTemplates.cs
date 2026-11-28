using System.Text.Json;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

/// <summary>
/// The release file written from a template in <c>packaging/archive/</c>: the notes installed as
/// <c>share/doc/&lt;package&gt;/README.md</c>. A template names identity fields as <c>{{package}}</c>, <c>{{binary}}</c> and so on, plus
/// <c>{{version}}</c> and <c>{{build}}</c>; a name it does not know, or one left unreplaced, is refused.
/// </summary>
public static class PackageTemplates
{
    public const string Folder = "packaging/archive";

    public const string Notes = "README.md";

    private const string VersionKey = "version";

    private const string BuildKey = "build";

    private const string ConfiguratorIconKey = "configuratorIcon";

    private const string ConfiguratorExecutableKey = "configuratorExecutable";

    private const string GlibcKey = "glibc";

    private static readonly Regex Placeholder = new( "\\{\\{([A-Za-z]+)\\}\\}", RegexOptions.CultureInvariant );

    /// <summary>Every value a template may name, keyed as the identity file names its fields.</summary>
    public static IReadOnlyDictionary<string, string> Values( PackageIdentity identity, string version, SourceRevision source )
    {
        var values = identity
            .Fields( )
            .ToDictionary( field => JsonNamingPolicy.CamelCase.ConvertName( field.Key ), field => field.Value, StringComparer.Ordinal );

        values[VersionKey] = version;
        values[BuildKey] = BuildNote( version, source );
        values[ConfiguratorIconKey] = identity.ConfiguratorIcon;
        values[ConfiguratorExecutableKey] = NativePublish.ReleaseConfiguratorExecutable;
        values[GlibcKey] = PackageDependencies.MaximumGlibc;

        return values;
    }

    /// <summary>One line on where the release came from; a development build says that it is not a release.</summary>
    public static string BuildNote( string version, SourceRevision source )
    {
        if ( source.Development )
        {
            return $"Development build of {version} from a working tree at commit {source.Commit}; it is not a published release.";
        }

        var tag = source.Tag is null ? "" : $"tag {source.Tag}, ";

        return $"Release {version}, built from {tag}commit {source.Commit}.";
    }

    public static string Render( string template, IReadOnlyDictionary<string, string> values )
    {
        var rendered = Placeholder.Replace( template, match => Lookup( values, match.Groups[1].Value ) );

        if ( rendered.Contains( "{{", StringComparison.Ordinal ) )
        {
            throw new InvalidDataException( "A template placeholder is malformed: " + rendered[rendered.IndexOf( "{{", StringComparison.Ordinal )..] );
        }

        return rendered;
    }

    public static string RenderFile( string root, string name, IReadOnlyDictionary<string, string> values ) =>
        Render( File.ReadAllText( Path.Combine( root, Folder, name ) ), values );

    private static string Lookup( IReadOnlyDictionary<string, string> values, string key )
    {
        if ( !values.TryGetValue( key, out var value ) )
        {
            throw new InvalidDataException( "A template names an unknown value: {{" + key + "}}" );
        }

        return value;
    }

}
