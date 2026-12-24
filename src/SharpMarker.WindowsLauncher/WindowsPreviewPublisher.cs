using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.WindowsLauncher;

/// <summary>
/// Publishes the self-contained win-x64 app, its Settings companion and the single-file launchers into a stage beside the
/// destination. The stage becomes the destination only after every publish succeeds, each app has its executable, runtime and notices, and,
/// on Windows, the installer's checks have sealed the bundle's file inventory.
/// </summary>
public sealed class WindowsPreviewPublisher
{
    private readonly string _repository;

    private readonly string _dotnet;

    private readonly Func<ProcessStartInfo, int> _run;

    private readonly Action<string> _seal;

    /// <summary>Publishes the projects of <paramref name="repository"/> with the .NET host <paramref name="dotnet"/>.</summary>
    public WindowsPreviewPublisher( string repository, string dotnet ) : this( repository, dotnet, RunToExit, SealOnWindows )
    {
    }

    internal WindowsPreviewPublisher( string repository, string dotnet, Func<ProcessStartInfo, int> run, Action<string> seal )
    {
        _repository = repository;
        _dotnet = dotnet;
        _run = run;
        _seal = seal;
    }

    /// <summary>
    /// Publishes a new bundle at <paramref name="output"/>, which must not exist yet, and returns its full path. A release passes
    /// <paramref name="seal"/> false to sign the bundle first and seal it afterwards.
    /// </summary>
    public string Publish( string output, bool seal = true )
    {
        // Without its trailing separator, the destination's parent is the folder above it rather than the destination itself.
        var destination = Path.TrimEndingDirectorySeparator( Path.GetFullPath( output ) );
        if ( Path.Exists( destination ) )
        {
            throw new IOException( $"The publish destination already exists: {destination}" );
        }

        // A root directory always exists, so the destination has a parent.
        var parent = Path.GetDirectoryName( destination )!;
        Directory.CreateDirectory( parent );
        var stage = Path.Combine( parent, $"{StagePrefix}{Guid.NewGuid( )}" );
        PublishProject( PreviewProject, stage );
        RenameExecutable( stage, WindowsPreviewLayout.PreviewApp, WindowsPreviewLayout.PreviewFile );
        var companion = Path.Combine( stage, ConfiguratorProfileNames.CompanionDirectory );
        PublishProject( CompanionProject, companion );
        RenameExecutable( companion, ConfiguratorProfileNames.Executable, WindowsPreviewLayout.CompanionFile );
        var launchers = Path.Combine( stage, WindowsPreviewLayout.LauncherFolder );
        PublishProject( LauncherProject, launchers, LauncherProperties );

        var console = Path.Combine( launchers, WindowsBundlePath.ConsoleFolder );
        PublishProject( LauncherProject, console, [.. LauncherProperties, "-p:WindowsConsoleLauncher=true"] );
        RenameExecutable( console, WindowsPreviewLayout.ConsoleApp, WindowsBundlePath.Executable );

        foreach ( var file in RequiredFiles.Concat( NoticeFiles( ) ) )
        {
            if ( !File.Exists( Path.Combine( stage, file ) ) )
            {
                throw new IOException( $"Incomplete {BuildInfo.ProductName} bundle. Missing {file} in {stage}" );
            }
        }

        RefuseMacAssemblies( stage );

        if ( seal )
        {
            Seal( stage );
        }

        Directory.Move( stage, destination );

        return destination;
    }

    /// <summary>The licence, the third-party index and every text it links, beside the app and beside its Settings companion.</summary>
    private IEnumerable<string> NoticeFiles( )
    {
        var texts = Directory
            .EnumerateFiles( Path.Combine( _repository, LicensesFolder ), LicenseTexts )
            .Select( text => Path.Join( LicensesFolder, Path.GetFileName( text ) ) );

        return new[] { License, NoticeIndex }
            .Concat( texts )
            .SelectMany( notice => new[] { notice, Path.Join( ConfiguratorProfileNames.CompanionDirectory, notice ) } );
    }

    /// <summary>A Windows bundle carries no Mac assembly; one there means a Mac project reached the Windows build.</summary>
    private static void RefuseMacAssemblies( string stage )
    {
        foreach ( var file in Directory.EnumerateFiles( stage, "*", SearchOption.AllDirectories ) )
        {
            if ( MacAssemblies.Contains( Path.GetFileName( file ), StringComparer.OrdinalIgnoreCase ) )
            {
                throw new IOException( $"The {BuildInfo.ProductName} Windows bundle must not carry {Path.GetRelativePath( stage, file )}." );
            }
        }
    }

    private void Seal( string stage )
    {
        try
        {
            _seal( stage );
        }
        catch ( Exception error ) when ( error is IOException or InvalidDataException or UnauthorizedAccessException or BadImageFormatException )
        {
            throw new IOException( $"The staged {BuildInfo.ProductName} bundle could not be validated. {error.Message}", error );
        }
    }

    /// <summary>Runs from the repository root, so its global.json selects the pinned SDK.</summary>
    private void PublishProject( string project, string output, params string[] properties )
    {
        var start = new ProcessStartInfo( _dotnet,
            ["publish", project, "-c", "Release", "-r", RuntimeIdentifier, "--self-contained", "true", "--output", output, .. properties] )
        {
            WorkingDirectory = _repository
        };

        if ( _run( start ) != 0 )
        {
            throw new InvalidOperationException( $"Publish failed for {project}" );
        }
    }

    /// <summary>
    /// Gives a published app's executable its bundle name. The executable finds its assembly by the name built into it, so only the
    /// file name a user sees changes. A publish that wrote no executable is reported below as an incomplete bundle.
    /// </summary>
    private static void RenameExecutable( string folder, string assembly, string executable )
    {
        var published = Path.Combine( folder, $"{assembly}.exe" );
        if ( File.Exists( published ) )
        {
            File.Move( published, Path.Combine( folder, executable ) );
        }
    }

    private static int RunToExit( ProcessStartInfo start )
    {
        using var process = Process.Start( start );
        if ( process is null )
        {
            throw new InvalidOperationException( $"Could not start {start.FileName}" );
        }

        process.WaitForExit( );

        return process.ExitCode;
    }

    /// <summary>The seal reads Windows file metadata. A bundle published on another host is checked when it is installed.</summary>
    private static void SealOnWindows( string stage )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            WindowsPreviewInstallation.SealPublishedBundle( stage );
        }
    }

    private const string StagePrefix = "wayscriber-stage-";

    private const string RuntimeIdentifier = "win-x64";

    private const string RuntimeLibrary = "coreclr.dll";

    private const string License = "LICENSE";

    private const string NoticeIndex = "THIRD-PARTY-NOTICES.md";

    private const string LicensesFolder = "licenses";

    private const string LicenseTexts = "*.txt";

    /// <summary>The Mac app's assemblies, which only the Mac app ships.</summary>
    private static readonly string[] MacAssemblies = ["SharpMarker.Platform.Mac.dll", "SharpMarker.App.Mac.dll"];

    private static readonly string PreviewProject = Path.Join( "src", "SharpMarker.App.Windows", "SharpMarker.App.Windows.csproj" );

    private static readonly string CompanionProject = Path.Join( "src", "SharpMarker.Configurator", "SharpMarker.Configurator.csproj" );

    private static readonly string LauncherProject = Path.Join( "src", "SharpMarker.WindowsLauncher", "SharpMarker.WindowsLauncher.csproj" );

    private static readonly string[] LauncherProperties =
        ["-p:PublishSingleFile=true", "-p:IncludeNativeLibrariesForSelfExtract=true", "-p:DebugType=None"];

    private static readonly string[] RequiredFiles =
    [
        WindowsPreviewLayout.PreviewFile, RuntimeLibrary,
        Path.Join( ConfiguratorProfileNames.CompanionDirectory, WindowsPreviewLayout.CompanionFile ),
        Path.Join( ConfiguratorProfileNames.CompanionDirectory, RuntimeLibrary ),
        Path.Join( WindowsPreviewLayout.LauncherFolder, WindowsPreviewLayout.LauncherFile ),
        WindowsBundlePath.Console( WindowsPreviewLayout.LauncherFolder )
    ];
}
