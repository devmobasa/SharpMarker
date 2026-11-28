using System.Diagnostics;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class CompanionLaunchTests
{
    [Theory]
    [InlineData( "--config" )]
    [InlineData( "--search" )]
    public void APathOrQueryThatEqualsTheInternalFlagRemainsOrdinaryData( string option )
    {
        var original = Assert.IsType<CompanionLaunch.Editor>( CompanionLaunch.Parse( [option, "--ui-language"], Own ) );
        var handedOff = Assert.IsType<CompanionLaunch.Editor>(
            CompanionLaunch.Parse( [option, "--ui-language", "--ui-language", UiLanguageNames.English], Own ) );

        Assert.Equal( original.ConfigPath, handedOff.ConfigPath );
        Assert.Equal( original.Search, handedOff.Search );
        Assert.Null( original.Language );
        Assert.Equal( "en", handedOff.Language );
    }

    [Theory]
    [InlineData( "--pick-png" )]
    [InlineData( "--pick-session" )]
    [InlineData( "--about" )]
    [InlineData( "--owner-pipe", "--about", "--app-build", Parent )]
    [InlineData( "--config", "/tmp/custom config/settings.json" )]
    [InlineData( "--owner-pipe", "--config", "/tmp/custom config/settings.json", "--section", "ui" )]
    public void EveryWindowFormAcceptsTheOwnersResolvedLanguage( params string[] arguments )
    {
        foreach ( var language in new[] { UiLanguageNames.English, UiLanguageNames.SimplifiedChinese } )
        {
            var launch = CompanionLaunch.Parse( [.. arguments, "--ui-language", language], Own );
            Assert.IsNotType<CompanionLaunch.Invalid>( launch );
            Assert.Equal( language, launch.Language );
            if ( launch is CompanionLaunch.Editor editor )
            {
                Assert.Equal( "/tmp/custom config/settings.json", editor.ConfigPath );
            }
        }
    }

    [Theory]
    [InlineData( "--about", "--ui-language" )]
    [InlineData( "--about", "--ui-language", "qps-ploc" )]
    [InlineData( "--about", "--ui-language", "de" )]
    [InlineData( "--about", "--ui-language", UiLanguageNames.English, "--ui-language", UiLanguageNames.English )]
    public void UnshippedMalformedOrRepeatedLanguageHandoffsAreRejected( params string[] arguments )
    {
        Assert.IsType<CompanionLaunch.Invalid>( CompanionLaunch.Parse( arguments, Own ) );
    }

    /// <summary>
    /// Settings learns the session file its owner holds only from the owner's reports on the pipe, never from a launch argument any caller
    /// could pass.
    /// </summary>
    [Fact]
    public void ALaunchCannotNameASessionFileForSettingsToTakeAsItsOwners( )
    {
        string[] arguments = ["--profile", OwnerRoot, "--owner-pipe", "--owner-session", HeldSession];

        Assert.IsType<CompanionLaunch.Invalid>( CompanionLaunch.Parse( arguments, Own ) );
    }

    private static readonly string OwnerRoot = Path.Combine( Path.GetTempPath( ), "windows-profile-test" );

    private static readonly string HeldSession = Path.Combine( OwnerRoot, "default.wayscriber" );

    private const string Own = "0.1.0+1111111111111111111111111111111111111111";

    private const string Parent = "0.1.0-rc.2+74fb636a51e28e8480767e1edbbb782076f13564";

    [Fact]
    public void TheOverlaysSnapshotWinsOverTheCompanionsOwnMetadata( )
    {
        var about = Assert.IsType<CompanionLaunch.About>( CompanionLaunch.Parse( ["--owner-pipe", "--about", "--app-build", Parent], Own ) );

        Assert.True( about.OwnerPipe );
        Assert.Equal( "0.1.0-rc.2", about.Build.Version );
        Assert.Equal( "74fb636a51e28e8480767e1edbbb782076f13564", about.Build.Revision );
    }

    [Fact]
    public void AStandaloneAboutReportsTheCompanionItself( )
    {
        var about = Assert.IsType<CompanionLaunch.About>( CompanionLaunch.Parse( ["--about"], Own ) );

        Assert.False( about.OwnerPipe );
        Assert.Equal( BuildInfo.Parse( Own ), about.Build );
    }

    [Fact]
    public void AnUnrecognizableParentSnapshotIsShownAsSuchRatherThanReplaced( )
    {
        var about = Assert.IsType<CompanionLaunch.About>( CompanionLaunch.Parse( ["--owner-pipe", "--about", "--app-build", "unknown"], Own ) );

        Assert.Equal( "unknown", about.Build.Version );
        Assert.Null( about.Build.Revision );
    }

    /// <summary>An owner that knows of a newer release passes its version and HTTPS page; About offers it, as Wayscriber's About does.</summary>
    [Fact]
    public void AnOwnersNewerReleaseReachesAbout( )
    {
        var about = Assert.IsType<CompanionLaunch.About>( CompanionLaunch.Parse(
            ["--owner-pipe", "--about", "--app-build", Parent, "--update-available", "0.2.0", "https://github.com/devmobasa/SharpMarker/releases/tag/v0.2.0",
                "--ui-language", UiLanguageNames.SimplifiedChinese], Own ) );

        Assert.Equal( new AboutUpdate( "0.2.0", new( "https://github.com/devmobasa/SharpMarker/releases/tag/v0.2.0" ) ), about.Update );
        Assert.Equal( "zh-CN", about.Language );
        Assert.Null( Assert.IsType<CompanionLaunch.About>( CompanionLaunch.Parse( ["--owner-pipe", "--about", "--app-build", Parent], Own ) ).Update );
    }

    [Theory]
    [InlineData( "--about", "--update-available", "0.2.0", "https://example.com/v0.2.0" )]
    [InlineData( "--owner-pipe", "--about", "--app-build", Parent, "--update-available", "0.2.0", "http://example.com/v0.2.0" )]
    [InlineData( "--owner-pipe", "--about", "--app-build", Parent, "--update-available", " ", "https://example.com/v0.2.0" )]
    [InlineData( "--owner-pipe", "--about", "--app-build", Parent, "--update-available", "0.2.0", "releases/v0.2.0" )]
    [InlineData( "--owner-pipe", "--about", "--app-build", Parent, "--update-available", "0.2.0" )]
    public void AnUpdateNeedsTheOwnersFormAVersionAndAnHttpsPage( params string[] arguments )
    {
        Assert.IsType<CompanionLaunch.Invalid>( CompanionLaunch.Parse( arguments, Own ) );
    }

    [Theory]
    [InlineData( "--owner-pipe", "--about" )]
    [InlineData( "--about", "--app-build", Parent )]
    [InlineData( "--about", "--config", "settings.json" )]
    [InlineData( "--about", "--about" )]
    [InlineData( "--owner-pipe", "--about", "--app-build" )]
    [InlineData( "--owner-pipe", "--about", "--app-build", Parent, "--config", "settings.json" )]
    [InlineData( "--app-build", Parent )]
    public void AboutAcceptsOnlyItsTwoExactForms( params string[] arguments )
    {
        Assert.IsType<CompanionLaunch.Invalid>( CompanionLaunch.Parse( arguments, Own ) );
    }

    [Fact]
    public void TheExistingPickerEditorAndVersionFormsAreUnchanged( )
    {
        Assert.Equal( new CompanionLaunch.Picker( false ), CompanionLaunch.Parse( ["--pick-png"], Own ) );
        Assert.Equal( new CompanionLaunch.Picker( true ), CompanionLaunch.Parse( ["--pick-session"], Own ) );
        Assert.Equal( new CompanionLaunch.Editor( null, false ), CompanionLaunch.Parse( [], Own ) );
        Assert.Equal( new CompanionLaunch.Editor( "a.json", false ), CompanionLaunch.Parse( ["--config", "a.json"], Own ) );
        Assert.Equal( new CompanionLaunch.Editor( "a.json", true ), CompanionLaunch.Parse( ["--owner-pipe", "--config", "a.json"], Own ) );
        Assert.IsType<CompanionLaunch.PrintVersion>( CompanionLaunch.Parse( ["--version"], Own ) );
    }

    /// <summary>Without a display the window cannot open; the attempt must still read no settings and create no files.</summary>
    [Fact]
    public async Task AboutWithoutADisplayFailsVisiblyAndCreatesNoFiles( )
    {
        Assert.SkipUnless( OperatingSystem.IsLinux( ), "This checks Linux display startup; native Mac startup is owner-only." );

        var root = Directory.CreateTempSubdirectory( "sm-next-about-headless-" );
        try
        {
            var info = new ProcessStartInfo( Environment.GetEnvironmentVariable( "DOTNET_HOST_PATH" ) ?? "dotnet" )
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true
            };

            info.Environment.Clear( );
            info.Environment["PATH"] = Environment.GetEnvironmentVariable( "PATH" );
            info.Environment["LANG"] = "C.UTF-8";
            foreach ( var variable in new[] { "HOME", "XDG_CONFIG_HOME", "XDG_STATE_HOME", "XDG_DATA_HOME", "XDG_RUNTIME_DIR" } )
            {
                info.Environment[variable] = Directory.CreateDirectory( Path.Combine( root.FullName, variable ) ).FullName;
            }

            info.ArgumentList.Add( typeof( CompanionLaunch ).Assembly.Location );
            foreach ( var argument in new[] { "--owner-pipe", "--about", "--app-build", Parent } )
            {
                info.ArgumentList.Add( argument );
            }

            using var child = Process.Start( info )!;
            var output = child.StandardOutput.ReadToEndAsync( TestContext.Current.CancellationToken );
            await child
                .WaitForExitAsync( TestContext.Current.CancellationToken )
                .WaitAsync( TimeSpan.FromSeconds( 30 ), TestContext.Current.CancellationToken );

            Assert.NotEqual( 0, child.ExitCode );
            Assert.Contains( "\"event\":\"failed\"", await output );
            Assert.Empty( root.EnumerateFiles( "*", SearchOption.AllDirectories ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
