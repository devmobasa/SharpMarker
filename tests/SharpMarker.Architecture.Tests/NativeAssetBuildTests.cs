using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;

namespace SharpMarker.Architecture.Tests;

/// <summary>Portable Linux builds copy supported native assets; explicit targets and other hosts keep SDK selection.</summary>
public sealed class NativeAssetBuildTests
{
    private const string RuntimeItems = "RuntimeTargetsCopyLocalItems";

    private const string ProbeProject = "assets.proj";

    private const int ResolveTimeoutSeconds = 60;

    private static readonly string[] AllAssets =
        ["x64", "arm64", "arm", "musl", "bionic", "windows", "mac", "managed", "neutral"];

    [Theory]
    [InlineData( "" )]
    [InlineData( "any" )]
    [InlineData( "linux-x64" )]
    [InlineData( "linux-arm64" )]
    [InlineData( "osx-arm64" )]
    [InlineData( "win-x64" )]
    public async Task NativeCopySelectionHonoursTheHostAndExplicitRuntime( string runtime )
    {
        var directory = Directory.CreateTempSubdirectory( "wayscriber-native-assets-" );
        try
        {
            WriteProbe( directory.FullName );

            var assets = await ResolveAssets( directory.FullName, runtime );
            var expected = AllAssets;
            if ( OperatingSystem.IsLinux( ) && runtime is "" or "any" )
            {
                expected = ["x64", "arm64", "managed", "neutral"];
            }

            Assert.Equal( expected, assets );
        }
        finally
        {
            directory.Delete( true );
        }
    }

    // Identities deliberately have no RID or package path in them: only the SDK's metadata determines selection.
    private static void WriteProbe( string directory )
    {
        var project = XElement.Parse(
            """
            <Project>
              <ItemGroup>
                <RuntimeTargetsCopyLocalItems Include="x64" AssetType="native" RuntimeIdentifier="linux-x64" />
                <RuntimeTargetsCopyLocalItems Include="arm64" AssetType="native" RuntimeIdentifier="linux-arm64" />
                <RuntimeTargetsCopyLocalItems Include="arm" AssetType="native" RuntimeIdentifier="linux-arm" />
                <RuntimeTargetsCopyLocalItems Include="musl" AssetType="native" RuntimeIdentifier="linux-musl-x64" />
                <RuntimeTargetsCopyLocalItems Include="bionic" AssetType="native" RuntimeIdentifier="linux-bionic-arm64" />
                <RuntimeTargetsCopyLocalItems Include="windows" AssetType="native" RuntimeIdentifier="win-x64" />
                <RuntimeTargetsCopyLocalItems Include="mac" AssetType="native" RuntimeIdentifier="osx" />
                <RuntimeTargetsCopyLocalItems Include="managed" AssetType="runtime" RuntimeIdentifier="win" />
                <RuntimeTargetsCopyLocalItems Include="neutral" AssetType="native" />
              </ItemGroup>
              <Target Name="ResolvePackageAssets" />
            </Project>
            """ );

        var targets = Path.Combine( ProjectModel.RepositoryRoot( ), "Directory.Build.targets" );
        project.Add( new XElement( "Import", new XAttribute( "Project", targets ) ) );
        project.Save( Path.Combine( directory, ProbeProject ) );
    }

    private static async Task<string?[]> ResolveAssets( string directory, string runtime )
    {
        var dotnet = Environment.GetEnvironmentVariable( "DOTNET_HOST_PATH" ) ?? "dotnet";
        var info = new ProcessStartInfo( dotnet )
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        string[] arguments =
            ["msbuild", ProbeProject, "-t:ResolvePackageAssets", "-getItem:" + RuntimeItems, "-p:RuntimeIdentifier=" + runtime, "-m:1", "-nodeReuse:false"];
        foreach ( var argument in arguments )
        {
            info.ArgumentList.Add( argument );
        }

        using var process = Process.Start( info );
        if ( process is null )
        {
            throw new InvalidOperationException( "Could not start MSBuild." );
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( TimeSpan.FromSeconds( ResolveTimeoutSeconds ) );
        var output = process.StandardOutput.ReadToEndAsync( deadline.Token );
        var error = process.StandardError.ReadToEndAsync( deadline.Token );
        try
        {
            await process.WaitForExitAsync( deadline.Token );
        }
        finally
        {
            if ( !process.HasExited )
            {
                process.Kill( entireProcessTree: true );
                await process.WaitForExitAsync( CancellationToken.None );
            }
        }

        var text = await output;
        Assert.True( process.ExitCode == 0, text + await error );

        using var document = JsonDocument.Parse( text );

        return document.RootElement
            .GetProperty( "Items" )
            .GetProperty( RuntimeItems )
            .EnumerateArray( )
            .Select( item => item.GetProperty( "Identity" ).GetString( ) )
            .ToArray( );
    }
}
