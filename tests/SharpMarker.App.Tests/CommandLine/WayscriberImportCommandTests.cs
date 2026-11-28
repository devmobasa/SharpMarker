using System.Diagnostics;
using SharpMarker.App;
using SharpMarker.Config;

namespace SharpMarker.App.Tests;

public sealed partial class WayscriberImportCommandTests
{
    private static readonly string[] ProfileVariables = ["HOME", "XDG_CONFIG_HOME", "XDG_STATE_HOME", "XDG_DATA_HOME", "XDG_CACHE_HOME", "XDG_RUNTIME_DIR"];

    [Fact]
    public async Task ImportUsesPrivateXdgSourcesAndDryRunWritesNothing( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-wayscriber-cli-" );
        try
        {
            var paths = new AppPaths( Profile( root, "XDG_STATE_HOME" ), Profile( root, "XDG_CONFIG_HOME" ),
                Profile( root, "HOME" ), Profile( root, "XDG_DATA_HOME" ) );
            var source = Path.Combine( Profile( root, "XDG_CONFIG_HOME" ), "wayscriber", "config.toml" );
            Directory.CreateDirectory( Path.GetDirectoryName( source )! );
            File.WriteAllText( source, "[drawing]\ndefault_thickness=7.5" );
            var data = Path.Combine( Profile( root, "XDG_DATA_HOME" ), "wayscriber" );
            Directory.CreateDirectory( data );
            var work = Path.Combine( data, "lesson.wayscriber-session" );
            const string content = """{"version":8,"boards":[{"id":"whiteboard","pages":[{"shapes":[]}],"active_page":0}]}""";
            File.WriteAllText( work, content );

            var preview = await Run( root, "--import-wayscriber", "--dry-run", "--verbose", "--language", "zh-CN" );

            Assert.Equal( 0, preview.ExitCode );
            Assert.Empty( preview.Error );
            Assert.Contains( "将导入 1 个会话和 0 个形状；未更改任何文件。", preview.Output, StringComparison.Ordinal );
            Assert.Contains( "drawing.defaultThickness\t7.5", preview.Output, StringComparison.Ordinal );
            Assert.False( File.Exists( paths.Config ) );
            Assert.False( Directory.Exists( paths.StateDirectory ) );
            Assert.False( Directory.Exists( paths.SessionsDirectory ) );

            var imported = await Run( root, "--import-wayscriber", "--language=en" );

            Assert.Equal( 0, imported.ExitCode );
            Assert.Empty( imported.Error );
            Assert.Contains( "Imported 1 sessions and 0 shapes.", imported.Output, StringComparison.Ordinal );
            Assert.Equal( 7.5f, new ConfigurationStore( paths ).Load( ).Config.Drawing.DefaultThickness );
            Assert.Single( Directory.GetFiles( paths.SessionsDirectory, "*.wayscriber" ) );
            Assert.Equal( content, File.ReadAllText( work ) );
            Assert.Equal( "[drawing]\ndefault_thickness=7.5", File.ReadAllText( source ) );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    private static string Profile( DirectoryInfo root, string variable ) => Path.Combine( root.FullName, variable );

    private static async Task<(int ExitCode, string Output, string Error)> Run( DirectoryInfo root, params string[] arguments )
    {
        var info = new ProcessStartInfo( Environment.GetEnvironmentVariable( "DOTNET_HOST_PATH" ) ?? "dotnet" )
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        info.Environment.Clear( );
        info.Environment["PATH"] = Environment.GetEnvironmentVariable( "PATH" );
        info.Environment["LANG"] = "C.UTF-8";
        info.Environment["WAYSCRIBER_LANGUAGE"] = "en";
        foreach ( var variable in ProfileVariables )
        {
            var directory = Profile( root, variable );
            Directory.CreateDirectory( directory );
            info.Environment[variable] = directory;
        }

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
                await child.WaitForExitAsync( CancellationToken.None );
            }
        }
    }
}
