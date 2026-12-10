using System.Formats.Tar;
using System.IO.Compression;
using System.Text.Json;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

/// <summary>
/// The committed identity, which is Wayscriber's; the SharpMarker identity the app shipped under before, which is not; Wayscriber's on the
/// Rust project's release page; and release archives laid out as the packaging contract says. The two derived identities carry no version
/// of their own, whichever version the committed one carries, so a test gives them the version it means.
/// </summary>
internal static class PackagingFixtures
{
    internal const string Version = "1.2.3";

    internal const UnixFileMode Executable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                                             UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead |
                                             UnixFileMode.OtherExecute;

    internal const UnixFileMode Readable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    private static readonly JsonSerializerOptions Camel = new( ) { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    internal sealed record Item( string Path, TarEntryType Type, UnixFileMode Mode, string LinkTarget = "" );

    /// <summary>One entry of a written archive: its type, mode, link target, owner and, for a file, its text.</summary>
    internal sealed record Archived( TarEntryType Type, UnixFileMode Mode, string LinkTarget, int Uid, DateTimeOffset Time, string? Text );

    internal static PackageIdentity Default => PackageIdentity.Load( Path.Combine( Workspace.Repository, PackageIdentity.DefaultPath ) );

    /// <summary>An identity that is not Wayscriber's: the names the app had before it took Wayscriber's, which may not borrow them.</summary>
    internal static PackageIdentity SharpMarker => Default with
    {
        Version = null,
        Package = "sharpmarker",
        Binary = "sharpmarker",
        ConfiguratorBinary = "sharpmarker-configurator",
        AppId = "sharpmarker",
        Service = "sharpmarker.service",
        DesktopFile = "sharpmarker.desktop",
        ConfiguratorDesktopFile = "sharpmarker-configurator.desktop",
        Icon = "sharpmarker",
        DisplayName = "SharpMarker",
        Homepage = "https://github.com/devmobasa/sharpmarker-next",
        Releases = "https://github.com/devmobasa/sharpmarker-next/releases"
    };

    internal static PackageIdentity Wayscriber => Default with
    {
        Version = null,
        Package = "wayscriber",
        Binary = "wayscriber",
        ConfiguratorBinary = "wayscriber-configurator",
        AppId = "wayscriber",
        Service = "wayscriber.service",
        DesktopFile = "wayscriber.desktop",
        ConfiguratorDesktopFile = "wayscriber-configurator.desktop",
        Icon = "wayscriber",
        DisplayName = "Wayscriber",
        Homepage = "https://wayscriber.com",
        Releases = "https://github.com/devmobasa/wayscriber/releases"
    };

    internal const string Commit = "0123456789abcdef0123456789abcdef01234567";

    /// <summary>A clean release revision tagged v1.2.3, committed at a fixed time.</summary>
    internal static SourceRevision Tagged => new( Commit, "v" + Version, Development: false, DateTimeOffset.FromUnixTimeSeconds( 1_700_000_000 ) );

    internal static string WriteIdentity( Workspace folder, PackageIdentity identity ) =>
        folder.Write( "identity.json", JsonSerializer.Serialize( identity, Camel ) );

    /// <summary>
    /// Two published folders as the Native AOT publishes leave them, with stand-ins for the executables that print their version, a native
    /// library and one set of notices in each.
    /// </summary>
    internal static PublishedExecutables Published( Workspace folder )
    {
        var published = new PublishedExecutables( Path.Combine( folder.Root, "publish/app" ), Path.Combine( folder.Root, "publish/configurator" ) );
        WritePublished( published.AppFolder, NativePublish.AppExecutable, "Wayscriber " + Version + "+" + Commit );
        WritePublished( published.ConfiguratorFolder, NativePublish.ConfiguratorExecutable, Version + "+" + Commit );

        return published;
    }

    /// <summary>A published folder: an executable that reports <paramref name="report"/> for <c>--version</c>, a native library and notices.</summary>
    internal static void WritePublished( string directory, string executable, string report )
    {
        WriteExecutable( Path.Combine( directory, executable ), "#!/bin/sh\nprintf '%s\\n' '" + report + "'\n" );
        File.WriteAllText( Path.Combine( directory, "libSkiaSharp.so" ), "native library stand-in" );
        File.WriteAllText( Path.Combine( directory, "LICENSE" ), "MIT License stand-in" );
        File.WriteAllText( Path.Combine( directory, "THIRD-PARTY-NOTICES.md" ), "# Third-party notices stand-in" );

        Directory.CreateDirectory( Path.Combine( directory, "licenses" ) );
        File.WriteAllText( Path.Combine( directory, "licenses/SkiaSharp-MIT.txt" ), "SkiaSharp licence stand-in" );
    }

    /// <summary>Stages and writes the release archive of <paramref name="identity"/> from <see cref="Published"/> into <c>dist</c>.</summary>
    internal static async Task<string> BuildArchive( Workspace folder, PackageIdentity identity, SourceRevision? source = null )
    {
        var staging = new ArchiveStaging( identity, Version, source ?? Tagged, Workspace.Repository );
        var output = Directory.CreateDirectory( Path.Combine( folder.Root, "dist" ) ).FullName;

        return await staging.Build( Published( folder ), Path.Combine( folder.Root, "stage" ), output, ReleaseArchive.X8664 );
    }

    internal static void WriteExecutable( string path, string text )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        File.WriteAllText( path, text );
        FileModes.Set( path, Executable );
    }

    /// <summary>Every item the contract asks for, below the top directory, for a release of <paramref name="identity"/>.</summary>
    internal static List<Item> Contract( PackageIdentity identity )
    {
        var library = "lib/" + identity.Package;
        var licences = "share/licenses/" + identity.Package;

        return
        [
            new( "bin", TarEntryType.Directory, Executable ),
            new( "bin/" + identity.Binary, TarEntryType.SymbolicLink, Executable, $"../{library}/{identity.Binary}" ),
            new( "bin/" + identity.ConfiguratorBinary, TarEntryType.SymbolicLink, Executable, $"../{library}/configurator/wayscriber-configurator" ),
            new( $"{library}/{identity.Binary}", TarEntryType.RegularFile, Executable ),
            new( $"{library}/libSkiaSharp.so", TarEntryType.RegularFile, Executable ),
            new( $"{library}/configurator/wayscriber-configurator", TarEntryType.RegularFile, Executable ),
            new( "lib/systemd/user/" + identity.Service, TarEntryType.RegularFile, Readable ),
            new( "share/applications/" + identity.DesktopFile, TarEntryType.RegularFile, Readable ),
            new( "share/applications/" + identity.ConfiguratorDesktopFile, TarEntryType.RegularFile, Readable ),
            new( $"share/icons/hicolor/scalable/apps/{identity.Icon}.svg", TarEntryType.RegularFile, Readable ),
            new( $"share/icons/hicolor/64x64/apps/{identity.Icon}.png", TarEntryType.RegularFile, Readable ),
            new( licences + "/LICENSE", TarEntryType.RegularFile, Readable ),
            new( licences + "/THIRD-PARTY-NOTICES.md", TarEntryType.RegularFile, Readable ),
            new( licences + "/licenses/SkiaSharp-MIT.txt", TarEntryType.RegularFile, Readable ),
            new( $"share/doc/{identity.Package}/README.md", TarEntryType.RegularFile, Readable ),
            new( $"share/bash-completion/completions/{identity.Binary}", TarEntryType.RegularFile, Readable ),
            new( $"share/zsh/site-functions/_{identity.Binary}", TarEntryType.RegularFile, Readable ),
            new( $"share/fish/vendor_completions.d/{identity.Binary}.fish", TarEntryType.RegularFile, Readable )
        ];
    }

    /// <summary>The entries of a release archive keyed by their path below the top directory, which is keyed as the empty path.</summary>
    internal static Dictionary<string, Archived> ReadArchive( string archive )
    {
        var entries = new Dictionary<string, Archived>( StringComparer.Ordinal );
        using var file = File.OpenRead( archive );
        using var gzip = new GZipStream( file, CompressionMode.Decompress );
        using var reader = new TarReader( gzip );
        while ( reader.GetNextEntry( ) is { } entry )
        {
            var name = entry.Name.TrimEnd( '/' );
            var relative = name.Contains( '/', StringComparison.Ordinal ) ? name[(name.IndexOf( '/', StringComparison.Ordinal ) + 1)..] : "";
            entries.Add( relative, new Archived( entry.EntryType, entry.Mode, entry.LinkName, entry.Uid, entry.ModificationTime, Text( entry ) ) );
        }

        return entries;
    }

    private static string? Text( TarEntry entry )
    {
        if ( entry.DataStream is null )
        {
            return null;
        }

        using var text = new StreamReader( entry.DataStream );

        return text.ReadToEnd( );
    }

    /// <summary>Writes the items as a gzip-compressed tar below <paramref name="top"/>, each file holding its own path.</summary>
    internal static void WriteArchive( string path, string top, IEnumerable<Item> items )
    {
        using var file = File.Create( path );
        using var gzip = new GZipStream( file, CompressionLevel.Fastest );
        using var writer = new TarWriter( gzip, TarEntryFormat.Pax );

        writer.WriteEntry( new PaxTarEntry( TarEntryType.Directory, top + "/" ) { Mode = Executable } );
        foreach ( var item in items )
        {
            writer.WriteEntry( Entry( top, item ) );
        }
    }

    private static PaxTarEntry Entry( string top, Item item )
    {
        var entry = new PaxTarEntry( item.Type, $"{top}/{item.Path}" ) { Mode = item.Mode };
        if ( item.Type is TarEntryType.SymbolicLink )
        {
            entry.LinkName = item.LinkTarget;
        }

        if ( item.Type is TarEntryType.RegularFile )
        {
            entry.DataStream = new MemoryStream( System.Text.Encoding.UTF8.GetBytes( item.Path ) );
        }

        return entry;
    }
}
