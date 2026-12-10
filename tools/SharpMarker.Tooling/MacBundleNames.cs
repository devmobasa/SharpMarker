using SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>
/// The names the Mac app ships under. Finder, the Dock and Activity Monitor show the bundle and its executable by the product name,
/// and macOS keys the app's preferences, saved window state and privacy permissions, such as Screen Recording, by its identifier.
/// </summary>
public static class MacBundleNames
{
    /// <summary>The bundle identifier. Every release keeps it, so macOS keeps the app's settings and permissions across updates.</summary>
    public const string Identifier = "cs.wayscriber.mac";

    /// <summary>The bundle folder, which Finder and the Dock show as the app's name.</summary>
    public const string App = $"{BuildInfo.ProductName}.app";

    /// <summary>The main executable in the bundle's code folder, which Activity Monitor shows.</summary>
    public const string Executable = BuildInfo.ProductName;

    /// <summary>
    /// The executable the publish writes, named after the app's assembly. The bundle renames it to <see cref="Executable"/>; the
    /// executable still starts the assembly whose name was built into it.
    /// </summary>
    public const string PublishedExecutable = "SharpMarker.DesktopPreview.Mac";

    /// <summary>The bundle's top folder, which holds Info.plist, the code and the resources.</summary>
    public const string Contents = "Contents";

    /// <summary>The bundle's code folder inside <see cref="Contents"/>, which holds every Mach-O file.</summary>
    public const string Code = "MacOS";

    /// <summary>
    /// The app icon in the bundle's resources, which <c>CFBundleIconFile</c> names. Finder, the Dock and System Settings show it; without
    /// it macOS shows a blank placeholder.
    /// </summary>
    public const string Icon = "AppIcon.icns";

    /// <summary>The icon's source, rendered from the application artwork by <c>tools/RenderMacAppIcon.cs</c>.</summary>
    public const string IconSource = $"{ArchiveStaging.IconFolder}/{ArchiveStaging.ApplicationIcons}.icns";

    /// <summary>The main executable of the bundle at <paramref name="app"/>.</summary>
    public static string ExecutableIn( string app ) => Path.Combine( app, Contents, Code, Executable );
}
