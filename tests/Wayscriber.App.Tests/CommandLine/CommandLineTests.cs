using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text.Json;
using Wayscriber.App;
using Wayscriber.Config;
using Wayscriber.Services;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

/// <summary>Runs the real command line in a private HOME/XDG profile without WAYLAND_DISPLAY.</summary>
[SupportedOSPlatform( "linux" )]
public sealed partial class CommandLineTests : IDisposable
{
    private static readonly string[] ProfileVariables = ["HOME", "XDG_CONFIG_HOME", "XDG_STATE_HOME", "XDG_DATA_HOME", "XDG_CACHE_HOME", "XDG_RUNTIME_DIR"];

    private readonly StandInTool _root = new( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n", "notify-send" );

    private string? _helperPath;

    private readonly AppPaths _paths;

    public CommandLineTests( )
    {
        _paths = new AppPaths( Profile( "XDG_STATE_HOME" ), Profile( "XDG_CONFIG_HOME" ), Profile( "HOME" ), Profile( "XDG_DATA_HOME" ) );
        Directory.CreateDirectory( Profile( "HOME" ) );
    }

    public void Dispose( ) => _root.Dispose( );

    [Fact]
    public async Task PrintConfigWritesTheMergedLaunchConfigurationAsJsonWithoutTouchingTheProfile( )
    {
        WriteConfig( _paths.Config, """{"schemaVersion":1,"drawing":{"fontSize":30}}""" );

        var result = await Run( "--print-config" );

        Assert.Equal( 0, result.ExitCode );
        using var printed = JsonDocument.Parse( result.Output );
        Assert.Equal( 30, printed
            .RootElement.GetProperty( "drawing" )
            .GetProperty( "fontSize" )
            .GetDouble( ) );

        Assert.Equal( "SIGUSR1", printed
            .RootElement.GetProperty( "daemon" )
            .GetProperty( "activationSignal" )
            .GetString( ) );

        Assert.Equal( "# Source: " + _paths.Config, result.Error.Trim( ) );
        Assert.False( Directory.Exists( _paths.StateDirectory ), "Printing the configuration must not create state or take the profile lock" );
    }

    [Fact]
    public async Task PrintConfigWithoutAFileShowsTheBuiltInDefaults( )
    {
        var result = await Run( "--print-config" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Equal( ConfigurationStore
            .Format( new AppConfig( ).Normalize( ) )
            .Trim( ), result.Output.Trim( ) );

        Assert.Equal( "# Source: built-in defaults", result.Error.Trim( ) );
    }

    [Theory]
    [InlineData( "-c", "~/custom.json" )]
    [InlineData( "--config=~/custom.json" )]
    public async Task PrintConfigReadsTheSelectedFileThroughTheHomeOfTheProfile( params string[] selection )
    {
        var custom = Path.Combine( Profile( "HOME" ), "custom.json" );
        WriteConfig( _paths.Config, """{"schemaVersion":1,"drawing":{"fontSize":30}}""" );
        WriteConfig( custom, """{"schemaVersion":1,"daemon":{"activationSignal":"SIGUSR2"}}""" );

        var result = await Run( ["--print-config", .. selection] );

        Assert.Equal( 0, result.ExitCode );
        using var printed = JsonDocument.Parse( result.Output );
        Assert.Equal( "SIGUSR2", printed
            .RootElement.GetProperty( "daemon" )
            .GetProperty( "activationSignal" )
            .GetString( ) );

        Assert.NotEqual( 30, printed
            .RootElement.GetProperty( "drawing" )
            .GetProperty( "fontSize" )
            .GetDouble( ) );

        Assert.Equal( "# Source: " + custom, result.Error.Trim( ) );
    }

    [Fact]
    public async Task PrintConfigReportsInvalidValuesOnStandardErrorAndFails( )
    {
        WriteConfig( _paths.Config, """{"schemaVersion":1,"drawing":{"fontSize":30,"brush":1},"daemon":{"enabled":"yes"}}""" );

        var result = await Run( "--print-config" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "Configuration issue: UnknownKey at drawing.brush in " + _paths.Config + ".", result.Error );
        Assert.Contains( "Configuration issue: InvalidValue at daemon.enabled in " + _paths.Config + ".", result.Error );
        Assert.Contains( "wayscriber --check-config", result.Error );
        using var printed = JsonDocument.Parse( result.Output );
        Assert.Equal( 30, printed
            .RootElement.GetProperty( "drawing" )
            .GetProperty( "fontSize" )
            .GetDouble( ) );
    }

    [Theory]
    [InlineData( "fontFamily", "\"Wayscriber missing test font 8109\"", "drawing.fontFamily" )]
    [InlineData( "fontCycle", "[\"Sans\",\"Wayscriber missing test font 8109\"]", "drawing.fontCycle.1" )]
    [InlineData( "fontCycle", "[\"Sans\",\"\",\"sans\",\"Wayscriber missing test font 8109\"]", "drawing.fontCycle.3",
        "[\"Sans\",\"Wayscriber missing test font 8109\"]" )]
    public async Task PrintConfigReportsUnknownFontsAtTheirAuthoredKeysAndFails( string key, string value, string diagnosticKey, string? printedValue = null )
    {
        WriteConfig( _paths.Config, "{\"schemaVersion\":1,\"drawing\":{\"" + key + "\":" + value + "}}" );

        var result = await Run( "--print-config" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "Configuration issue: UnknownFont at " + diagnosticKey + " in " + _paths.Config + ".", result.Error );
        using var printed = JsonDocument.Parse( result.Output );
        using var expected = JsonDocument.Parse( printedValue ?? value );
        Assert.True( JsonElement.DeepEquals( expected.RootElement, printed
            .RootElement.GetProperty( "drawing" )
            .GetProperty( key ) ) );

        Assert.False( Directory.Exists( _paths.StateDirectory ) );
    }

    [Fact]
    public async Task PrintConfigFallsBackLikeALaunchWhenTheSelectedFileCannotBeRead( )
    {
        var custom = Path.Combine( _root.Folder, "broken.json" );
        WriteConfig( _paths.Config, """{"schemaVersion":1,"drawing":{"fontSize":30}}""" );
        WriteConfig( custom, "{ not json" );

        var result = await Run( "--print-config", "--config", custom );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "Configuration not read: " + custom + ": InvalidJson.", result.Error );
        Assert.Contains( "# Source: " + _paths.Config, result.Error );
        using var printed = JsonDocument.Parse( result.Output );
        Assert.Equal( 30, printed
            .RootElement.GetProperty( "drawing" )
            .GetProperty( "fontSize" )
            .GetDouble( ) );
    }

    [Fact]
    public async Task SignalDeliversTheActivationToggleToThePrivateDaemonHolder( )
    {
        using var holder = DaemonInstance.TryAcquire( _paths.StateDirectory, daemon: true );
        Assert.NotNull( holder );
        var requests = new ConcurrentQueue<DaemonControl>( );
        holder.RegisterControls( requests.Enqueue );

        var result = await Run( "--signal" );

        Assert.True( result.ExitCode == 0, result.Error );
        Assert.Equal( DaemonControl.Toggle, Assert.Single( requests ) );
    }

    [Theory]
    [InlineData( "--toggle" )]
    [InlineData( "--stop" )]
    [InlineData( "--signal" )]
    public async Task ControlClientsReportThatWayscriberIsNotRunning( string control )
    {
        var result = await Run( control );

        Assert.Equal( 3, result.ExitCode );
        Assert.Contains( "wayscriber --daemon", result.Error );
        Assert.False( Directory.Exists( _paths.StateDirectory ), "A control client must not create the state profile" );
    }

    [Fact]
    public async Task AboutWithoutItsBundledCompanionFailsClearlyAndTouchesNoProfile( )
    {
        var result = await Run( "--about" );

        Assert.Equal( 1, result.ExitCode );
        var bundle = Path.Combine( Path.GetDirectoryName( typeof( LaunchOptions ).Assembly.Location )!, "configurator" );
        Assert.Contains( "About is unavailable: the Configurator companion is missing from " + bundle + ".", result.Error );
        Assert.Contains( "wayscriber --doctor", result.Error );
        Assert.Contains( _paths.Config, result.Output );
        Assert.Contains( _paths.StateDirectory, result.Output );
        Assert.Contains( _paths.Log, result.Output );
        Assert.Contains( Path.Combine( _paths.StateDirectory, "activation.sock" ), result.Output );
        Assert.Contains( "Daemon PID: not running", result.Output );
        Assert.Empty( Directory.EnumerateFileSystemEntries( Profile( "HOME" ) ) );
        foreach ( var variable in ProfileVariables.Where( variable => variable != "HOME" ) )
        {
            Assert.False( Directory.Exists( Profile( variable ) ), variable + " must not be created by --about" );
        }
    }

    [Fact]
    public async Task AboutNeitherTakesNorWaitsForTheDaemonLock( )
    {
        using var holder = DaemonInstance.TryAcquire( _paths.StateDirectory, daemon: true );
        Assert.NotNull( holder );
        var before = Directory
            .EnumerateFileSystemEntries( _paths.StateDirectory, "*", SearchOption.AllDirectories )
            .Order( )
            .ToArray( );

        var result = await Run( "--about" );

        Assert.Equal( 1, result.ExitCode );
        Assert.StartsWith( "About is unavailable: the Configurator companion is missing", result.Error.Trim( ), StringComparison.Ordinal );
        Assert.Equal( before, Directory
            .EnumerateFileSystemEntries( _paths.StateDirectory, "*", SearchOption.AllDirectories )
            .Order( ) );
    }

    [Theory]
    [InlineData( "--about", "--active" )]
    [InlineData( "--toggle", "--about" )]
    [InlineData( "--about", "--print-config" )]
    public async Task AboutCombinationsAreRefusedBeforeAnythingStarts( params string[] arguments )
    {
        var result = await Run( arguments );

        Assert.Equal( 2, result.ExitCode );
        Assert.StartsWith( "--about cannot be combined with launch, control or configuration options.", result.Error.Trim( ) );
        Assert.False( Directory.Exists( _paths.StateDirectory ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CheckUpdateWithMalformedConfigurationSkipsTheFeedAndTouchesNoState( bool custom )
    {
        var config = custom ? Path.Combine( Profile( "HOME" ), "custom.json" ) : _paths.Config;
        WriteConfig( config, "not JSON" );
        var result = custom ? await Run( "--check-update", "--config", config ) : await Run( "--check-update" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "Update check skipped: configuration could not be read.", result.Error );
        Assert.Contains( "wayscriber --check-config", result.Error );
        Assert.Empty( result.Output );
        Assert.False( Directory.Exists( _paths.StateDirectory ) );
    }

    [Theory]
    [InlineData( "--check-update", "--active" )]
    [InlineData( "--toggle", "--check-update" )]
    [InlineData( "--check-update", "--print-config" )]
    [InlineData( "--check-update", "--session-info" )]
    public async Task CheckUpdateCombinationsAreRefusedBeforeAnythingStarts( params string[] arguments )
    {
        var result = await Run( arguments );

        Assert.Equal( 2, result.ExitCode );
        Assert.StartsWith( "--check-update cannot be combined with other actions or options.", result.Error.Trim( ) );
        Assert.False( Directory.Exists( _paths.StateDirectory ) );
    }

    [Fact]
    public async Task VersionAndHelpWinOverAbout( )
    {
        var version = await Run( "--about", "--version" );
        var help = await Run( "--help", "--about" );

        Assert.Equal( 0, version.ExitCode );
        Assert.Equal( $"Wayscriber {AppBuild.InformationalVersion}", version.Output.Trim( ) );
        Assert.Matches( "^Wayscriber [0-9]+\\.[0-9]+\\.[0-9]+\\+[0-9a-f]{40}$", version.Output.Trim( ) );
        Assert.Equal( 0, help.ExitCode );
        Assert.Contains( "--about           Print profile paths and open the About window", help.Output );
    }

    internal string Profile( string variable ) => Path.Combine( _root.Folder, variable );

    internal AppPaths Paths => _paths;

    internal string? HelperPath { set => _helperPath = value; }

    internal static void WriteConfig( string path, string json )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        File.WriteAllText( path, json );
    }

    internal async Task<(int ExitCode, string Output, string Error)> Run( params string[] arguments )
    {
        var info = new ProcessStartInfo( Environment.GetEnvironmentVariable( "DOTNET_HOST_PATH" ) ?? "dotnet" )
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        info.Environment.Clear( );
        var helpers = _helperPath is null ? _root.Folder : _helperPath + ":" + _root.Folder;
        info.Environment["PATH"] = helpers + ":" + Environment.GetEnvironmentVariable( "PATH" );

        info.Environment["LANG"] = "C.UTF-8";
        if ( InterfaceLanguage is { } language )
        {
            info.Environment["WAYSCRIBER_LANGUAGE"] = language;
        }

        foreach ( var variable in ProfileVariables )
        {
            info.Environment[variable] = Profile( variable );
        }

        info.Environment["DBUS_SESSION_BUS_ADDRESS"] = "unix:path=" + Path.Combine( Profile( "XDG_RUNTIME_DIR" ), "bus" );

        info.ArgumentList.Add( typeof( LaunchOptions ).Assembly.Location );
        foreach ( var argument in arguments )
        {
            info.ArgumentList.Add( argument );
        }

        using var child = Process.Start( info )!;
        try
        {
            var output = child.StandardOutput.ReadToEndAsync( TestContext.Current.CancellationToken );
            var error = child.StandardError.ReadToEndAsync( TestContext.Current.CancellationToken );
            await child
                .WaitForExitAsync( TestContext.Current.CancellationToken )
                .WaitAsync( TimeSpan.FromSeconds( 15 ), TestContext.Current.CancellationToken );

            return (child.ExitCode, await output, await error);
        }
        finally
        {
            if ( !child.HasExited )
            {
                child.Kill( entireProcessTree: true );
            }
        }
    }
}
