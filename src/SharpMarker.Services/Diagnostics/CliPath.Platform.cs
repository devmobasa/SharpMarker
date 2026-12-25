using System.Runtime.Versioning;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Foundation;

namespace SharpMarker.Services.Diagnostics;

public static partial class CliPath
{
    private const char WindowsSeparator = ';';

    private const string UnixLocalDirectory = ".local";

    private const string UnixShareDirectory = "share";

    private const string BinDirectory = "bin";

    private const string MacCodeDirectory = "MacOS";

    private const string MacContentsDirectory = "Contents";

    private const string MacBundleExtension = ".app";

    private const string MacSystemApplications = "/Applications";

    private const string MacApplicationsDirectory = "Applications";

    private const string MacInfoPlist = "Info.plist";

    private const string WindowsEnvironmentKey = "Environment";

    private const string WindowsPathExtensions = "PATHEXT";

    private const string WindowsDefaultPathExtensions = ".COM;.EXE;.BAT;.CMD";

    private const string PowerShellScriptExtension = ".ps1";

    private const UnixFileMode ExecuteBits = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

    private static string BundleExecutable( string name ) =>
        Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", name ) );

    private static string? ReadMacVersion( string executable )
    {
        var contents = MacBundleContents( executable );
        if ( contents is null )
        {
            return null;
        }

        var path = Path.Combine( contents.FullName, MacInfoPlist );
        using var input = File.OpenRead( path );
        using var reader = XmlReader.Create( input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore } );
        var dictionary = XDocument.Load( reader ).Root?.Element( "dict" );

        var key = dictionary
            ?.Elements( "key" )
            .FirstOrDefault( item => item.Value == "CFBundleShortVersionString" );

        var value = key
            ?.ElementsAfterSelf( )
            .FirstOrDefault( );

        return value is not null && value.Name == "string" ? value.Value : null;
    }

    private static DirectoryInfo? MacBundleContents( string executable )
    {
        var code = Directory.GetParent( executable );
        if ( code is not { Name: MacCodeDirectory, Parent: { Name: MacContentsDirectory, Parent: { } bundle } contents } ||
             Path.GetFileName( executable ) != BuildInfo.ProductName ||
             !bundle.Name.EndsWith( MacBundleExtension, StringComparison.OrdinalIgnoreCase ) )
        {
            return null;
        }

        return contents;
    }

    private static bool IsInstalledMacBundle( string executable, string home )
    {
        var applications = MacBundleContents( executable )?.Parent?.Parent?.FullName;
        if ( applications is null )
        {
            return false;
        }

        return applications == MacSystemApplications ||
               applications == Path.Combine( NativeFiles.ResolvePath( home ), MacApplicationsDirectory );
    }

    private static CliPathResult InstallOnMac( )
    {
        var source = BundleExecutable( BuildInfo.ProductName );
        if ( !IsRunnable( source, windows: false ) )
        {
            return new( CliPathOutcome.Unavailable );
        }

        var home = Environment.GetFolderPath( Environment.SpecialFolder.UserProfile );
        if ( home.Length > 0 )
        {
            return InstallMac( source, home, MacFolders( ) );
        }

        return new( CliPathOutcome.Unavailable );
    }

    private static IEnumerable<string> MacFolders( ) => PathEntries( Environment.GetEnvironmentVariable( EnvironmentNames.PATH ), Path.PathSeparator );

    [SupportedOSPlatform( OsPlatformNames.Windows )]
    private static CliPathResult InstallOnWindows( )
    {
        using var environment = Registry.CurrentUser.CreateSubKey( WindowsEnvironmentKey );
        if ( environment is null )
        {
            return new( CliPathOutcome.Failed );
        }

        var previous = environment.GetValue( EnvironmentNames.PATH, null, RegistryValueOptions.DoNotExpandEnvironmentNames );
        if ( previous is not (null or string) )
        {
            return new( CliPathOutcome.Failed );
        }

        var raw = ( string? ) previous;
        var kind = raw is null ? RegistryValueKind.ExpandString : environment.GetValueKind( EnvironmentNames.PATH );

        return InstallWindows( AppContext.BaseDirectory, WindowsFolders( ), raw, value => environment.SetValue( EnvironmentNames.PATH, value, kind ) );
    }

    private static string WindowsVersionFile( string command )
    {
        var bin = Directory.GetParent( command );
        if ( bin?.Parent is not { } root || !string.Equals( bin.Name, WindowsBundlePath.ConsoleFolder, StringComparison.OrdinalIgnoreCase ) )
        {
            return command;
        }

        var pointer = Path.Combine( root.FullName, WindowsBundlePath.PointerFile );
        if ( File.Exists( pointer ) )
        {
            var (active, _) = WindowsBundlePath.ReadPointer( pointer );

            return Path.Combine( WindowsBundlePath.Version( root.FullName, active ), WindowsBundlePath.Executable );
        }

        var direct = Path.Combine( WindowsBundlePath.DirectBundle( root.FullName ), WindowsBundlePath.Executable );

        return File.Exists( direct ) ? direct : command;
    }

    [SupportedOSPlatform( OsPlatformNames.Windows )]
    private static IEnumerable<string> WindowsFolders( )
    {
        var system = Environment.GetEnvironmentVariable( EnvironmentNames.PATH, EnvironmentVariableTarget.Machine );
        var user = Environment.GetEnvironmentVariable( EnvironmentNames.PATH, EnvironmentVariableTarget.User );

        return PathEntries( system, WindowsSeparator )
            .Concat( PathEntries( user, WindowsSeparator ) );
    }

    private static string[] WindowsCommandNames( )
    {
        var extensions = Environment.GetEnvironmentVariable( WindowsPathExtensions ) ?? WindowsDefaultPathExtensions;

        return [.. extensions
            .Split( WindowsSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries )
            .Where( extension => extension.StartsWith( '.' ) && extension[1..].All( char.IsAsciiLetterOrDigit ) )
            .Prepend( PowerShellScriptExtension )
            .Distinct( StringComparer.OrdinalIgnoreCase )
            .Select( extension => string.Concat( SharpMarker.Config.ProtocolNames.AppId, extension.ToLowerInvariant( ) ) )];
    }

    private static IEnumerable<string> PathEntries( string? path, char separator )
    {
        return (path ?? "")
            .Split( separator, StringSplitOptions.RemoveEmptyEntries )
            .Select( entry => separator == WindowsSeparator ? entry.Trim( ).Trim( '"' ) : entry )
            .Where( Path.IsPathFullyQualified )
            .Select( Path.TrimEndingDirectorySeparator );
    }

}
