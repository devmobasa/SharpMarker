namespace SharpMarker.Tooling;

/// <summary>How the release reaches what it needs: an ELF <c>NEEDED</c> library, a library it loads with dlopen, a program or a file.</summary>
public enum NeedKind
{
    Linked,
    Loaded,
    Program,
    File
}

/// <summary>One thing the release needs from the system and the package that provides it on Debian and Ubuntu, and on Fedora.</summary>
public sealed record SystemPackage( NeedKind Kind, string Need, string Debian, string Rpm );

/// <summary>A package's relations in one format: hard dependencies, recommendations and suggestions.</summary>
public sealed record PackageRelations( IReadOnlyList<string> Depends, IReadOnlyList<string> Recommends, IReadOnlyList<string> Suggests );

/// <summary>
/// The dependencies of the deb and rpm, as Wayscriber's nfpm definitions list them per format. The linked part comes from an ELF check of
/// the published files: every <c>NEEDED</c> library must have a row here, and glibc gets the highest <c>GLIBC_</c> version they need. The
/// rest cannot be read from the binaries, because it is loaded with dlopen or run as a program; the AUR recipe lists the same needs.
/// </summary>
public static class PackageDependencies
{
    /// <summary>
    /// The newest glibc a release may need: Ubuntu 24.04 LTS's, the release workflow's runner and the oldest distribution the packages
    /// support. Wayscriber holds its release binaries to the same floor.
    /// </summary>
    public const string MaximumGlibc = "2.39";

    public const string GlibcPrefix = "GLIBC_";

    private const string DebianGlibc = "libc6";

    private const string RpmGlibc = "glibc";

    /// <summary>The ELF <c>NEEDED</c> libraries a release may have. A new one fails the package build until it gets a row.</summary>
    public static IReadOnlyList<SystemPackage> Linked { get; } =
    [
        new( NeedKind.Linked, "ld-linux-aarch64.so.1", DebianGlibc, RpmGlibc ),
        new( NeedKind.Linked, "ld-linux-x86-64.so.2", DebianGlibc, RpmGlibc ),
        new( NeedKind.Linked, "libc.so.6", DebianGlibc, RpmGlibc ),
        new( NeedKind.Linked, "libdl.so.2", DebianGlibc, RpmGlibc ),
        new( NeedKind.Linked, "libm.so.6", DebianGlibc, RpmGlibc ),
        new( NeedKind.Linked, "libpthread.so.0", DebianGlibc, RpmGlibc ),
        new( NeedKind.Linked, "librt.so.1", DebianGlibc, RpmGlibc ),
        new( NeedKind.Linked, "libfontconfig.so.1", "libfontconfig1", "fontconfig" ), // libSkiaSharp.so; FreeType is built into it
        new( NeedKind.Linked, "libgcc_s.so.1", "libgcc-s1", "libgcc" ),
        new( NeedKind.Linked, "libstdc++.so.6", "libstdc++6", "libstdc++" ) // libSkiaSharp.so and libHarfBuzzSharp.so
    ];

    /// <summary>Hard dependencies the binaries cannot show: libraries loaded with dlopen, programs run for every user, and files.</summary>
    public static IReadOnlyList<SystemPackage> Required { get; } =
    [
        new( NeedKind.Loaded, "libwayland-client.so.0", "libwayland-client0", "libwayland-client" ), // the overlay's Wayland connection
        new( NeedKind.Loaded, "libxkbcommon.so.0", "libxkbcommon0", "libxkbcommon" ), // the overlay's keyboard layouts
        // The HTTPS update check. .NET loads libssl.so.4, .3 or .1.1, whichever is there: Fedora 45's openssl-libs is OpenSSL 4.
        new( NeedKind.Loaded, "libssl.so", "libssl3t64 | libssl3", "openssl-libs" ),
        // The Configurator's globalization; the overlay is built with invariant globalization. Debian names ICU by its version: 74 is in
        // Ubuntu 24.04, 76 in Debian 13, 78 in Ubuntu 26.04 and 72 in Debian 12. A new release needs its version here and its image in
        // PackageInstallTest.
        new( NeedKind.Loaded, "libicuuc.so", "libicu74 | libicu76 | libicu78 | libicu72", "libicu" ),
        // Avalonia's X11 backend in the Configurator, which runs under Xwayland.
        new( NeedKind.Loaded, "libICE.so.6", "libice6", "libICE" ),
        new( NeedKind.Loaded, "libSM.so.6", "libsm6", "libSM" ),
        new( NeedKind.Loaded, "libX11.so.6", "libx11-6", "libX11" ),
        new( NeedKind.Loaded, "libXcursor.so.1", "libxcursor1", "libXcursor" ),
        new( NeedKind.Loaded, "libXext.so.6", "libxext6", "libXext" ),
        new( NeedKind.Loaded, "libXfixes.so.3", "libxfixes3", "libXfixes" ),
        new( NeedKind.Loaded, "libXi.so.6", "libxi6", "libXi" ),
        new( NeedKind.Loaded, "libXrandr.so.2", "libxrandr2", "libXrandr" ),
        new( NeedKind.Program, "wl-copy", "wl-clipboard", "wl-clipboard" ), // wl-copy and wl-paste: every clipboard action
        new( NeedKind.File, "/usr/share/icons/hicolor/index.theme", "hicolor-icon-theme", "hicolor-icon-theme" ) // the icon folders
    ];

    /// <summary>Installed by default where the format allows it: the Configurator on Wayland, its file pickers, links and notices.</summary>
    public static IReadOnlyList<SystemPackage> Recommended { get; } =
    [
        new( NeedKind.Program, "Xwayland", "xwayland", "xorg-x11-server-Xwayland" ), // run the Configurator on a Wayland desktop
        new( NeedKind.Loaded, "libgtk-3.so.0", "libgtk-3-0t64 | libgtk-3-0", "gtk3" ), // file and folder pickers in the Configurator
        new( NeedKind.Program, "xdg-open", "xdg-utils", "xdg-utils" ), // open files and links without the desktop portal
        new( NeedKind.Program, "notify-send", "libnotify-bin", "libnotify" ), // desktop notifications
        new( NeedKind.Program, "tesseract", "tesseract-ocr", "tesseract" ) // copy text from screen (OCR), as Wayscriber recommends it
    ];

    /// <summary>Optional features the user installs when wanted.</summary>
    public static IReadOnlyList<SystemPackage> Suggested { get; } =
    [
        new( NeedKind.File, "eng.traineddata", "tesseract-ocr-eng", "tesseract-langpack-eng" ), // English language data for OCR
        new( NeedKind.Program, "ffmpeg", "ffmpeg", "ffmpeg-free" ), // MP4 and GIF replay export and MP4 screen recordings
        new( NeedKind.Program, "gpu-screen-recorder", "gpu-screen-recorder", "gpu-screen-recorder" ), // screen recording
        new( NeedKind.Program, "pdftoppm", "poppler-utils", "poppler-utils" ), // PDF import
        new( NeedKind.File, "NotoSansCJK", "fonts-noto-cjk", "google-noto-sans-cjk-fonts" ) // the Simplified Chinese interface
    ];

    /// <summary>The <c>NEEDED</c> libraries no row of <see cref="Linked"/> covers.</summary>
    public static IReadOnlyList<string> Unknown( IEnumerable<ElfNeeds> files ) => files
        .SelectMany( file => file.Libraries )
        .Distinct( StringComparer.Ordinal )
        .Where( library => !Linked.Any( row => row.Need == library ) )
        .Order( StringComparer.Ordinal )
        .ToArray( );

    /// <summary>A problem when the files need a newer glibc than <see cref="MaximumGlibc"/>, or null within the floor.</summary>
    public static string? GlibcProblem( IEnumerable<ElfNeeds> files )
    {
        var needed = ElfNeeds.Highest( files, GlibcPrefix );
        if ( needed is null || needed <= Version.Parse( MaximumGlibc ) )
        {
            return null;
        }

        return $"The binaries need glibc {needed}, newer than the release floor {MaximumGlibc} (Ubuntu 24.04 LTS). Build the release on the " +
               "release workflow's runner or an Ubuntu 24.04 container, or build a marked development archive.";
    }

    public static PackageRelations Debian( IReadOnlyCollection<ElfNeeds> files ) =>
        new( Depends( files, row => row.Debian, glibc => $"{DebianGlibc} (>= {glibc})" ), Names( Recommended, row => row.Debian ),
            Names( Suggested, row => row.Debian ) );

    public static PackageRelations Rpm( IReadOnlyCollection<ElfNeeds> files ) =>
        new( Depends( files, row => row.Rpm, glibc => $"{RpmGlibc} >= {glibc}" ), Names( Recommended, row => row.Rpm ), Names( Suggested, row => row.Rpm ) );

    /// <summary>The linked packages of the files, glibc with its version floor, then the required packages, each once.</summary>
    private static IReadOnlyList<string> Depends( IReadOnlyCollection<ElfNeeds> files, Func<SystemPackage, string> name, Func<Version, string> glibc )
    {
        var unknown = Unknown( files );
        if ( unknown.Count > 0 )
        {
            throw new InvalidDataException( "No package is known for these ELF needs; add them to PackageDependencies.Linked: " +
                                            string.Join( ", ", unknown ) );
        }

        var needed = files
            .SelectMany( file => file.Libraries )
            .ToHashSet( StringComparer.Ordinal );

        var version = ElfNeeds.Highest( files, GlibcPrefix );
        var linked = Linked
            .Where( row => needed.Contains( row.Need ) )
            .Select( row => IsGlibc( row ) && version is not null ? glibc( version ) : name( row ) );

        return linked
            .Concat( Required.Select( name ) )
            .Distinct( StringComparer.Ordinal )
            .ToArray( );
    }

    private static bool IsGlibc( SystemPackage row ) => row.Debian == DebianGlibc;

    private static IReadOnlyList<string> Names( IEnumerable<SystemPackage> rows, Func<SystemPackage, string> name ) => rows
        .Select( name )
        .ToArray( );
}
