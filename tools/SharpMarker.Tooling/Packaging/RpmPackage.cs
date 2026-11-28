using System.Globalization;
using System.Text;

namespace SharpMarker.Tooling;

/// <summary>
/// The Fedora package of a release, built with <c>rpmbuild</c> from the release archive's <c>/usr</c> tree. It mirrors Wayscriber's nfpm
/// definition: the same placement under <c>/usr</c>, no scriptlets (Fedora's file triggers refresh the icon and desktop caches), explicit
/// dependencies from <see cref="PackageDependencies"/> instead of rpm's generated ones, which would also advertise the bundled Skia and
/// HarfBuzz libraries to other packages, and the Configurator's name as <c>Provides</c> and <c>Obsoletes</c>.
/// </summary>
public sealed record RpmPackage( PackageInput Input, int Release )
{
    public const string Builder = "rpmbuild";

    private const string Extension = ".rpm";

    private const string SpecFile = "package.spec";

    private const string BuiltFolder = "rpms";

    private const string TopFolder = "rpmbuild";

    private const string TemporaryFolder = "tmp";

    private const string DatabaseFolder = "rpmdb";

    private const string License = "MIT";

    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes( 20 );

    /// <summary>
    /// Folders that the base system or other packages own; the package lists its files there but not the folders. Every other folder of
    /// its tree, including the icon size folders, it owns, so removing it leaves nothing behind.
    /// </summary>
    private static readonly string[] SystemFolders =
    [
        "/usr", "/usr/bin", "/usr/lib", "/usr/lib/systemd", "/usr/lib/systemd/user", "/usr/share", "/usr/share/applications", "/usr/share/doc",
        "/usr/share/icons", "/usr/share/icons/hicolor", "/usr/share/licenses", "/usr/share/pixmaps"
    ];

    public PackageIdentity Identity => Input.Identity;

    public string ReleaseText => Release.ToString( CultureInfo.InvariantCulture );

    public string FileName => $"{Identity.Package}-{Input.Version}-{ReleaseText}.{Input.Architecture}{Extension}";

    public PackageRelations Relations => PackageDependencies.Rpm( Input.Elf.Values.ToArray( ) );

    /// <summary>The spec file. Its <c>%install</c> copies the unpacked tree; its <c>%files</c> lists every entry of it.</summary>
    public string Spec( )
    {
        var relations = Relations;
        var text = new StringBuilder( );
        Tag( text, "Name", Identity.Package );
        Tag( text, "Version", Input.Version );
        Tag( text, "Release", ReleaseText );
        Tag( text, "Summary", Identity.Description );
        Tag( text, "License", License );
        Tag( text, "URL", Identity.Homepage );
        Tag( text, "Packager", Identity.Maintainer );
        Tag( text, "AutoReqProv", "no" );
        Tags( text, "Requires", relations.Depends );
        Tags( text, "Recommends", relations.Recommends );
        Tags( text, "Suggests", relations.Suggests );

        foreach ( var name in DebianPackage.ConfiguratorNames( Identity ) )
        {
            Tag( text, "Provides", $"{name} = {Input.Version}-{ReleaseText}" );
            Tag( text, "Obsoletes", $"{name} < {Input.Version}-{ReleaseText}" );
        }

        text.Append( Body( ) );

        var owned = Input
            .Entries( )
            .Where( IsOwned );

        foreach ( var entry in owned )
        {
            text.Append( entry.Folder ? $"%dir {entry.Path}\n" : entry.Path + "\n" );
        }

        return text.ToString( );
    }

    /// <summary>Writes the spec beside the unpacked tree and builds the package into <paramref name="output"/>.</summary>
    public async Task<string> Build( string work, string output )
    {
        // The spec quotes the tree's path in a shell command and rpm expands % in it, so the path may contain neither.
        if ( Input.Usr.IndexOfAny( ['\'', '%'] ) >= 0 )
        {
            throw new ArgumentException( "An rpm cannot be built in a folder whose path contains ' or %: " + Input.Usr );
        }

        var spec = Path.Combine( work, SpecFile );
        var built = Path.Combine( work, BuiltFolder );
        var temporary = Directory.CreateDirectory( Path.Combine( work, TemporaryFolder ) ).FullName;
        var database = Directory.CreateDirectory( Path.Combine( work, DatabaseFolder ) ).FullName;
        File.WriteAllText( spec, Spec( ), new UTF8Encoding( false ) );

        // Version 4 packages and a zstd payload install with every supported rpm, whatever the building host defaults to.
        string[] arguments =
        [
            "-bb", "--target", Input.Architecture, "--define", "_topdir " + Path.Combine( work, TopFolder ), "--define", "_rpmdir " + built,
            "--define", "_tmppath " + temporary, "--define", "_dbpath " + database,
            "--define", "_build_name_fmt %%{NAME}-%%{VERSION}-%%{RELEASE}.%%{ARCH}.rpm", "--define", "_rpmformat 4",
            "--define", "_binary_payload w19.zstdio", spec
        ];

        var result = await ToolProcess
            .Run( Builder, arguments, work, timeout: BuildTimeout )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( $"rpmbuild exited {result.ExitCode}: {result.Error.Trim( )}" );
        }

        var package = Path.Combine( output, FileName );
        File.Move( Path.Combine( built, FileName ), package, overwrite: true );

        return package;
    }

    private string Body( ) => $$"""

                                %global debug_package %{nil}
                                %global __os_install_post %{nil}
                                %global _build_id_links none

                                %description
                                {{Identity.DisplayName}} draws on Wayland desktops: the {{Identity.Binary}} overlay and daemon and the
                                {{Identity.ConfiguratorBinary}} settings app, Native AOT builds of release {{Input.Version}}.

                                %install
                                mkdir -p %{buildroot}
                                cp -a '{{Input.Usr}}' %{buildroot}/

                                %files
                                %defattr(-,root,root,-)

                                """;

    private static bool IsOwned( InstalledEntry entry ) => !entry.Folder || !SystemFolders.Contains( entry.Path );

    private static void Tag( StringBuilder text, string name, string value ) => text.Append( name + ": " + value + "\n" );

    private static void Tags( StringBuilder text, string name, IEnumerable<string> values )
    {
        foreach ( var value in values )
        {
            Tag( text, name, value );
        }
    }
}
