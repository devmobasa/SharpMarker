using System.Diagnostics;
using SharpMarker.WindowsLauncher;

namespace SharpMarker.App.Windows.Tests;

/// <summary>The publish runfile's decisions, with a fake .NET host that writes each app's executables into its output.</summary>
public sealed class WindowsPreviewPublisherTests
{
    [Fact]
    public void PublishesEachAppForWindowsX64IntoAStageAndMovesTheSealedStageIntoPlace( )
    {
        using var fixture = new PublishFixture( );
        var stages = new List<string>( );
        var publisher = fixture.Publisher( seal: stage =>
        {
            Assert.False( Path.Exists( fixture.Destination ) );
            Assert.True( File.Exists( Path.Combine( stage, "launcher", LauncherExecutable ) ) );
            stages.Add( stage );
        } );

        Assert.Equal( fixture.Destination, publisher.Publish( fixture.Destination ) );

        var stage = Assert.Single( stages );
        Assert.Equal( Path.GetDirectoryName( fixture.Destination ), Path.GetDirectoryName( stage ) );
        Assert.StartsWith( "wayscriber-stage-", Path.GetFileName( stage ), StringComparison.Ordinal );
        Assert.False( Path.Exists( stage ) );
        Assert.Equal( PreviewProject, File.ReadAllText( Path.Combine( fixture.Destination, "wayscriber.exe" ) ) );
        Assert.Equal( CompanionProject, File.ReadAllText( Path.Combine( fixture.Destination, "companion", "wayscriber-configurator.exe" ) ) );
        Assert.False( File.Exists( Path.Combine( fixture.Destination, "SharpMarker.App.Windows.exe" ) ) );
        Assert.False( File.Exists( Path.Combine( fixture.Destination, "companion", "SharpMarker.Configurator.exe" ) ) );
        Assert.True( File.Exists( Path.Combine( fixture.Destination, "launcher", LauncherExecutable ) ) );
        Assert.True( File.Exists( Path.Combine( fixture.Destination, "launcher", "bin", "wayscriber.exe" ) ) );
        Assert.All( fixture.Runs, run =>
        {
            Assert.Equal( Dotnet, run.FileName );
            Assert.Equal( fixture.Repository, run.WorkingDirectory );
        } );
        string[] publish = ["-c", "Release", "-r", "win-x64", "--self-contained", "true", "--output"];
        string[][] expected =
        [
            ["publish", PreviewProject, .. publish, stage],
            ["publish", CompanionProject, .. publish, Path.Combine( stage, "companion" )],
            [
                "publish", LauncherProject, .. publish, Path.Combine( stage, "launcher" ), "-p:PublishSingleFile=true",
                "-p:IncludeNativeLibrariesForSelfExtract=true", "-p:DebugType=None"
            ],
            [
                "publish", LauncherProject, .. publish, Path.Combine( stage, "launcher", "bin" ), "-p:PublishSingleFile=true",
                "-p:IncludeNativeLibrariesForSelfExtract=true", "-p:DebugType=None", "-p:WindowsConsoleLauncher=true"
            ]
        ];
        Assert.Equal( expected, fixture.Runs.Select( run => run.ArgumentList.ToArray( ) ) );
    }

    [Fact]
    public void StagesBesideADestinationNamedWithATrailingSeparator( )
    {
        using var fixture = new PublishFixture( );
        var stages = new List<string>( );

        var published = fixture.Publisher( seal: stages.Add ).Publish( fixture.Destination + Path.DirectorySeparatorChar );

        Assert.Equal( fixture.Destination, published );
        Assert.Equal( Path.GetDirectoryName( fixture.Destination ), Path.GetDirectoryName( Assert.Single( stages ) ) );
        Assert.True( File.Exists( Path.Combine( fixture.Destination, "wayscriber.exe" ) ) );
    }

    [Fact]
    public void AReleasePublishesTheCompleteBundleUnsealedSoItCanBeSignedFirst( )
    {
        using var fixture = new PublishFixture( );
        var sealedStage = false;

        var published = fixture.Publisher( seal: _ => sealedStage = true ).Publish( fixture.Destination, seal: false );

        Assert.Equal( fixture.Destination, published );
        Assert.False( sealedStage );
        Assert.True( File.Exists( Path.Combine( fixture.Destination, "wayscriber.exe" ) ) );
        Assert.True( File.Exists( Path.Combine( fixture.Destination, "launcher", LauncherExecutable ) ) );
    }

    [Fact]
    public void RefusesAnExistingDestinationBeforePublishing( )
    {
        using var fixture = new PublishFixture( );
        Directory.CreateDirectory( fixture.Destination );

        var error = Assert.Throws<IOException>( ( ) => fixture.Publisher( ).Publish( fixture.Destination ) );

        Assert.Equal( $"The publish destination already exists: {fixture.Destination}", error.Message );
        Assert.Empty( fixture.Runs );
    }

    [Fact]
    public void StopsAtAFailedPublishWithoutCreatingTheDestination( )
    {
        using var fixture = new PublishFixture( );

        var error = Assert.Throws<InvalidOperationException>( ( ) => fixture.Publisher( failing: CompanionProject ).Publish( fixture.Destination ) );

        Assert.Equal( $"Publish failed for {CompanionProject}", error.Message );
        Assert.Equal( 2, fixture.Runs.Count );
        Assert.False( Path.Exists( fixture.Destination ) );
    }

    [Fact]
    public void RefusesAnIncompleteBundleBeforeSealingIt( )
    {
        using var fixture = new PublishFixture( );
        var sealedStage = false;

        var error = Assert.Throws<IOException>( ( ) =>
            fixture.Publisher( missing: LauncherExecutable, seal: _ => sealedStage = true ).Publish( fixture.Destination ) );

        Assert.StartsWith( $"Incomplete Wayscriber bundle. Missing {Path.Join( "launcher", LauncherExecutable )} in ", error.Message,
            StringComparison.Ordinal );
        Assert.False( sealedStage );
        Assert.False( Path.Exists( fixture.Destination ) );
    }

    [Fact]
    public void RefusesABundleWhoseAppPublishedNoExecutableToRename( )
    {
        using var fixture = new PublishFixture( );

        var error = Assert.Throws<IOException>( ( ) => fixture.Publisher( missing: "SharpMarker.Configurator.exe" ).Publish( fixture.Destination ) );

        Assert.StartsWith( $"Incomplete Wayscriber bundle. Missing {Path.Join( "companion", "wayscriber-configurator.exe" )} in ", error.Message,
            StringComparison.Ordinal );
        Assert.False( Path.Exists( fixture.Destination ) );
    }

    [Theory]
    [InlineData( "THIRD-PARTY-NOTICES.md" )]
    [InlineData( "LICENSE" )]
    [InlineData( "licenses/Dependency.txt" )]
    [InlineData( "companion/THIRD-PARTY-NOTICES.md" )]
    [InlineData( "companion/LICENSE" )]
    [InlineData( "companion/licenses/Dependency.txt" )]
    public void RefusesABundleWithoutEveryNoticeBeforeSealingIt( string notice )
    {
        using var fixture = new PublishFixture( );
        var sealedStage = false;

        var error = Assert.Throws<IOException>( ( ) =>
            fixture.Publisher( seal: _ => sealedStage = true, removed: notice ).Publish( fixture.Destination ) );

        Assert.StartsWith( "Incomplete Wayscriber bundle. Missing ", error.Message, StringComparison.Ordinal );
        Assert.Contains( Path.GetFileName( notice ), error.Message, StringComparison.Ordinal );
        Assert.False( sealedStage );
        Assert.False( Path.Exists( fixture.Destination ) );
    }

    [Theory]
    [InlineData( "SharpMarker.Platform.Mac.dll" )]
    [InlineData( "SharpMarker.App.Mac.dll" )]
    public void RefusesABundleThatCarriesAMacAssemblyBeforeSealingIt( string assembly )
    {
        using var fixture = new PublishFixture( );
        var sealedStage = false;

        var error = Assert.Throws<IOException>( ( ) =>
            fixture.Publisher( seal: _ => sealedStage = true, extra: assembly ).Publish( fixture.Destination ) );

        Assert.Equal( $"The Wayscriber Windows bundle must not carry {assembly}.", error.Message );
        Assert.False( sealedStage );
        Assert.False( Path.Exists( fixture.Destination ) );
    }

    [Fact]
    public void KeepsABundleThatFailsValidationOutOfTheDestination( )
    {
        using var fixture = new PublishFixture( );

        var error = Assert.Throws<IOException>( ( ) =>
            fixture.Publisher( seal: _ => throw new InvalidDataException( "Not a GUI launcher." ) ).Publish( fixture.Destination ) );

        Assert.Equal( "The staged Wayscriber bundle could not be validated. Not a GUI launcher.", error.Message );
        Assert.False( Path.Exists( fixture.Destination ) );
    }

    private const string Dotnet = "pinned-dotnet";

    private const string LauncherExecutable = "Wayscriber.exe";

    private static readonly string PreviewProject = Path.Join( "src", "SharpMarker.App.Windows", "SharpMarker.App.Windows.csproj" );

    private static readonly string CompanionProject = Path.Join( "src", "SharpMarker.Configurator", "SharpMarker.Configurator.csproj" );

    private static readonly string LauncherProject = Path.Join( "src", "SharpMarker.WindowsLauncher", "SharpMarker.WindowsLauncher.csproj" );

    private sealed class PublishFixture : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "wayscriber-publish-" );

        internal PublishFixture( ) => WriteNotices( Repository );

        internal List<ProcessStartInfo> Runs { get; } = [];

        internal string Repository => Path.Combine( _root.FullName, "checkout" );

        internal string Destination => Path.Combine( _root.FullName, "Programs", "Wayscriber Build" );

        /// <summary>
        /// A publisher whose host writes each app's executables, except <paramref name="missing"/>, and its notices. Once the bundle is
        /// written, <paramref name="removed"/>, a path inside it, is deleted.
        /// </summary>
        internal WindowsPreviewPublisher Publisher( string? failing = null, string? missing = null, Action<string>? seal = null, string? extra = null,
            string? removed = null ) =>
            new( Repository, Dotnet, start =>
            {
                Runs.Add( start );
                var project = start.ArgumentList[1];
                if ( project == failing )
                {
                    return 1;
                }

                var output = Directory.CreateDirectory( start.ArgumentList[start.ArgumentList.IndexOf( "--output" ) + 1] ).FullName;
                var files = start.ArgumentList.Contains( "-p:WindowsConsoleLauncher=true" ) ? ["Wayscriber.Console.exe"] : Outputs[project];
                foreach ( var file in files.Where( file => file != missing ) )
                {
                    File.WriteAllText( Path.Combine( output, file ), project );
                }

                if ( project != LauncherProject )
                {
                    WriteNotices( output );
                }
                else if ( removed is not null )
                {
                    File.Delete( Path.Combine( Runs[0].ArgumentList[^1], removed ) );
                }

                if ( extra is not null && project == PreviewProject )
                {
                    File.WriteAllText( Path.Combine( output, extra ), project );
                }

                return 0;
            }, seal ?? (_ => { }) );

        public void Dispose( ) => _root.Delete( recursive: true );

        private static void WriteNotices( string folder )
        {
            var licenses = Directory.CreateDirectory( Path.Combine( folder, "licenses" ) ).FullName;
            File.WriteAllText( Path.Combine( licenses, "Dependency.txt" ), "Dependency license" );
            File.WriteAllText( Path.Combine( folder, "THIRD-PARTY-NOTICES.md" ), "Index" );
            File.WriteAllText( Path.Combine( folder, "LICENSE" ), "License" );
        }

        private static readonly Dictionary<string, string[]> Outputs = new( )
        {
            [PreviewProject] = ["SharpMarker.App.Windows.exe", "coreclr.dll"],
            [CompanionProject] = ["SharpMarker.Configurator.exe", "coreclr.dll"],
            [LauncherProject] = [LauncherExecutable]
        };
    }
}
