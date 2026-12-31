using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Wayscriber.Domain;

namespace Wayscriber.Configurator;

/// <summary>
/// The colour flyout's hue by chroma wheel, as the overlay's picker has it: hue around the rim and chroma outward, the shades sRGB cannot
/// show at the current lightness cut away. A press or drag picks the shade under the pointer, brought inside sRGB by giving up chroma.
/// The image is painted once per lightness step and pixel size, and the last few are kept.
/// </summary>
internal sealed class OklchWheel : Control
{
    /// <summary>The resolution a bitmap's pixels are given; the wheel is drawn into a rectangle, so it only names the default.</summary>
    private const double Dpi = 96;

    private const int KeptImages = 4;

    private const double KnobRadius = 7;

    private const double KnobRing = 2;

    private static readonly IPen KnobPen = new ImmutablePen( Brushes.White, KnobRing );

    private static readonly IPen KnobEdge = new ImmutablePen( new ImmutableSolidColorBrush( Color.FromArgb( 120, 0, 0, 0 ) ), 1 );

    private readonly List<(int Step, int Side, WriteableBitmap Image)> _images = [];

    private byte[] _pixels = [];

    private Oklch _shade;

    private Rgba _shown;

    /// <summary>Receives the shade picked on the wheel, already inside sRGB.</summary>
    internal event Action<Oklch>? Picked;

    /// <summary>The shade shown: its lightness chooses the wheel, its hue and chroma place the knob, filled with <paramref name="shown"/>.</summary>
    internal void Show( Oklch shade, Rgba shown )
    {
        _shade = shade;
        _shown = shown;
        InvalidateVisual( );
    }

    public override void Render( DrawingContext context )
    {
        var side = Math.Min( Bounds.Width, Bounds.Height );
        var pixels = ( int ) Math.Round( side * Scaling( ) );
        if ( pixels <= 0 )
        {
            return;
        }

        var square = new Rect( (Bounds.Width - side) / 2, (Bounds.Height - side) / 2, side, side );
        context.DrawImage( Image( pixels ), square );
        var offset = ChromaWheel.Offset( _shade, ( float ) (side / 2) );
        var knob = new Point( square.Center.X + offset.X, square.Center.Y + offset.Y );
        context.DrawEllipse( new ImmutableSolidColorBrush( StyleColors.ToColor( _shown with { A = byte.MaxValue } ) ), KnobPen, knob, KnobRadius,
            KnobRadius );

        context.DrawEllipse( null, KnobEdge, knob, KnobRadius + KnobRing, KnobRadius + KnobRing );
    }

    protected override void OnPointerPressed( PointerPressedEventArgs args )
    {
        base.OnPointerPressed( args );
        if ( !args
                .GetCurrentPoint( this )
                .Properties.IsLeftButtonPressed )
        {
            return;
        }

        args.Pointer.Capture( this );
        args.Handled = true;
        Pick( args.GetPosition( this ) );
    }

    protected override void OnPointerMoved( PointerEventArgs args )
    {
        base.OnPointerMoved( args );
        if ( args.Pointer.Captured == this )
        {
            Pick( args.GetPosition( this ) );
        }
    }

    protected override void OnPointerReleased( PointerReleasedEventArgs args )
    {
        base.OnPointerReleased( args );
        if ( args.Pointer.Captured == this )
        {
            args.Pointer.Capture( null );
        }
    }

    /// <summary>Picks the shade at a point of the control, as a press there would.</summary>
    internal void Pick( Point point )
    {
        var side = Math.Min( Bounds.Width, Bounds.Height );
        var centre = new Point( Bounds.Width / 2, Bounds.Height / 2 );
        var offset = new Vector2( ( float ) (point.X - centre.X), ( float ) (point.Y - centre.Y) );
        var shade = ChromaWheel
            .ShadeAt( offset, ( float ) (side / 2), _shade.Lightness, _shade.Hue )
            .InGamut( );

        Picked?.Invoke( shade );
    }

    private double Scaling( ) => TopLevel.GetTopLevel( this )?.RenderScaling ?? 1;

    private WriteableBitmap Image( int side )
    {
        var step = ChromaWheel.Step( _shade.Lightness );
        var index = IndexOf( step, side );
        if ( index >= 0 )
        {
            var found = _images[index];
            _images.RemoveAt( index );
            _images.Add( found );

            return found.Image;
        }

        WriteableBitmap? reusable = null;
        if ( _images.Count >= KeptImages )
        {
            var oldest = _images[0];
            _images.RemoveAt( 0 );
            if ( oldest.Side == side )
            {
                reusable = oldest.Image;
            }
            else
            {
                oldest.Image.Dispose( );
            }
        }

        var image = Paint( step, side, reusable );
        _images.Add( (step, side, image) );

        return image;
    }

    private int IndexOf( int step, int side )
    {
        for ( var index = 0; index < _images.Count; index++ )
        {
            if ( _images[index].Step == step && _images[index].Side == side )
            {
                return index;
            }
        }

        return -1;
    }

    private WriteableBitmap Paint( int step, int side, WriteableBitmap? reusable )
    {
        var row = side * ChromaWheel.BytesPerPixel;
        var length = side * row;
        if ( _pixels.Length < length )
        {
            _pixels = new byte[length];
        }

        ChromaWheel.Paint( _pixels.AsSpan( 0, length ), side, ChromaWheel.StepLightness( step ) );
        var image = reusable ?? new WriteableBitmap( new PixelSize( side, side ), new Vector( Dpi, Dpi ), PixelFormat.Bgra8888, AlphaFormat.Premul );
        using var target = image.Lock( );
        var rows = target.RowBytes == row ? 1 : side;
        var copyLength = target.RowBytes == row ? length : row;
        for ( var y = 0; y < rows; y++ )
        {
            Marshal.Copy( _pixels, y * row, target.Address + y * target.RowBytes, copyLength );
        }

        return image;
    }

    protected override void OnDetachedFromVisualTree( VisualTreeAttachmentEventArgs args )
    {
        base.OnDetachedFromVisualTree( args );
        foreach ( var image in _images )
        {
            image.Image.Dispose( );
        }

        _images.Clear( );
    }
}
