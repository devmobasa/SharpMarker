using SharpMarker.Interaction.Menus;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>The landing palette's thrusters, with the sprites, shaders and nozzle paths they are drawn from, each made once.</summary>
internal sealed class ThrusterPainter( ChromeContext context ) : IDisposable
{
    private const int BytesPerPixel = 4;

    // Half of 255, rounded down: adding it before dividing by 255 rounds the premultiplied channel to nearest.
    private const int HalfChannel = 127;

    private static readonly SKColor Exhaust = new( 150, 196, 255 );

    private static readonly SKColor LegSteel = new( 150, 156, 168 );

    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    /// <summary>The landing legs' struts, kept rather than made for each leg of each frame.</summary>
    private readonly SKPaint _strut = new( ) { Color = LegSteel, StrokeWidth = 3, IsAntialias = true, StrokeCap = SKStrokeCap.Round };

    private static readonly float[] MetalStops = [0, 0.35f, 0.7f, 1];

    private static readonly float[] FlameStops = [0, 0.45f, 1];

    private static readonly SKSamplingOptions Smooth = new( SKFilterMode.Linear );

    private SKImage? _puff;

    private SKImage? _beam;

    private SKShader? _metal;

    private SKPath? _bell;

    private SKPath? _flame;

    private SKShader? _flameShade;

    /// <summary>
    /// The landing palette's thrusters: the light each exhaust casts down through its smoke, the smoke, the flames, and the nozzles
    /// on top. The light and smoke are soft sprites drawn once and scaled, so a frame costs no blur. The composer clips it to its bounds.
    /// </summary>
    internal void Paint( SKCanvas canvas, ThrustersVisual visual )
    {
        context.ResetPaint( _paint );
        foreach ( var jet in visual.Jets )
        {
            if ( jet.Glow > 0 )
            {
                _paint.Color = SKColors.White.WithAlpha( ( byte ) MathF.Round( jet.Glow * 190 ) );
                var beam = SKRect.Create( jet.Mouth.X - 46 * jet.Scale, jet.Mouth.Y, 92 * jet.Scale, 168 * MathF.Sqrt( jet.Scale ) );
                canvas.DrawImage( Beam( ), beam, Smooth, _paint );
            }
        }

        foreach ( var puff in visual.Puffs )
        {
            _paint.Color = SKColors.White.WithAlpha( ( byte ) MathF.Round( Math.Clamp( puff.Alpha, 0, 1 ) * 255 ) );
            var side = puff.Radius * 2;
            canvas.DrawImage( Puff( ), SKRect.Create( puff.Center.X - puff.Radius, puff.Center.Y - puff.Radius, side, side ), Smooth, _paint );
        }

        foreach ( var jet in visual.Jets )
        {
            Flame( canvas, jet );
            Nozzle( canvas, jet );
        }

        if ( visual.Legs is { Open: > 0 } legs )
        {
            LandingLeg( canvas, legs.Left, -1, legs.Open );
            LandingLeg( canvas, legs.Right, 1, legs.Open );
        }
    }

    /// <summary>A strut out from the panel to a small foot, swinging down and out from flat against it as it opens.</summary>
    private void LandingLeg( SKCanvas canvas, SharpMarker.Domain.Point2 root, float outward, float open )
    {
        var foot = new SKPoint( root.X + outward * 22 * open, root.Y + 20 * open );
        _paint.Color = LegSteel;
        canvas.DrawRoundRect( new SKRect( foot.X - 8, foot.Y - 1.5f, foot.X + 8, foot.Y + 1.5f ), 1.5f, 1.5f, _paint );
        canvas.DrawLine( root.X, root.Y, foot.X, foot.Y, _strut );
    }

    /// <summary>A short flame from the nozzle's mouth, white in the middle and blue at its tip, with bright shock diamonds along it.</summary>
    private void Flame( SKCanvas canvas, ThrusterJet jet )
    {
        if ( jet.Flame < 1 )
        {
            return;
        }

        var x = jet.Mouth.X;
        var top = jet.Mouth.Y;
        var alpha = ( byte ) MathF.Round( Math.Clamp( jet.Glow, 0, 1 ) * 255 );
        var halo = 8 * jet.Scale;
        _paint.Color = Exhaust.WithAlpha( ( byte ) (alpha / 3) );
        canvas.DrawOval( new SKRect( x - halo, top - 3, x + halo, top + jet.Flame * 0.7f ), _paint );

        using ( var scope = new CanvasScope( canvas ) )
        {
            // One flame of unit length, stretched to this one's; the paint's alpha fades its gradient.
            canvas.Translate( x, top );
            canvas.Scale( jet.Scale, jet.Flame );
            _paint.Shader = FlameShade( );
            _paint.Color = SKColors.White.WithAlpha( alpha );
            canvas.DrawPath( FlamePath( ), _paint );
            _paint.Shader = null;
        }

        for ( var diamond = 1; diamond <= 3; diamond++ )
        {
            var y = top + jet.Flame * diamond / 4f;
            var size = jet.Scale * (2.2f - diamond * 0.35f);
            _paint.Color = SKColors.White.WithAlpha( ( byte ) (alpha * (4 - diamond) / 4) );
            canvas.DrawOval( new SKRect( x - size, y - size * 0.7f, x + size, y + size * 0.7f ), _paint );
        }
    }

    /// <summary>A flame one unit long from its mouth at the origin, 7 px wide there and pointed at its tip.</summary>
    private SKPath FlamePath( )
    {
        if ( _flame is null )
        {
            using var builder = new SKPathBuilder( );
            builder.MoveTo( -3.5f, 0 );
            builder.LineTo( 3.5f, 0 );
            builder.QuadTo( 2, 0.6f, 0, 1 );
            builder.QuadTo( -2, 0.6f, -3.5f, 0 );
            builder.Close( );
            _flame = builder.Detach( );
        }

        return _flame;
    }

    /// <summary>White at the mouth, exhaust blue along the flame, gone at its tip.</summary>
    private SKShader FlameShade( ) => _flameShade ??= SKShader.CreateLinearGradient( new( 0, 0 ), new( 0, 1 ),
        [SKColors.White, Exhaust, Exhaust.WithAlpha( 0 )], FlameStops, SKShaderTileMode.Clamp );

    /// <summary>A small brushed-metal engine: a body with a rounded cap, and a flared bell whose mouth is dark inside.</summary>
    private void Nozzle( SKCanvas canvas, ThrusterJet jet )
    {
        using var scope = new CanvasScope( canvas );
        canvas.Translate( jet.Mouth.X, jet.Mouth.Y );
        canvas.Scale( jet.Scale );
        _paint.Shader = Metal( );
        _paint.Color = SKColors.White;
        canvas.DrawRoundRect( new SKRect( -5, -24, 5, -6 ), 3.5f, 3.5f, _paint );
        canvas.DrawPath( Bell( ), _paint );

        _paint.Shader = null;
        _paint.Color = new SKColor( 0, 0, 0, 90 );
        canvas.DrawRect( new SKRect( -4.5f, -7.5f, 4.5f, -6.5f ), _paint );
        _paint.Color = new SKColor( 24, 26, 32, 230 );
        canvas.DrawOval( new SKRect( -6, -1.3f, 6, 1.3f ), _paint );
    }

    /// <summary>The flared bell under a nozzle's body, with its mouth at the origin.</summary>
    private SKPath Bell( )
    {
        if ( _bell is null )
        {
            using var builder = new SKPathBuilder( );
            builder.MoveTo( -4, -7 );
            builder.LineTo( 4, -7 );
            builder.LineTo( 6, 0 );
            builder.LineTo( -6, 0 );
            builder.Close( );
            _bell = builder.Detach( );
        }

        return _bell;
    }

    /// <summary>A horizontal sweep from dark steel to a bright highlight left of centre, across a nozzle 12 px wide.</summary>
    private SKShader Metal( ) => _metal ??= SKShader.CreateLinearGradient( new( -6, 0 ), new( 6, 0 ),
        [new SKColor( 78, 82, 92 ), new SKColor( 232, 236, 242 ), new SKColor( 150, 156, 168 ), new SKColor( 64, 68, 78 )], MetalStops,
        SKShaderTileMode.Clamp );

    /// <summary>A round puff of pale blue-grey smoke, densest in the middle and thinning to nothing at its edge.</summary>
    private SKImage Puff( ) => _puff ??= Sprite( 64, 64, ( u, v ) =>
    {
        var distance = MathF.Min( 1, (u * u) + (v * v) );
        var falloff = 1 - distance;

        return (new SKColor( 214, 222, 236 ), falloff * falloff);
    } );

    /// <summary>A cone of exhaust light that widens and fades downwards from the nozzle, soft at its edges.</summary>
    private SKImage Beam( ) => _beam ??= Sprite( 64, 128, ( u, v ) =>
    {
        var down = (v + 1) / 2;
        var width = 0.1f + 0.9f * down;
        var across = u / width;
        var fade = 1 - down;

        return (new SKColor( 200, 222, 255 ), MathF.Exp( -3 * across * across ) * fade * MathF.Sqrt( fade ) * MathF.Min( 1, down * 12 ));
    } );

    /// <summary>Draws a sprite once from its colour and coverage at each pixel, with the pixel's centre from -1 to 1 each way.</summary>
    internal static SKImage Sprite( int width, int height, Func<float, float, (SKColor Color, float Coverage)> pixel )
    {
        using var bitmap = new SKBitmap( width, height, SKColorType.Rgba8888, SKAlphaType.Premul );

        var bytes = bitmap.GetPixelSpan( );
        var stride = bitmap.RowBytes;
        for ( var y = 0; y < height; y++ )
        {
            for ( var x = 0; x < width; x++ )
            {
                var (color, coverage) = pixel( (x + 0.5f) / width * 2 - 1, (y + 0.5f) / height * 2 - 1 );
                var alpha = ( byte ) MathF.Round( Math.Clamp( coverage, 0, 1 ) * byte.MaxValue );
                var at = y * stride + x * BytesPerPixel;
                bytes[at] = Premultiply( color.Red, alpha );
                bytes[at + 1] = Premultiply( color.Green, alpha );
                bytes[at + 2] = Premultiply( color.Blue, alpha );
                bytes[at + 3] = alpha;
            }
        }

        using var pixels = bitmap.PeekPixels( );

        return SKImage.FromPixelCopy( pixels );
    }

    /// <summary>A colour channel scaled by alpha and rounded to nearest, as Skia stores a premultiplied pixel.</summary>
    private static byte Premultiply( byte channel, byte alpha ) => ( byte ) ((channel * alpha + HalfChannel) / byte.MaxValue);

    public void Dispose( )
    {
        _puff?.Dispose( );
        _beam?.Dispose( );
        _metal?.Dispose( );
        _bell?.Dispose( );
        _flame?.Dispose( );
        _flameShade?.Dispose( );
        _strut.Dispose( );
        _paint.Dispose( );
    }
}
