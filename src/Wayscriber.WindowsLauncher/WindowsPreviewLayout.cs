using Wayscriber.Config;
using Wayscriber.Config.Storage;

namespace Wayscriber.WindowsLauncher;

/// <summary>
/// File names in a published bundle, and the folder the installer puts it in by default. They call no Windows API, so they are checked on
/// any host; the publisher checks them, and the installer and launcher use them on Windows.
/// </summary>
internal static class WindowsPreviewLayout
{
    /// <summary>The app's assembly, whose code files keep this name beside the app's executable.</summary>
    internal const string PreviewApp = "Wayscriber.App.Windows";

    /// <summary>The app's former assembly name before the internal rename, accepted only for already-installed bundles.</summary>
    internal const string FormerPreviewApp = "SharpMarker.App.Windows";

    /// <summary>The app's earlier assembly name, accepted only for already-installed bundles from before the rename.</summary>
    internal const string LegacyPreviewApp = "SharpMarker.WindowsProof";

    /// <summary>The Settings companion's former assembly name, accepted only for already-installed bundles from before the rename.</summary>
    internal const string LegacyCompanionApp = "SharpMarker.Configurator";

    /// <summary>
    /// The app's executable, which Task Manager's details show: the command Linux packages install. The publisher renames the published
    /// executable to it, which still starts the assembly whose name was built into it.
    /// </summary>
    internal const string PreviewFile = WindowsBundlePath.Executable;

    /// <summary>The Settings executable in the bundle's companion folder, renamed in the same way.</summary>
    internal const string CompanionFile = $"{ConfiguratorProfileNames.BundledExecutable}.exe";

    internal const string LauncherFolder = "launcher";

    /// <summary>The sealed bundle's file inventory, which the installer checks a copied or extracted bundle against.</summary>
    internal const string InventoryFile = "windows-preview-files";

    /// <summary>The launcher's assembly name, which the project file sets and its executable and single-file entries take.</summary>
    internal const string LauncherApp = BuildInfo.ProductName;

    internal const string ConsoleApp = $"{LauncherApp}.Console";

    internal const string LauncherFile = $"{LauncherApp}.exe";

    /// <summary>The default installation folder under the user's Local AppData folder.</summary>
    internal static string DefaultRoot( string localAppData ) => Path.Combine( localAppData, ProgramsFolder, BuildInfo.ProductName );

    private const string ProgramsFolder = "Programs";
}
