#:project ../src/SharpMarker.WindowsLauncher/SharpMarker.WindowsLauncher.csproj
using System.ComponentModel;
using SharpMarker.Config;
using SharpMarker.WindowsLauncher;

if ( args is ["--help"] or [] )
{
    Console.WriteLine( "Publish: dotnet run --file tools/PublishWindowsPreview.cs -- OUTPUT" );
    Console.WriteLine( $"Publishes {BuildInfo.ProductName} for win-x64, its Settings companion and launcher into OUTPUT, which must not exist yet." );
    Console.WriteLine( "Release steps: --unsealed OUTPUT publishes without sealing; --unsigned BUNDLE lists the executables and libraries without an " +
                       "Authenticode signature; --seal BUNDLE seals a signed bundle; --archive BUNDLE ARCHIVE writes a sealed bundle's zip and its .sha256." );

    return args.Length == 0 ? 2 : 0;
}

// This file is in tools/. Each publish runs from the repository root with the .NET host that runs this file.
var tools = AppContext.GetData( "EntryPointFileDirectoryPath" ) as string;
var repository = Path.GetDirectoryName( tools );
if ( repository is null )
{
    throw new InvalidOperationException( "Run this file with dotnet run --file." );
}

var dotnet = Environment.GetEnvironmentVariable( "DOTNET_HOST_PATH" ) is { Length: > 0 } host ? host : "dotnet";
try
{
    switch ( args )
    {
        case ["--unsealed", var unsealed]:
            Console.WriteLine( new WindowsPreviewPublisher( repository, dotnet ).Publish( unsealed, seal: false ) );

            return 0;
        case ["--unsigned", var bundle]:
            foreach ( var path in WindowsReleaseFiles.Unsigned( bundle ) )
            {
                Console.WriteLine( path );
            }

            return 0;
        case ["--seal", var bundle]:
            return Seal( bundle );
        case ["--archive", var bundle, var archive]:
            // On Windows, sealing a sealed bundle checks it against its inventory and writes nothing.
            if ( OperatingSystem.IsWindows( ) )
            {
                WindowsPreviewInstallation.SealPublishedBundle( bundle );
            }

            Console.WriteLine( $"{WindowsReleaseFiles.Archive( bundle, archive )}  {archive}" );

            return 0;
        case [var output] when !output.StartsWith( '-' ):
            Console.WriteLine( new WindowsPreviewPublisher( repository, dotnet ).Publish( output ) );

            return 0;
    }

    Console.Error.WriteLine( "Pass one publish destination or one release step. Run with --help for syntax." );

    return 2;
}
catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception or
                                 ArgumentException or InvalidDataException or BadImageFormatException )
{
    Console.Error.WriteLine( error.Message );

    return 1;
}

// The seal reads Windows file metadata, as the installer does when it checks the bundle.
static int Seal( string bundle )
{
    if ( !OperatingSystem.IsWindows( ) )
    {
        Console.Error.WriteLine( $"Seal the {BuildInfo.ProductName} bundle on Windows." );

        return 2;
    }

    WindowsPreviewInstallation.SealPublishedBundle( bundle );
    Console.WriteLine( bundle );

    return 0;
}
