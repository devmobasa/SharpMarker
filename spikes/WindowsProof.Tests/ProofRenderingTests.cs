using Avalonia;

namespace SharpMarker.WindowsProof.Tests;

public sealed class ProofRenderingTests
{
    [Fact]
    public void TheSwapChainRequiresAngleAndDirectCompositionWithoutFallbacks( )
    {
        var options = new ProofOptions( "/profile", ProofComposition.SwapChain );
        var platform = Program.PlatformOptions( options );

        Assert.Equal( Win32RenderingMode.AngleEgl, Assert.Single( platform.RenderingMode ) );
        Assert.Equal( Win32CompositionMode.DirectComposition, Assert.Single( platform.CompositionMode ) );
        Assert.True( platform.UseCompositionSwapChain );
    }

    [Fact]
    public void ForcedSoftwareUsesTheRedirectionSurfaceWithoutASwapChain( )
    {
        var options = new ProofOptions( "/profile", ProofComposition.SwapChain, Software: true );
        var platform = Program.PlatformOptions( options );

        Assert.Equal( Win32RenderingMode.Software, Assert.Single( platform.RenderingMode ) );
        Assert.Equal( Win32CompositionMode.RedirectionSurface, Assert.Single( platform.CompositionMode ) );
        Assert.Null( platform.UseCompositionSwapChain );
    }

    [Theory]
    [InlineData( "winui", Win32CompositionMode.WinUIComposition )]
    [InlineData( "dcomp", Win32CompositionMode.DirectComposition )]
    [InlineData( "redirection", Win32CompositionMode.RedirectionSurface )]
    public void TheExistingModesKeepTheirCompositionTargets( string value, Win32CompositionMode expected )
    {
        var parsed = ProofOptions.Parse( ["--composition", value], "/profile" );
        var platform = Program.PlatformOptions( Assert.IsType<ProofOptions>( parsed.Options ) );

        Assert.Equal( expected, Assert.Single( platform.CompositionMode ) );
        Assert.Equal( new Win32PlatformOptions( ).RenderingMode, platform.RenderingMode );
        Assert.Null( platform.UseCompositionSwapChain );
    }

    [Theory]
    [InlineData( false, "AngleEgl" )]
    [InlineData( true, "Software" )]
    public void TheLogNamesTheRequestedSwapChainAndReportsWhenItCannotApply( bool software, string rendering )
    {
        var options = new ProofOptions( "/profile", ProofComposition.SwapChain, Software: software );
        var platform = Program.PlatformOptions( options );
        using var writer = new StringWriter( );

        Program.WritePlatformRequest( writer, options, platform );

        var log = writer.ToString( );
        Assert.Contains( $"Requested rendering: {rendering}{writer.NewLine}", log );
        Assert.Contains( $"Requested composition: DirectComposition (composition swap chain){writer.NewLine}", log );
        Assert.Contains( $"Passthrough: Window{writer.NewLine}", log );
        if ( software )
        {
            Assert.Contains( "Composition swap chain unavailable with --software. Using the software redirection surface.", log );
            Assert.Contains( "时无法启用合成交换链", log );
        }
        else
        {
            Assert.DoesNotContain( "unavailable", log );
        }
    }
}
