using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SharpMarker.Tooling;

/// <summary>
/// The names one release ships under, read from <c>packaging/identity.json</c>. Every packaging channel renders its recipe from this
/// record, and the build reads the same file (<c>Directory.Build.props</c>), so a later rename (for example to Wayscriber 1.0.0) changes
/// that one file and regenerates the recipes. Its optional <c>version</c> is the release version both executables report; without one,
/// that is <c>SharpMarkerProductVersion</c>.
/// </summary>
public sealed record PackageIdentity(
    string Package,
    string Binary,
    string ConfiguratorBinary,
    string AppId,
    string Service,
    string DesktopFile,
    string ConfiguratorDesktopFile,
    string Icon,
    string DisplayName,
    string Description,
    string Homepage,
    string Releases,
    string Maintainer,
    [property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    string? Version = null )
{
    public const string DefaultPath = "packaging/identity.json";

    /// <summary>The Rust Wayscriber packages own every name with this prefix until the identity itself becomes Wayscriber's.</summary>
    public const string WayscriberPrefix = "wayscriber";

    /// <summary>Wayscriber's release page, where Wayscriber 0.9 was published and 1.0.0 and every later release are.</summary>
    public const string WayscriberReleases = "https://github.com/devmobasa/wayscriber/releases";

    /// <summary>The first major version published on <see cref="WayscriberReleases"/> by this project.</summary>
    private const int FirstWayscriberMajor = 1;

    private const string BuildProperties = "Directory.Build.props";

    private const string ProductVersionProperty = "SharpMarkerProductVersion";

    private const string ConditionAttribute = "Condition";

    private const char EscapeCharacter = '\\';

    private static readonly JsonSerializerOptions Strict = new( )
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false
    };

    private static readonly Regex PackageName = new( "^[a-z0-9][a-z0-9+._-]*$", RegexOptions.CultureInvariant );

    private static readonly Regex FileStem = new( "^[A-Za-z0-9][A-Za-z0-9._-]*$", RegexOptions.CultureInvariant );

    // Display text is embedded in single-quoted shell and double-quoted Nix strings, so it may not contain their quoting characters.
    private static readonly Regex PlainText = new( "^[^'\"$`\\\\\\r\\n]+$", RegexOptions.CultureInvariant );

    private static readonly Regex HttpsUrl = new( "^https://[^\\s'\"$`\\\\]*[^\\s'\"$`\\\\/]$", RegexOptions.CultureInvariant );

    private static readonly Regex VersionPattern = new( "^[0-9]+\\.[0-9]+\\.[0-9]+$", RegexOptions.CultureInvariant );

    /// <summary>True when the identity is Wayscriber's own, the one identity that may use Wayscriber's names.</summary>
    [JsonIgnore]
    public bool IsWayscriber => Package == WayscriberPrefix;

    /// <summary>The Configurator's icon is named after its binary, as Wayscriber names <c>wayscriber-configurator</c>'s.</summary>
    [JsonIgnore]
    public string ConfiguratorIcon => ConfiguratorBinary;

    /// <summary>The names the packages install files under; no other package may install a file named after one of them.</summary>
    [JsonIgnore]
    public IReadOnlyList<string> OwnedNames => [Package, Binary, ConfiguratorBinary, AppId, Icon];

    public static PackageIdentity Load( string path )
    {
        var text = File.ReadAllText( path );

        // The build reads the version and the release page from this file as plain text (Directory.Build.props), so no value may be
        // spelled with a JSON escape, which this loader would decode and the build would not; a name may not appear twice either.
        if ( text.Contains( EscapeCharacter, StringComparison.Ordinal ) )
        {
            throw new InvalidDataException( "The identity file may not contain a backslash: the build reads it without decoding JSON escapes: " + path );
        }

        var identity = JsonSerializer.Deserialize<PackageIdentity>( text, Strict );
        if ( identity is null )
        {
            throw new InvalidDataException( "The identity file is empty: " + path );
        }

        var problems = identity
            .Problems( )
            .ToArray( );

        if ( problems.Length > 0 )
        {
            throw new InvalidDataException( "The identity file is invalid: " + path + "\n" + string.Join( '\n', problems ) );
        }

        return identity;
    }

    /// <summary>
    /// The default product version in <c>Directory.Build.props</c> in <paramref name="root"/>: the unconditional
    /// <c>SharpMarkerProductVersion</c>, which an identity's <c>version</c> overrides.
    /// </summary>
    public static string ProductVersion( string root )
    {
        var version = XDocument
            .Load( Path.Combine( root, BuildProperties ) )
            .Descendants( ProductVersionProperty )
            .Single( IsUnconditional )
            .Value;

        return RequireVersion( version );
    }

    /// <summary>
    /// The release version the build in <paramref name="root"/> embeds: the version of its <c>packaging/identity.json</c> when it carries
    /// one, else the default product version. A checkout without an identity file has only the default.
    /// </summary>
    public static string ReleaseVersionOf( string root )
    {
        var path = Path.Combine( root, DefaultPath );

        return File.Exists( path ) ? Load( path ).ReleaseVersion( root ) : ProductVersion( root );
    }

    /// <summary>This identity's release version: its own <see cref="Version"/>, else the default product version in <paramref name="root"/>.</summary>
    public string ReleaseVersion( string root ) => Version ?? ProductVersion( root );

    private static bool IsUnconditional( XElement element ) =>
        element.Attribute( ConditionAttribute ) is null && element.Parent?.Attribute( ConditionAttribute ) is null;

    /// <summary>A release version is MAJOR.MINOR.PATCH: Arch's pkgver and the release tag both take it unchanged.</summary>
    public static string RequireVersion( string version )
    {
        if ( !VersionPattern.IsMatch( version ) )
        {
            throw new ArgumentException( "A release version is MAJOR.MINOR.PATCH: " + version );
        }

        return version;
    }

    public static bool IsWayscriberName( string name ) => name.StartsWith( WayscriberPrefix, StringComparison.OrdinalIgnoreCase );

    /// <summary>Every name of the identity under its property name, in the file's order.</summary>
    public IEnumerable<(string Key, string Value)> Fields( )
    {
        var files = Files( )
            .Select( file => (file.Key, file.Value) );

        return Names( )
            .Concat( files )
            .Concat( Texts( ) )
            .Concat( Urls( ) );
    }

    public IEnumerable<string> Problems( )
    {
        foreach ( var (key, value) in Names( ) )
        {
            if ( !PackageName.IsMatch( value ) )
            {
                yield return $"{key} must be a lower-case package name: {value}";
            }
        }

        foreach ( var (key, value, suffix) in Files( ) )
        {
            if ( !IsFileName( value, suffix ) )
            {
                yield return $"{key} must be a plain file name ending in {suffix}: {value}";
            }
        }

        foreach ( var (key, value) in Texts( ) )
        {
            if ( !PlainText.IsMatch( value ) )
            {
                yield return $"{key} must be one line without quotes, $, ` or \\: {value}";
            }
        }

        foreach ( var (key, value) in Urls( ) )
        {
            if ( !HttpsUrl.IsMatch( value ) )
            {
                yield return $"{key} must be an https URL without a trailing slash: {value}";
            }
        }

        if ( Version is not null && !VersionPattern.IsMatch( Version ) )
        {
            yield return $"{nameof( Version )} must be MAJOR.MINOR.PATCH: {Version}";
        }

        foreach ( var problem in BorrowedNames( ) )
        {
            yield return problem;
        }
    }

    /// <summary>
    /// The release version and the release page switch together. A build before 1.0.0 that read Wayscriber's page would announce
    /// Wayscriber 0.9.x as its update, and Wayscriber 1.0.0 or later on any other page would never see the release after it.
    /// </summary>
    public IEnumerable<string> FeedProblems( string version )
    {
        var major = int.Parse( RequireVersion( version ).Split( '.' )[0], CultureInfo.InvariantCulture );
        var current = IsWayscriber && major >= FirstWayscriberMajor;
        if ( Releases == WayscriberReleases && !current )
        {
            yield return $"{Package} {version} may not read {WayscriberReleases}, which offers Wayscriber 0.9 to every build before 1.0.0";
        }

        if ( Releases != WayscriberReleases && current )
        {
            yield return $"{Package} {version} must read {WayscriberReleases}, where its next release is published, not {Releases}";
        }
    }

    private static bool IsFileName( string value, string suffix ) => FileStem.IsMatch( value ) && value.EndsWith( suffix, StringComparison.Ordinal );

    /// <summary>Until the identity is Wayscriber's, none of its installed names may collide with the Rust Wayscriber packages.</summary>
    private IEnumerable<string> BorrowedNames( )
    {
        if ( IsWayscriber )
        {
            yield break;
        }

        var files = Files( )
            .Select( file => (file.Key, file.Value) );

        var installed = Names( )
            .Concat( files );

        foreach ( var (key, value) in installed )
        {
            if ( IsWayscriberName( value ) )
            {
                yield return $"{key} belongs to the Rust Wayscriber packages unless the package itself is {WayscriberPrefix}: {value}";
            }
        }
    }

    private IEnumerable<(string Key, string Value)> Names( ) =>
    [
        (nameof( Package ), Package),
        (nameof( Binary ), Binary),
        (nameof( ConfiguratorBinary ), ConfiguratorBinary),
        (nameof( AppId ), AppId),
        (nameof( Icon ), Icon)
    ];

    private IEnumerable<(string Key, string Value, string Suffix)> Files( ) =>
    [
        (nameof( Service ), Service, LocalNames.ServiceSuffix),
        (nameof( DesktopFile ), DesktopFile, LocalNames.DesktopSuffix),
        (nameof( ConfiguratorDesktopFile ), ConfiguratorDesktopFile, LocalNames.DesktopSuffix)
    ];

    private IEnumerable<(string Key, string Value)> Texts( ) =>
        [(nameof( DisplayName ), DisplayName), (nameof( Description ), Description), (nameof( Maintainer ), Maintainer)];

    private IEnumerable<(string Key, string Value)> Urls( ) => [(nameof( Homepage ), Homepage), (nameof( Releases ), Releases)];
}

file static class LocalNames
{
    internal const string DesktopSuffix = ".desktop";

    internal const string ServiceSuffix = ".service";
}
