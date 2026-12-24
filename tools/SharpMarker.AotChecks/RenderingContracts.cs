using SharpMarker.Config;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Host;
using SkiaSharp;

namespace SharpMarker.AotChecks;

internal static class RenderingContracts
{
    internal static void Verify( string font )
    {
        using var text = new Rendering.SkiaTextLayoutEngine( File.ReadAllBytes( font ) );
        using var composer = new Rendering.FrameComposer( text );
        var app = new InteractionController( new AppConfig( ), TimeProvider.System, text, new( 800, 600 ) );
        app.Execute( "enter_rectangle_mode" );
        app.Handle( new PointerButton( 0, new( 250, 250 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 1, new( 350, 300 ), PointerButtons.Left, Modifiers.None ) );
        app.Handle( new PointerButton( 2, new( 350, 300 ), MouseButton.Left, false, Modifiers.None ) );
        using var pixels = new SKBitmap( 800, 600, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( pixels, app.Build( ), app.State.Viewport );
        if ( pixels.GetPixel( 250, 275 )
                 .Alpha ==
             0 ||
             composer.PathUsage.Entries == 0 ||
             text.Usage.Entries == 0 )
        {
            throw new InvalidOperationException( "Native rendering contract failed." );
        }

        Console.WriteLine( "Native production rendering, HarfBuzz and chrome contract passed." );
    }
}
