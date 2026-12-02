using SharpMarker.Services.Processes;
using SharpMarker.Services.Shortcuts;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class InstalledLauncherTests
{
    private static readonly TimeSpan ProcessDeadline = TimeSpan.FromSeconds( 5 );

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ACustomPrefixSuggestionSurvivesAnUpdateAndPruningItsOriginalRelease( )
    {
        using var first = new StandInTool( "printf 'first\\n'\n", "wayscriber" );
        using var second = new StandInTool( "printf 'second\\n'\n", "wayscriber" );
        var releases = Directory.CreateDirectory( Path.Combine( first.Folder, "lib/wayscriber/releases" ) ).FullName;
        var old = Directory.CreateDirectory( Path.Combine( releases, "release.A" ) ).FullName;
        var next = Directory.CreateDirectory( Path.Combine( releases, "release.B" ) ).FullName;
        File.Move( first.Path, Path.Combine( old, "wayscriber" ) );
        File.Move( second.Path, Path.Combine( next, "wayscriber" ) );
        var bin = Directory.CreateDirectory( Path.Combine( first.Folder, "bin" ) ).FullName;
        var launcher = Path.Combine( bin, "wayscriber" );
        File.CreateSymbolicLink( launcher, Path.Combine( old, "wayscriber" ) );
        var companion = Directory.CreateDirectory( Path.Combine( old, "configurator" ) ).FullName;
        var suggested = HyprlandBindText.InstalledLauncher( companion, Path.Combine( first.Folder, "home" ) );

        File.Delete( launcher );
        File.CreateSymbolicLink( launcher, Path.Combine( next, "wayscriber" ) );
        Directory.Delete( old, true );
        var result = await new ProcessRunner( )
            .RunAsync( suggested, ["--daemon-toggle"], new( ProcessDeadline, Lifetime: ChildLifetime.Owned ),
                cancellationToken: TestContext.Current.CancellationToken );

        Assert.True( result.Success, result.Error );
        Assert.Equal( "second\n", result.Text );
        Assert.Equal( launcher, suggested );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ACustomPrefixWithoutAVerifiedStableLauncherUsesTheCommandName( bool foreignTarget )
    {
        var folder = Directory.CreateTempSubdirectory( "sm-shortcut-prefix-" );
        try
        {
            var release = Directory.CreateDirectory( Path.Combine( folder.FullName, "lib/wayscriber/releases/release.A" ) ).FullName;
            File.WriteAllText( Path.Combine( release, "wayscriber" ), "" );
            if ( foreignTarget )
            {
                var bin = Directory.CreateDirectory( Path.Combine( folder.FullName, "bin" ) ).FullName;
                var foreign = Path.Combine( folder.FullName, "unrelated" );
                File.WriteAllText( foreign, "" );
                File.CreateSymbolicLink( Path.Combine( bin, "wayscriber" ), foreign );
            }

            var actual = HyprlandBindText.InstalledLauncher( Path.Combine( release, "configurator" ), Path.Combine( folder.FullName, "home" ) );

            Assert.Equal( "wayscriber", actual );
        }
        finally
        {
            folder.Delete( true );
        }
    }

    /// <summary>A home launcher left as a link to a release that is gone suggests the command name instead of failing.</summary>
    [Fact]
    public void AHomeLauncherLinkingNowhereSuggestsTheCommandName( )
    {
        var folder = Directory.CreateTempSubdirectory( "sm-shortcut-dangling-" );
        try
        {
            var home = folder.FullName;
            var bin = Directory.CreateDirectory( Path.Combine( home, ".local/bin" ) ).FullName;
            File.CreateSymbolicLink( Path.Combine( bin, "wayscriber" ), Path.Combine( home, ".local/lib/wayscriber/releases/release.gone/wayscriber" ) );

            var actual = HyprlandBindText.InstalledLauncher( Path.Combine( home, "checkout", "configurator" ), home );

            Assert.Equal( "wayscriber", actual );
        }
        finally
        {
            folder.Delete( true );
        }
    }

    [Fact]
    public void WithoutAnInstalledExecutableSuggestionsKeepTheCommandName( )
    {
        var folder = Directory.CreateTempSubdirectory( "sm-shortcut-launcher-" );
        try
        {
            var companion = Path.Combine( folder.FullName, "configurator" );

            Assert.Equal( "wayscriber", HyprlandBindText.InstalledLauncher( companion, folder.FullName ) );
        }
        finally
        {
            folder.Delete( true );
        }
    }

    /// <summary>
    /// A build no installer manages keeps its executable where it was built, under the project's name in a checkout or the command's once
    /// renamed: shortcuts run that build, never the first `wayscriber` on the compositor's PATH, which may be Wayscriber 0.9.
    /// </summary>
    [Theory]
    [InlineData( "wayscriber" )]
    [InlineData( "SharpMarker.App" )]
    public void ABuildOutsideTheInstallersLayoutsSuggestsItsOwnExecutable( string name )
    {
        var folder = Directory.CreateTempSubdirectory( "sm-shortcut-launcher-" );
        try
        {
            var release = Directory.CreateDirectory( Path.Combine( folder.FullName, "release" ) ).FullName;
            var companion = Directory.CreateDirectory( Path.Combine( release, "configurator" ) ).FullName;
            var executable = Path.Combine( release, name );
            File.WriteAllText( executable, "" );

            Assert.Equal( executable, HyprlandBindText.InstalledLauncher( companion, folder.FullName ) );
        }
        finally
        {
            folder.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void TheHomeInstallersLauncherWinsOverTheCompanionsRelease( )
    {
        var folder = Directory.CreateTempSubdirectory( "sm-shortcut-launcher-" );
        try
        {
            var bin = Directory.CreateDirectory( Path.Combine( folder.FullName, ".local", "bin" ) ).FullName;
            var installed = Directory.CreateDirectory( Path.Combine( folder.FullName, ".local", "lib", "wayscriber", "releases", "release.A" ) ).FullName;
            File.WriteAllText( Path.Combine( installed, "wayscriber" ), "" );
            var launcher = Path.Combine( bin, "wayscriber" );
            File.CreateSymbolicLink( launcher, Path.Combine( installed, "wayscriber" ) );
            var release = Directory.CreateDirectory( Path.Combine( folder.FullName, "release" ) ).FullName;
            File.WriteAllText( Path.Combine( release, "wayscriber" ), "" );

            Assert.Equal( launcher, HyprlandBindText.InstalledLauncher( Path.Combine( release, "configurator" ), folder.FullName ) );
        }
        finally
        {
            folder.Delete( true );
        }
    }

    /// <summary>A home launcher that is not the home installer's, such as Wayscriber 0.9's binary, never wins over a package's own launcher.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public void APackagedInstallationSuggestsItsOwnLauncherOverAForeignHomeLauncher( )
    {
        var folder = Directory.CreateTempSubdirectory( "sm-shortcut-launcher-" );
        try
        {
            var home = Path.Combine( folder.FullName, "home" );
            var homeBin = Directory.CreateDirectory( Path.Combine( home, ".local", "bin" ) ).FullName;
            File.WriteAllText( Path.Combine( homeBin, "wayscriber" ), "0.9" );
            var library = Directory.CreateDirectory( Path.Combine( folder.FullName, "usr", "lib", "wayscriber" ) ).FullName;
            File.WriteAllText( Path.Combine( library, "wayscriber" ), "" );
            var bin = Directory.CreateDirectory( Path.Combine( folder.FullName, "usr", "bin" ) ).FullName;
            var packaged = Path.Combine( bin, "wayscriber" );
            File.CreateSymbolicLink( packaged, Path.Combine( library, "wayscriber" ) );

            var actual = HyprlandBindText.InstalledLauncher( Path.Combine( library, "configurator" ), home );

            Assert.Equal( packaged, actual );
        }
        finally
        {
            folder.Delete( true );
        }
    }

    /// <summary>
    /// Nix's makeWrapper replaces the package's launcher link with a script that sets the helpers' PATH and runs the link, renamed beside it.
    /// Shortcuts run the script, never the program behind it.
    /// </summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public void ANixPackageSuggestsItsWrapperScriptOverTheProgramItRuns( )
    {
        var folder = Directory.CreateTempSubdirectory( "sm-shortcut-launcher-" );
        try
        {
            var library = Directory.CreateDirectory( Path.Combine( folder.FullName, "store", "lib", "wayscriber" ) ).FullName;
            File.WriteAllText( Path.Combine( library, "wayscriber" ), "" );
            var bin = Directory.CreateDirectory( Path.Combine( folder.FullName, "store", "bin" ) ).FullName;
            File.CreateSymbolicLink( Path.Combine( bin, ".wayscriber-wrapped" ), "../lib/wayscriber/wayscriber" );
            var wrapper = Path.Combine( bin, "wayscriber" );
            File.WriteAllText( wrapper, "#!/bin/sh\nexec -a \"$0\" \"" + Path.Combine( bin, ".wayscriber-wrapped" ) + "\" \"$@\"\n" );

            var actual = HyprlandBindText.InstalledLauncher( Path.Combine( library, "configurator" ), Path.Combine( folder.FullName, "home" ) );

            Assert.Equal( wrapper, actual );
        }
        finally
        {
            folder.Delete( true );
        }
    }

    /// <summary>A script in the package's bin that runs nothing inside the package is not taken for its wrapper.</summary>
    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void AScriptWithoutTheWrappedLinkIsNotTakenForAPackagesWrapper( )
    {
        var folder = Directory.CreateTempSubdirectory( "sm-shortcut-launcher-" );
        try
        {
            var library = Directory.CreateDirectory( Path.Combine( folder.FullName, "usr", "lib", "wayscriber" ) ).FullName;
            var executable = Path.Combine( library, "wayscriber" );
            File.WriteAllText( executable, "" );
            var bin = Directory.CreateDirectory( Path.Combine( folder.FullName, "usr", "bin" ) ).FullName;
            File.WriteAllText( Path.Combine( bin, "wayscriber" ), "0.9" );

            var actual = HyprlandBindText.InstalledLauncher( Path.Combine( library, "configurator" ), Path.Combine( folder.FullName, "home" ) );

            Assert.Equal( executable, actual );
        }
        finally
        {
            folder.Delete( true );
        }
    }

    [Fact]
    public void AForeignHomeLauncherWithoutAKnownInstallationLeavesTheCommandName( )
    {
        var folder = Directory.CreateTempSubdirectory( "sm-shortcut-launcher-" );
        try
        {
            var bin = Directory.CreateDirectory( Path.Combine( folder.FullName, ".local", "bin" ) ).FullName;
            File.WriteAllText( Path.Combine( bin, "wayscriber" ), "0.9" );
            var release = Directory.CreateDirectory( Path.Combine( folder.FullName, "release" ) ).FullName;

            Assert.Equal( "wayscriber", HyprlandBindText.InstalledLauncher( Path.Combine( release, "configurator" ), folder.FullName ) );
        }
        finally
        {
            folder.Delete( true );
        }
    }
}
