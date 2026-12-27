namespace Wayscriber.App.Windows.Tests;

public sealed class ProofOptionsTests
{
    [Fact]
    public void NoArgumentsKeepAvaloniasOwnChoicesAndTheDefaultProfile( )
    {
        var parsed = ProofOptions.Parse( [], "/profile" );

        Assert.Null( parsed.Error );
        Assert.Equal( new ProofOptions( "/profile" ), parsed.Options );
    }

    [Theory]
    [InlineData( "winui", nameof( ProofComposition.WinUI ) )]
    [InlineData( "dcomp", nameof( ProofComposition.DirectComposition ) )]
    [InlineData( "swapchain", "SwapChain" )]
    [InlineData( "redirection", nameof( ProofComposition.Redirection ) )]
    public void CompositionNamesTheModeAvaloniaIsAskedFor( string value, string expected )
    {
        var parsed = ProofOptions.Parse( ["--composition", value], "/profile" );

        Assert.Equal( expected, parsed.Options?.Composition.ToString( ) );
    }

    [Theory]
    [InlineData( "--software", "--composition", "swapchain" )]
    [InlineData( "--composition", "swapchain", "--software" )]
    public void TheSwapChainAndSoftwareCanBeRequestedInEitherOrder( params string[] args )
    {
        var parsed = ProofOptions.Parse( args, "/profile" );

        Assert.Null( parsed.Error );
        Assert.Equal( "SwapChain", parsed.Options?.Composition.ToString( ) );
        Assert.True( parsed.Options?.Software );
    }

    [Fact]
    public void SwitchesAndValuesCombineInAnyOrder( )
    {
        var parsed = ProofOptions.Parse( ["--software", "--passthrough", "transparent", "--windowed", "--trace", "frames.csv", "--batches"], "/profile" );

        Assert.True( parsed.Options?.Software );
        Assert.True( parsed.Options?.Batches );
        Assert.True( parsed.Options?.Windowed );
        Assert.Equal( ProofPassthrough.TransparentOnly, parsed.Options?.Passthrough );
        Assert.Equal( Path.GetFullPath( "frames.csv" ), parsed.Options?.TracePath );
    }

    [Theory]
    [InlineData( "--bogus" )]
    [InlineData( "--trace" )]
    [InlineData( "--composition", "vulkan" )]
    [InlineData( "--passthrough", "layered" )]
    [InlineData( "--trace", "--software" )]
    [InlineData( "--profile", "--windowed" )]
    public void AnUnknownOptionOrAMissingValueIsAUsageError( params string[] args )
    {
        var parsed = ProofOptions.Parse( args, "/profile" );

        Assert.Null( parsed.Options );
        Assert.NotNull( parsed.Error );
    }

    [Fact]
    public void PassthroughUsesTheSeparateInkWindowUnlessAskedForTheTransparentStyle( )
    {
        Assert.Equal( ProofPassthrough.Window, ProofOptions.Parse( [], "/profile" ).Options?.Passthrough );
        Assert.Equal( ProofPassthrough.Window, ProofOptions.Parse( ["--passthrough", "window"], "/profile" ).Options?.Passthrough );
    }

    [Fact]
    public void TwoWayF6RequiresExplicitOptInAndTheLayeredInkWindow( )
    {
        Assert.False( ProofOptions.Parse( [], "/profile" ).Options?.CanEnableTwoWayF6 );
        Assert.True( ProofOptions.Parse( ["--two-way-f6"], "/profile" ).Options?.CanEnableTwoWayF6 );
        Assert.NotNull( ProofOptions.Parse( ["--two-way-f6", "--windowed"], "/profile" ).Error );
        Assert.NotNull( ProofOptions.Parse( ["--passthrough", "transparent", "--two-way-f6"], "/profile" ).Error );
    }

    [Fact]
    public void BackgroundCanStartWithAnExplicitProfile( )
    {
        var parsed = ProofOptions.Parse( ["--background", "--profile", "isolated-profile"], "/profile" );

        Assert.Null( parsed.Error );
        Assert.True( parsed.Options?.Background );
        Assert.Equal( PreviewActivation.Present, parsed.Options?.Activation );
        Assert.False( parsed.Options?.StartsWithControls );
        Assert.True( parsed.Options?.RequiresProfile );
        Assert.Equal( Path.GetFullPath( "isolated-profile" ), parsed.Options?.ProfileDirectory );
        Assert.Contains( "--background", ProofOptions.Usage );
    }

    [Fact]
    public void DefaultLaunchStartsIntoDrawingWithoutShowingControls( )
    {
        var parsed = ProofOptions.Parse( [], "/profile" );

        Assert.Null( parsed.Error );
        Assert.Equal( PreviewActivation.ShowDrawing, parsed.Options?.Activation );
        Assert.False( parsed.Options?.StartsWithControls );
        Assert.False( parsed.Options?.RequiresProfile );
    }

    [Fact]
    public void WithoutProfileSwitchesDefaultLaunchToControlsSoWarningIsVisible( )
    {
        var plain = ProofOptions.Parse( [], "/profile" ).Options!;
        var fallback = plain.WithoutProfile( );
        var windowed = ProofOptions.Parse( ["--windowed"], "/profile" ).Options!;

        Assert.True( fallback.Controls );
        Assert.Equal( PreviewActivation.ShowControls, fallback.Activation );
        Assert.True( fallback.StartsWithControls );
        Assert.Equal( windowed, windowed.WithoutProfile( ) );
    }

    [Fact]
    public void ControlsAndWindowedSwitchesStartWithControls( )
    {
        var controls = ProofOptions.Parse( ["--controls"], "/profile" );
        var windowed = ProofOptions.Parse( ["--windowed"], "/profile" );

        Assert.Null( controls.Error );
        Assert.True( controls.Options?.Controls );
        Assert.Equal( PreviewActivation.ShowControls, controls.Options?.Activation );
        Assert.True( controls.Options?.StartsWithControls );
        Assert.False( controls.Options?.RequiresProfile );

        Assert.Null( windowed.Error );
        Assert.Equal( PreviewActivation.ShowControls, windowed.Options?.Activation );
        Assert.True( windowed.Options?.StartsWithControls );
        Assert.False( windowed.Options?.RequiresProfile );
        Assert.Contains( "--controls", ProofOptions.Usage );
    }

    [Fact]
    public void SettingsActivationStartsWithoutControlsAndStartupModesAreSeparate( )
    {
        var parsed = ProofOptions.Parse( ["--open-settings"], "/profile" );

        Assert.Null( parsed.Error );
        Assert.Equal( PreviewActivation.OpenSettings, parsed.Options?.Activation );
        Assert.False( parsed.Options?.StartsWithControls );
        Assert.True( parsed.Options?.RequiresProfile );
        Assert.NotNull( ProofOptions.Parse( ["--open-settings", "--background"], "/profile" ).Error );
        Assert.NotNull( ProofOptions.Parse( ["--controls", "--background"], "/profile" ).Error );
        Assert.NotNull( ProofOptions.Parse( ["--controls", "--open-settings"], "/profile" ).Error );
    }

    [Fact]
    public void APathTheSystemCannotUseIsAUsageError( )
    {
        var parsed = ProofOptions.Parse( ["--trace", "frames\0.csv"], "/profile" );

        Assert.Null( parsed.Options );
        Assert.StartsWith( "Not a usable path", parsed.Error );
    }

    [Fact]
    public void TheUsageNamesEverySwitch( )
    {
        foreach ( var name in new[] { "--composition", "--software", "--passthrough", "--trace", "--batches", "--profile", "--windowed", "--controls" } )
        {
            Assert.Contains( name, ProofOptions.Usage );
        }
    }

    [Fact]
    public void HelpNamesTheSwapChainAndItsRenderingRequirementInBothLanguages( )
    {
        Assert.Contains( "--composition swapchain", ProofOptions.Usage );
        Assert.Contains( "DirectComposition with the composition swap chain", ProofOptions.Usage );
        Assert.Contains( "Requires ANGLE EGL", ProofOptions.Usage );
        Assert.Contains( "合成交换链", ProofOptions.Usage );
    }

    [Fact]
    public void AnUnknownCompositionListsTheSwapChainAmongTheChoices( )
    {
        var parsed = ProofOptions.Parse( ["--composition", "unknown"], "/profile" );

        Assert.Null( parsed.Options );
        Assert.Contains( "swapchain", parsed.Error );
    }

    [Fact]
    public void SettingsLiveInTheProofsOwnProfile( )
    {
        var options = new ProofOptions( Path.Combine( "C:", "proof" ) );

        Assert.Equal( Path.Combine( "C:", "proof", "settings.json" ), options.SettingsPath );
    }
}
