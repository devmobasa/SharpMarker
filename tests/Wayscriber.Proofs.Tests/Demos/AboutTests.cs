using SkiaSharp;
using Wayscriber.Proofs.Demos;

namespace Wayscriber.Proofs.Tests;

public sealed class AboutTests : IDisposable
{
    private const string Mapped = """
                                  {Default Queue}  -> zwlr_layer_shell_v1#13.get_layer_surface(new id zwlr_layer_surface_v1#17, wl_surface#3, wl_output#15, 3, "wayscriber")
                                  {Default Queue}  -> wl_surface#3.attach(wl_buffer#25, 0, 0)
                                  {Default Queue} wl_keyboard#20.enter(2, wl_surface#3, array[0])
                                  """;

    private const string Unmapped = Mapped +
                                    """

                                    {Default Queue}  -> wl_surface#3.attach(nil, 0, 0)
                                    {Default Queue} wl_keyboard#20.leave(26, wl_surface#3)
                                    {Default Queue}  -> wl_surface#31.attach(wl_buffer#40, 0, 0)
                                    {Default Queue} wl_keyboard#20.enter(27, wl_surface#31, array[0])
                                    """;

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-proof-about-" ).FullName;

    [Theory]
    [InlineData( "Wayscriber.App.dll", true, true, "Wayscriber.Configurator.dll" )]
    [InlineData( "Wayscriber.App", true, true, "wayscriber-configurator" )]
    [InlineData( "Wayscriber.App.dll", false, true, "wayscriber-configurator" )]
    [InlineData( "Wayscriber.App", true, false, null )]
    public void TheProofHashesTheCompanionThatTheApplicationWillLaunch( string application, bool managed, bool native, string? expected )
    {
        var bundle = Directory.CreateDirectory( Path.Combine( _root, "configurator" ) ).FullName;

        if ( managed )
        {
            File.WriteAllText( Path.Combine( bundle, "Wayscriber.Configurator.dll" ), "managed" );
        }

        if ( native )
        {
            File.WriteAllText( Path.Combine( bundle, "wayscriber-configurator" ), "native" );
        }

        if ( expected is null )
        {
            Assert.Throws<ProofFailure>( ( ) => Proof.Companion( Path.Combine( _root, application ) ) );
        }
        else
        {
            Assert.Equal( Path.Combine( bundle, expected ), Proof.Companion( Path.Combine( _root, application ) ) );
        }
    }

    [Fact]
    public void TheOverlayIsUnmappedByANilAttachAndKeepsItsOwnLastFocusEventWhateverOtherSurfacesReceive( )
    {
        Assert.Equal( (true, "enter"), About.OverlayState( Mapped ) );
        Assert.Equal( (false, "leave"), About.OverlayState( Unmapped ) );
        Assert.Equal( (true, "enter"), About.OverlayState( Unmapped +
                                                           """

                                                           {Default Queue}  -> wl_surface#3.attach(wl_buffer#25, 0, 0)
                                                           {Default Queue} wl_keyboard#20.enter(68, wl_surface#3, array[0])
                                                           """ ) );
    }

    [Fact]
    public void ARecreatedLayerSurfaceIsJudgedAloneAndATraceWithoutOneFails( )
    {
        var recreated = Unmapped +
                        """

                        {Default Queue}  -> zwlr_layer_shell_v1#13.get_layer_surface(new id zwlr_layer_surface_v1#41, wl_surface#42, wl_output#15, 3, "wayscriber")
                        """;

        Assert.Equal( (false, ( string? ) null), About.OverlayState( recreated ) );
        Assert.Throws<ProofFailure>( ( ) => About.OverlayState( "{Default Queue}  -> wl_surface#3.attach(wl_buffer#25, 0, 0)" ) );
    }

    [Fact]
    public void WindowCropsKeepTheirMarginInsideTheScreenshot( )
    {
        Assert.Equal( new SKRectI( 376, 222, 904, 577 ), About.CropBox( (400, 246, 480, 307), 1280, 800 ) );
        Assert.Equal( new SKRectI( 0, 0, 1280, 720 ), About.CropBox( (10, 5, 1260, 700), 1280, 720 ) );
    }

    [Fact]
    public async Task TheAboutDemoIsRefusedWithoutItsApplicationBeforeAnythingIsCreated( )
    {
        var output = Path.Combine( _root, "untouched" );

        Assert.Equal( 2, await Program.Main( ["demo", "about", "--output", output] ) );
        Assert.False( Directory.Exists( output ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
