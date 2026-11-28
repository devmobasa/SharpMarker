using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// What every chrome surface paints with: the text engine, the palette and the accent, the language of the node being painted and the
/// help style of the widget being painted, with the text styles, shortened labels and icons kept across frames. It holds no paint:
/// each surface's painter owns its own and hands it to the helpers here, so no paint's state passes from one surface to another.
/// </summary>
internal sealed class ChromeContext( SkiaTextLayoutEngine text ) : IDisposable
{
    /// <summary>How many shortened labels are kept before the cache starts again; far more than one screen of chrome shows.</summary>
    private const int MaximumFittedLabels = 512;

    /// <summary>How many icon tints are kept before they are made afresh: the chrome shows a few colours of icon at once.</summary>
    private const int MaximumIconTints = 64;

    /// <summary>How many shortcut captions are kept split into their keys; far more than one screen of rows shows.</summary>
    private const int MaximumKeyLists = 256;

    /// <summary>What a shortcut caption puts between a command's keys.</summary>
    private const string KeySeparator = " / ";

    /// <summary>Labels already shortened to a width, so repainting a label that does not fit allocates nothing once warmed.</summary>
    private readonly Dictionary<(string Label, TextStyle Style, float Width, string? Language), string> _fittedLabels = [];

    /// <summary>Shortcut captions already split into their keys, so repainting a row's keycaps allocates nothing once warmed.</summary>
    private readonly Dictionary<string, string[]> _keyLists = [];

    private readonly Dictionary<float, TextStyle> _styles = [];

    private readonly Dictionary<(float Size, int Weight), TextStyle> _weighted = [];

    private readonly Dictionary<(string Family, float Size, int Weight), TextStyle> _familyStyles = [];

    private readonly Dictionary<string, SKPicture> _icons = [];

    private readonly Dictionary<SKColor, SKColorFilter> _iconTints = [];

    private Rgba? _accentSource;

    private bool _accentLight;

    private static readonly ChromeAccent InitialAccent = DefaultAccent( );

    internal SkiaTextLayoutEngine TextEngine => text;

    /// <summary>The language of the node being painted, which its labels are shaped and shortened in.</summary>
    internal string? Language { get; set; }

    /// <summary>The help style of the widget being painted, which scales, recolours and outlines its text; none outside a widget.</summary>
    internal HelpStyleVisual? HelpStyle { get; set; }

    internal ChromePalette Palette { get; private set; } = ChromePalette.Dark;

    /// <summary>The chrome is painted in its light palette, as <c>ui.theme</c> asks, or else in its dark one.</summary>
    internal bool Light
    {
        get => ReferenceEquals( Palette, ChromePalette.Light );
        set
        {
            Palette = value ? ChromePalette.Light : ChromePalette.Dark;
            SetAccent( _accentSource );
        }
    }

    internal SKColor Panel => Palette.Panel;

    /// <summary>Text and icons on the panel and its plates.</summary>
    internal SKColor Ink => Palette.Ink;

    internal SKColor Accent { get; private set; } = RenderPrimitives.Color( InitialAccent.Accent );

    internal SKColor AccentText { get; private set; } = RenderPrimitives.Color( InitialAccent.Text );

    internal SKColor PressedPlate { get; private set; } = RenderPrimitives.Color( InitialAccent.Pressed );

    internal SKColor CheckedPlate { get; private set; } = RenderPrimitives.Color( InitialAccent.Checked );

    internal SKColor LinkInk { get; private set; } = RenderPrimitives.Color( InitialAccent.Link );

    /// <summary>Translucent edges and lines: <see cref="ChromePalette.Edge"/> at <paramref name="alpha"/>.</summary>
    internal SKColor Edge( byte alpha ) => Palette.Edge.WithAlpha( alpha );

    private static ChromeAccent DefaultAccent( )
    {
        var panel = ChromePalette.Dark.Panel;

        var accent = ChromePalette.Dark.DefaultAccent;

        return ChromeAccent.Derive( accent, new( panel.Red, panel.Green, panel.Blue ), accent, false );
    }

    internal bool SetAccent( Rgba? color )
    {
        if ( _accentSource == color && _accentLight == Light )
        {
            return false;
        }

        _accentSource = color;
        _accentLight = Light;
        var panel = new Rgba( Panel.Red, Panel.Green, Panel.Blue );
        var accent = ChromeAccent.Derive( color ?? Palette.DefaultAccent, panel, Palette.DefaultAccent, Light );
        Accent = RenderPrimitives.Color( accent.Accent );
        AccentText = RenderPrimitives.Color( accent.Text );
        PressedPlate = RenderPrimitives.Color( accent.Pressed );
        CheckedPlate = RenderPrimitives.Color( accent.Checked );
        LinkInk = RenderPrimitives.Color( accent.Link );

        return true;
    }

    /// <summary>
    /// Every node starts from the same paint, whatever the node before it left set, so a partial repaint paints as a fresh frame does: the
    /// laser trail's round caps, for one, would otherwise round the next slider track.
    /// </summary>
    internal void ResetPaint( SKPaint paint )
    {
        paint.Shader = null;
        paint.ColorFilter = null;
        paint.PathEffect = null;
        paint.BlendMode = SKBlendMode.SrcOver;
        paint.Style = SKPaintStyle.Fill;
        paint.StrokeWidth = 0;
        paint.StrokeCap = SKStrokeCap.Butt;
        paint.StrokeJoin = SKStrokeJoin.Miter;
        paint.Color = Panel;
    }

    internal float HelpFontSize( float size ) => size * (HelpStyle?.FontScale ?? 1);

    internal static SKColor HelpColor( Rgba? value, SKColor fallback ) => value is { } color ? RenderPrimitives.Color( color ) : fallback;

    internal SKColor HelpInk( SKColor fallback ) => HelpColor( HelpStyle?.TextColor, fallback );

    /// <summary>A one-pixel edge inside a rounded panel, light on the dark panel and dark on the light one.</summary>
    internal void Hairline( SKCanvas canvas, SKPaint paint, SKRect bounds, float radius )
    {
        var edge = bounds;
        var width = HelpStyle?.BorderWidth ?? 1;
        edge.Inflate( -width / 2, -width / 2 );
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = width;
        paint.Color = HelpColor( HelpStyle?.BorderColor, Edge( 34 ) );
        if ( width > 0 )
        {
            canvas.DrawRoundRect( edge, MathF.Max( 0, radius - width / 2 ), MathF.Max( 0, radius - width / 2 ), paint );
        }

        paint.Style = SKPaintStyle.Fill;
    }

    internal static void Plate( SKCanvas canvas, SKPaint paint, SKRect plate, SKColor color, float radius = 6 )
    {
        paint.Style = SKPaintStyle.Fill;
        paint.Color = color;
        canvas.DrawRoundRect( plate, radius, radius, paint );
    }

    internal static SKRect Inset( SKRect bounds, float x, float y ) => new( bounds.Left + x, bounds.Top + y, bounds.Right - x, bounds.Bottom - y );

    /// <summary>The keyboard's ring, 2 px wide just outside a plate, in the accent unless another colour reads better on it.</summary>
    internal void FocusRing( SKCanvas canvas, SKPaint paint, SKRect plate, SKColor? color = null, float radius = 6 )
    {
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 2;
        paint.Color = color ?? Accent;
        var ring = plate;
        ring.Inflate( 1, 1 );
        canvas.DrawRoundRect( ring, radius + 1, radius + 1, paint );
        paint.Style = SKPaintStyle.Fill;
    }

    /// <summary>The keys a shortcut caption lists, each to be drawn in a keycap of its own.</summary>
    internal string[] Keys( string shortcut )
    {
        if ( _keyLists.TryGetValue( shortcut, out var keys ) )
        {
            return keys;
        }

        if ( _keyLists.Count >= MaximumKeyLists )
        {
            _keyLists.Clear( );
        }

        keys = shortcut.Split( KeySeparator );
        _keyLists.Add( shortcut, keys );

        return keys;
    }

    internal void Label( SKCanvas canvas, SKPaint paint, string label, SKRect bounds, SKColor color, float size = 13, bool centered = false )
    {
        size = HelpFontSize( size );
        if ( !_styles.TryGetValue( size, out var style ) )
        {
            style = new( FontNames.Sans, size );
            _styles.Add( size, style );
        }

        if ( HelpStyle?.FontFamily is { } family )
        {
            style = FamilyStyle( family, size, style.Weight );
        }

        using var clip = new CanvasScope( canvas );
        canvas.ClipRect( bounds );
        label = FitLabel( label, style, MathF.Max( 0, bounds.Width - (centered ? 8 : 16) ) );
        var layout = text.Layout( label, style, null, Language );
        paint.Style = SKPaintStyle.Fill;
        paint.Color = HelpInk( color );
        var x = centered ? bounds.MidX - layout.Size.Width / 2 : bounds.Left + 8;
        text.Draw( canvas, label, style, null, new( x, bounds.MidY - layout.Size.Height / 2 ), paint, Language );
    }

    /// <summary>One line in an exact box: truncated with an ellipsis to fit, vertically centred, aligned at its start, centre or end.</summary>
    internal void Text( SKCanvas canvas, SKPaint paint, string value, SKRect box, SKColor color, float size, LabelAlign align = LabelAlign.Start,
        int weight = 400, string? family = null )
    {
        if ( value.Length == 0 || box.Width <= 0 )
        {
            return;
        }

        var style = family is null ? Style( size, weight ) : FamilyStyle( family, size, weight );
        using var clip = new CanvasScope( canvas );
        canvas.ClipRect( box );
        value = FitLabel( value, style, box.Width );
        var layout = text.Layout( value, style, null, Language );
        var x = align switch
        {
            LabelAlign.Center => box.MidX - layout.Size.Width / 2,
            LabelAlign.End => box.Right - layout.Size.Width,
            _ => box.Left
        };

        paint.Style = SKPaintStyle.Fill;
        paint.Color = HelpInk( color );
        text.Draw( canvas, value, style, null, new( x, box.MidY - layout.Size.Height / 2 ), paint, Language );
    }

    internal float Measure( string value, float size, int weight ) => text.Layout( value, Style( size, weight ), null, Language ).Size.Width;

    internal TextStyle Style( float size, int weight )
    {
        size = HelpFontSize( size );
        if ( !_weighted.TryGetValue( (size, weight), out var style ) )
        {
            style = new( FontNames.Sans, size, weight );
            _weighted.Add( (size, weight), style );
        }

        return style;
    }

    internal TextStyle FamilyStyle( string family, float size, int weight )
    {
        var key = (family, size, weight);
        if ( !_familyStyles.TryGetValue( key, out var style ) )
        {
            style = new( family, size, weight );
            _familyStyles.Add( key, style );
        }

        return style;
    }

    private string FitLabel( string label, TextStyle style, float width )
    {
        if ( text.Layout( label, style, null, Language )
                 .Size.Width <=
             width )
        {
            return label;
        }

        var key = (label, style, width, Language);
        if ( _fittedLabels.TryGetValue( key, out var fitted ) )
        {
            return fitted;
        }

        fitted = ShortenLabel( label, style, width );
        if ( _fittedLabels.Count >= MaximumFittedLabels )
        {
            _fittedLabels.Clear( );
        }

        _fittedLabels[key] = fitted;

        return fitted;
    }

    /// <summary>The longest start of the label that fits with an ellipsis, cut between whole characters; empty when even "…" does not fit.</summary>
    private string ShortenLabel( string label, TextStyle style, float width )
    {
        if ( text.Layout( "…", style, null, Language )
                 .Size.Width >
             width )
        {
            return "";
        }

        var breaks = StringInfo.ParseCombiningCharacters( label );
        var low = 0;
        var high = breaks.Length;
        while ( low < high )
        {
            var middle = (low + high + 1) / 2;
            var end = middle == breaks.Length ? label.Length : breaks[middle];
            if ( text.Layout( label[..end] + "…", style, null, Language )
                     .Size.Width <=
                 width )
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return label[..(low == breaks.Length ? label.Length : breaks[low])] + "…";
    }

    internal bool Icon( SKCanvas canvas, SKPaint paint, string key, SKRect bounds, SKColor color ) =>
        Icon( canvas, paint, key, new( bounds.MidX, bounds.MidY ), IconSize( bounds ), color );

    private static float IconSize( SKRect bounds ) =>
        MathF.Min( ToolbarIconStyle.GridPixels, MathF.Min( bounds.Width, bounds.Height ) - ToolbarIconStyle.ButtonInsetPixels );

    internal bool Icon( SKCanvas canvas, SKPaint paint, string key, SKPoint center, float size, SKColor color )
    {
        if ( IconPicture( key ) is not { } picture )
        {
            return false;
        }

        if ( size <= 0 )
        {
            return true;
        }

        paint.ColorFilter = IconTint( color );
        paint.Style = SKPaintStyle.Fill;
        using var canvasScope = new CanvasScope( canvas );
        canvas.Translate( center.X - size / 2, center.Y - size / 2 );
        canvas.Scale( size / 24 );
        canvas.DrawPicture( picture, paint );
        canvas.Restore( );
        paint.ColorFilter = null;

        return true;
    }

    /// <summary>An icon recorded once in white on a 24-unit grid, for the caller to tint and scale; none for a key with no icon.</summary>
    internal SKPicture? IconPicture( string key )
    {
        if ( !ToolbarIcons.Has( key ) )
        {
            return null;
        }

        if ( !_icons.TryGetValue( key, out var picture ) )
        {
            using var recorder = new SKPictureRecorder( );
            using var ink = new SKPaint { Color = SKColors.White, IsAntialias = true };
            ToolbarIcons.Draw( recorder.BeginRecording( SKRect.Create( 24, 24 ) ), key, new( 12, 12 ), 24, ink );
            picture = recorder.EndRecording( );
            _icons.Add( key, picture );
        }

        return picture;
    }

    /// <summary>The filter that draws an icon in a colour, kept for the colour rather than made for every icon drawn.</summary>
    private SKColorFilter IconTint( SKColor color )
    {
        if ( _iconTints.TryGetValue( color, out var tint ) )
        {
            return tint;
        }

        if ( _iconTints.Count >= MaximumIconTints )
        {
            ForgetIconTints( );
        }

        tint = SKColorFilter.CreateBlendMode( color, SKBlendMode.SrcIn );
        _iconTints.Add( color, tint );

        return tint;
    }

    private void ForgetIconTints( )
    {
        foreach ( var tint in _iconTints.Values )
        {
            tint.Dispose( );
        }

        _iconTints.Clear( );
    }

    public void Dispose( )
    {
        foreach ( var picture in _icons.Values )
        {
            picture.Dispose( );
        }

        _icons.Clear( );
        ForgetIconTints( );
    }
}

/// <summary>Where one line of chrome text sits in its box.</summary>
internal enum LabelAlign
{
    Start, Center, End
}
