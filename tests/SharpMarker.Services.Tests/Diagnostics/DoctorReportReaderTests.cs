using System.Text.Json;
using SharpMarker.Services.Diagnostics;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>Settings reads the report from the overlay executable of its own release, found beside its companion folder.</summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class DoctorReportReaderTests
{
    // The local release and the packages name the overlay the same, so only a publish folder can hold a leftover installed name.
    [Theory]
    [InlineData( "SharpMarker.App" )]
    [Trait( "Category", "Linux" )]
    public async Task APublishFolderIgnoresALeftoverInstalledName( string name )
    {
        using var executable = new StandInTool( "cat \"$0.json\"\n", name );
        var release = PlaceInLayout( executable, name );
        File.WriteAllText( Path.Combine( release, name ) + ".json", JsonSerializer.Serialize( DoctorSamples.Report( ), DoctorJson.Default.DoctorReport ) );
        File.WriteAllText( Path.Combine( release, "wayscriber" ), "stale executable" );
        var companion = Directory.CreateDirectory( Path.Combine( release, "configurator" ) ).FullName;

        var reader = DoctorReportReader.Beside( companion, null );
        Assert.NotNull( reader );

        Assert.NotNull( await reader.ReadAsync( TestContext.Current.CancellationToken ) );
    }

    [Theory]
    [InlineData( "SharpMarker.App", false )]
    [InlineData( "SharpMarker.App.dll", true )]
    [InlineData( "wayscriber", false )]
    public void ACandidateThatResolvesOutsideTheReleaseIsRejected( string name, bool managed )
    {
        using var outside = new StandInTool( "exit 99\n", "outside" );
        var release = Directory.CreateTempSubdirectory( "sm-doctor-link-" );
        try
        {
            var folder = ReleaseDirectory( release.FullName, name );
            File.CreateSymbolicLink( Path.Combine( folder, name ), outside.Path );
            var companion = Directory.CreateDirectory( Path.Combine( folder, "configurator" ) ).FullName;

            Assert.Null( DoctorReportReader.Beside( companion, managed ? "/usr/bin/dotnet" : null ) );
        }
        finally
        {
            release.Delete( true );
        }
    }

    [Theory]
    [InlineData( "wayscriber" )]
    [InlineData( "SharpMarker.App" )]
    [Trait( "Category", "Linux" )]
    public async Task TheExecutableBesideTheCompanionIsAskedForJsonAndItsReportIsRead( string name )
    {
        using var executable = new StandInTool( "printf '%s\\n' \"$@\" > \"$0.args\"\ncat \"$0.json\"\n", name );
        var release = PlaceInLayout( executable, name );
        var path = Path.Combine( release, name );
        File.WriteAllText( path + ".json", JsonSerializer.Serialize( DoctorSamples.Report( ), DoctorJson.Default.DoctorReport ) );
        var companion = Directory.CreateDirectory( Path.Combine( release, "configurator" ) ).FullName;

        var reader = DoctorReportReader.Beside( companion, "/opt/x/configurator/wayscriber-configurator" );
        Assert.NotNull( reader );

        var report = await reader.ReadAsync( TestContext.Current.CancellationToken );

        Assert.Equal( ["--doctor", "--json"], File.ReadAllLines( path + ".args" ) );
        Assert.NotNull( report );
        Assert.Equal( DoctorSamples.Text( DoctorSamples.Report( ) ), DoctorSamples.Text( report ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AMarkedLocalReleaseUsesItsInstalledName( )
    {
        using var executable = new StandInTool( "cat \"$0.json\"\n", "wayscriber" );
        File.WriteAllText( executable.Path + ".json", JsonSerializer.Serialize( DoctorSamples.Report( ), DoctorJson.Default.DoctorReport ) );
        File.WriteAllText( Path.Combine( executable.Folder, "SharpMarker.App" ), "not the installed executable" );
        File.WriteAllText( Path.Combine( executable.Folder, ".wayscriber-release" ), "" );
        var companion = Directory.CreateDirectory( Path.Combine( executable.Folder, "configurator" ) ).FullName;

        var reader = DoctorReportReader.Beside( companion, null );
        Assert.NotNull( reader );

        Assert.NotNull( await reader.ReadAsync( TestContext.Current.CancellationToken ) );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    [Trait( "Category", "Linux" )]
    public async Task TheDotnetHostUsesTheAssemblyWhenPresentAndOtherwiseTheInstalledExecutable( bool assemblyPresent )
    {
        using var host = new StandInTool( "printf '%s\\n' \"$@\" > \"$0.args\"\ncat \"$1\"\n", "dotnet" );
        using var executable = new StandInTool( "cat \"$0.json\"\n", "wayscriber" );
        var json = JsonSerializer.Serialize( DoctorSamples.Report( ), DoctorJson.Default.DoctorReport );
        File.WriteAllText( executable.Path + ".json", json );
        var assembly = Path.Combine( executable.Folder, "SharpMarker.App.dll" );
        if ( assemblyPresent )
        {
            File.WriteAllText( assembly, json );
        }
        else
        {
            File.WriteAllText( Path.Combine( executable.Folder, ".wayscriber-release" ), "" );
        }

        var companion = Directory.CreateDirectory( Path.Combine( executable.Folder, "configurator" ) ).FullName;
        var reader = DoctorReportReader.Beside( companion, host.Path );
        Assert.NotNull( reader );

        Assert.NotNull( await reader.ReadAsync( TestContext.Current.CancellationToken ) );
        if ( assemblyPresent )
        {
            Assert.Equal( [assembly, "--doctor", "--json"], File.ReadAllLines( host.Path + ".args" ) );
        }
        else
        {
            Assert.False( File.Exists( host.Path + ".args" ) );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ALinkToAnEntrypointInsideThePublishFolderIsAllowed( )
    {
        using var executable = new StandInTool( "cat \"$0.json\"\n", "actual" );
        File.WriteAllText( executable.Path + ".json", JsonSerializer.Serialize( DoctorSamples.Report( ), DoctorJson.Default.DoctorReport ) );
        File.CreateSymbolicLink( Path.Combine( executable.Folder, "SharpMarker.App" ), "actual" );
        File.Copy( executable.Path + ".json", Path.Combine( executable.Folder, "SharpMarker.App.json" ) );
        var companion = Directory.CreateDirectory( Path.Combine( executable.Folder, "configurator" ) ).FullName;

        var reader = DoctorReportReader.Beside( companion, null );
        Assert.NotNull( reader );

        Assert.NotNull( await reader.ReadAsync( TestContext.Current.CancellationToken ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ALayoutWithoutItsExpectedEntrypointDoesNotTryAnAlternateName( bool local )
    {
        using var executable = new StandInTool( "exit 99\n", local ? "SharpMarker.App" : "wayscriber" );
        if ( local )
        {
            File.WriteAllText( Path.Combine( executable.Folder, ".wayscriber-release" ), "" );
        }

        var companion = Directory.CreateDirectory( Path.Combine( executable.Folder, "configurator" ) ).FullName;

        Assert.Null( DoctorReportReader.Beside( companion, null ) );
    }

    private static string PlaceInLayout( StandInTool executable, string name )
    {
        var release = ReleaseDirectory( executable.Folder, name );
        var path = Path.Combine( release, name );
        if ( path != executable.Path )
        {
            File.Move( executable.Path, path );
        }

        return release;
    }

    private static string ReleaseDirectory( string root, string name )
    {
        var release = name == "wayscriber" ? Directory.CreateDirectory( Path.Combine( root, "lib/wayscriber" ) ).FullName : root;
        if ( name is "wayscriber" or "wayscriber" )
        {
            File.WriteAllText( Path.Combine( release, ".wayscriber-release" ), "" );
        }

        return release;
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task AFailingExecutableGivesNoReport( )
    {
        using var executable = new StandInTool( "echo '{}'\nexit 1\n", "SharpMarker.App" );
        var companion = Directory.CreateDirectory( Path.Combine( executable.Folder, "configurator" ) ).FullName;

        var report = await DoctorReportReader
            .Beside( companion, null )!
            .ReadAsync( TestContext.Current.CancellationToken );

        Assert.Null( report );
    }

    [Fact]
    public void AReleaseWithoutTheExecutableHasNoReader( )
    {
        var release = Directory.CreateTempSubdirectory( "sm-doctor-release-" );
        try
        {
            var companion = Directory.CreateDirectory( Path.Combine( release.FullName, "configurator" ) ).FullName;

            Assert.Null( DoctorReportReader.Beside( companion, "/usr/bin/dotnet" ) );
        }
        finally
        {
            release.Delete( true );
        }
    }
}
