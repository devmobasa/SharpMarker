using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SharpMarker.Tooling;

/// <summary>
/// The Debian and Ubuntu package of a release, built with <c>dpkg-deb</c> from the release archive's <c>/usr</c> tree. It mirrors
/// Wayscriber's nfpm definition: the same placement under <c>/usr</c>, no maintainer scripts (dpkg's triggers refresh the icon and
/// desktop caches), dependencies from <see cref="PackageDependencies"/>, and a <c>Provides</c>, <c>Conflicts</c> and <c>Replaces</c>
/// of the Configurator's name, so a package that shipped the Configurator alone is replaced cleanly.
/// </summary>
public sealed record DebianPackage( PackageInput Input, int Release )
{
    public const string Builder = "dpkg-deb";

    private const string ControlFolder = "DEBIAN";

    private const string ControlFile = "control";

    private const string DigestsFile = "md5sums";

    private const string Extension = ".deb";

    private const string Section = "graphics";

    private const string Priority = "optional";

    private const string Separator = ", ";

    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes( 20 );

    public PackageIdentity Identity => Input.Identity;

    public string Version => $"{Input.Version}-{Release.ToString( CultureInfo.InvariantCulture )}";

    public string Architecture => DebianArchitecture( Input.Architecture );

    public string FileName => $"{Identity.Package}_{Version}_{Architecture}{Extension}";

    public PackageRelations Relations => PackageDependencies.Debian( Input.Elf.Values.ToArray( ) );

    public static string DebianArchitecture( string architecture ) => architecture switch
    {
        ReleaseArchive.X8664 => "amd64",
        ReleaseArchive.Aarch64 => "arm64",
        _ => throw new ArgumentException( "Debian has no architecture for " + architecture )
    };

    /// <summary>The <c>DEBIAN/control</c> file.</summary>
    public string Control( )
    {
        var relations = Relations;
        var text = new StringBuilder( );
        Field( text, "Package", Identity.Package );
        Field( text, "Version", Version );
        Field( text, "Architecture", Architecture );
        Field( text, "Maintainer", Identity.Maintainer );
        Field( text, "Installed-Size", Input.InstalledKiB.ToString( CultureInfo.InvariantCulture ) );
        Field( text, "Depends", string.Join( Separator, relations.Depends ) );
        Field( text, "Recommends", string.Join( Separator, relations.Recommends ) );
        Field( text, "Suggests", string.Join( Separator, relations.Suggests ) );

        foreach ( var relation in new[] { "Provides", "Conflicts", "Replaces" } )
        {
            Field( text, relation, string.Join( Separator, ConfiguratorNames( Identity ) ) );
        }

        Field( text, "Section", Section );
        Field( text, "Priority", Priority );
        Field( text, "Homepage", Identity.Homepage );
        Field( text, "Description", Identity.Description );
        text.Append( $" {Identity.DisplayName} draws on Wayland desktops: the {Identity.Binary} overlay and daemon and the {Identity.ConfiguratorBinary}\n" );
        text.Append( $" settings app, Native AOT builds of release {Input.Version}.\n" );

        return text.ToString( );
    }

    /// <summary>Writes the control files beside the unpacked tree and builds the package into <paramref name="output"/>.</summary>
    public async Task<string> Build( string output )
    {
        var control = Path.Combine( Input.Root, ControlFolder );
        Directory.CreateDirectory( control );
        FileModes.Set( control, ReleaseTarball.ExecutableMode );

        WriteControlFile( Path.Combine( control, ControlFile ), Control( ) );
        WriteControlFile( Path.Combine( control, DigestsFile ), Digests( ) );

        var package = Path.Combine( output, FileName );
        var result = await ToolProcess
            .Run( Builder, ["--root-owner-group", "-Zxz", "--build", Input.Root, package], timeout: BuildTimeout )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( $"dpkg-deb exited {result.ExitCode}: {result.Error.Trim( )}" );
        }

        return package;
    }

    /// <summary>The names the package also answers to: the Configurator's, unless the package carries that name itself.</summary>
    public static IReadOnlyList<string> ConfiguratorNames( PackageIdentity identity ) =>
        identity.ConfiguratorBinary == identity.Package ? [] : [identity.ConfiguratorBinary];

    /// <summary><c>DEBIAN/md5sums</c>: the MD5 of every installed file, which <c>dpkg --verify</c> checks.</summary>
    private string Digests( )
    {
        var text = new StringBuilder( );
        var files = Input
            .Entries( )
            .Where( entry => !entry.Folder && new FileInfo( Input.Root + entry.Path ).LinkTarget is null );

        foreach ( var file in files )
        {
            using var stream = File.OpenRead( Input.Root + file.Path );
            text.Append( Convert.ToHexStringLower( MD5.HashData( stream ) ) + "  " + file.Path[1..] + "\n" );
        }

        return text.ToString( );
    }

    private static void Field( StringBuilder text, string name, string value )
    {
        if ( value.Length > 0 )
        {
            text.Append( name + ": " + value + "\n" );
        }
    }

    private static void WriteControlFile( string path, string text )
    {
        File.WriteAllText( path, text, new UTF8Encoding( false ) );
        FileModes.Set( path, ReleaseTarball.ReadableMode );
    }
}
