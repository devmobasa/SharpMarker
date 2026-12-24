using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

/// <summary>
/// How the drawing's colours are shown by a built-in colour profile. Normal shows them as drawn. Print shows the drawing as on white paper: boards
/// turn white, white and pale grey chalk turns dark, and any colour too light to read on paper is darkened, keeping its hue. High contrast
/// pushes ink away from its board's lightness and makes it more vivid, for a projector that washes colours out. Highlighters keep their
/// lightness in both, as they are meant to be pale. A view also has the halo pen strokes and shapes are shown with. Only the drawing changes:
/// images, the desktop and the overlay's own controls never do, and neither does the session. Custom mappings are a separate final-pixel pass.
/// </summary>
/// <remarks>Colours move in OKLab, where lightness is perceptual, so a colour keeps its hue while it gets darker or lighter.</remarks>
public sealed class InkColors
{
    /// <summary>Paper, for a board in Print.</summary>
    public static readonly Rgba Paper = new( 255, 255, 255 );

    /// <summary>The lightest ink that still reads on paper, in OKLab lightness: about 4:1 against white.</summary>
    public const float PrintMaxLightness = 0.6f;

    /// <summary>
    /// Up to this OKLab chroma Print treats a colour as a grey, folding light greys to dark; from <see cref="Colored"/> on as a colour,
    /// only darkened. Between the two it blends the rules, so a pale colour moves smoothly from one to the other.
    /// </summary>
    private const float Grey = 0.02f;

    private const float Colored = 0.08f;

    /// <summary>Text on a light card darkens to at most this OKLab lightness.</summary>
    private const float TextOnLight = 0.45f;

    /// <summary>Ink over a dark board, and text on a dark card, lightens to at least this OKLab lightness.</summary>
    private const float OnDark = 0.72f;

    /// <summary>OKLab lightness that ink and what is beneath it must differ by to read apart without a halo.</summary>
    public const float HaloLightness = 0.25f;

    /// <summary>OKLab distance under which ink of too close a lightness is hard to see over what is beneath it.</summary>
    public const float HaloDistance = 0.35f;

    /// <summary>The alpha of a fully opaque stroke's halo.</summary>
    public const byte StrokeHaloAlpha = 180;

    public static readonly InkColors AsDrawn = new( ColorProfile.Normal, StrokeHalo.Off, null );

    public static readonly InkColors Print = new( ColorProfile.Print, StrokeHalo.Off, null );

    public static readonly InkColors HighContrast = new( ColorProfile.HighContrast, StrokeHalo.Off, null );

    /// <summary>The views with a halo, by profile and then On and Auto, one of each, so that a view is the same object frame after frame.</summary>
    private static readonly InkColors[] Haloed =
    [
        new( ColorProfile.Normal, StrokeHalo.On, null ), new( ColorProfile.Normal, StrokeHalo.Auto, null ),
        new( ColorProfile.Print, StrokeHalo.On, null ), new( ColorProfile.Print, StrokeHalo.Auto, null ),
        new( ColorProfile.HighContrast, StrokeHalo.On, null ), new( ColorProfile.HighContrast, StrokeHalo.Auto, null )
    ];

    /// <summary>The board the drawing was on, for a drawing shown off it; null to use the background it is shown over.</summary>
    private readonly Backdrop? _drawnOn;

    private InkColors( ColorProfile profile, StrokeHalo halo, Backdrop? drawnOn )
    {
        Profile = profile;
        Halo = halo;
        _drawnOn = drawnOn;
    }

    public ColorProfile Profile { get; }

    /// <summary>The final-pixel mapping, separate from the built-in drawing transforms.</summary>
    public RenderColorProfile? Mapping { get; private init; }

    public bool ApplyToCanvas { get; private init; }

    public bool ApplyToUi { get; private init; }

    public static InkColors Custom( RenderColorProfile mapping, StrokeHalo halo, bool canvas = true, bool ui = false ) =>
        new( ColorProfile.Normal, halo, null ) { Mapping = mapping, ApplyToCanvas = canvas, ApplyToUi = ui };

    /// <summary>The halo pen strokes and shapes are shown with, as <see cref="StrokeHalo"/> describes; the drawing itself never changes.</summary>
    public StrokeHalo Halo { get; }

    /// <summary>Pen strokes and shapes are shown with a halo, everywhere or where their ink is hard to see.</summary>
    public bool Rimmed => Halo != StrokeHalo.Off;

    /// <summary>Every pen stroke and shape is shown with a halo, whatever lies beneath it.</summary>
    public bool RimmedEverywhere => Halo == StrokeHalo.On;

    /// <summary>What text halos contrast with in this view, as <see cref="TextHaloColor"/> describes; the text itself never changes.</summary>
    public TextHaloColor TextHalo { get; private init; }

    /// <summary>Text halos contrast with what lies under the text where that is known, rather than with the text's colour.</summary>
    public bool TextHaloOverBackground => TextHalo == TextHaloColor.Background;

    /// <summary>This view with the other text halo, made the first time it is asked for.</summary>
    private InkColors? _otherTextHalo;

    /// <summary>
    /// These colours with text halos that contrast with <paramref name="textHalo"/>. A view has one counterpart, made once, so either stays the
    /// same object frame after frame.
    /// </summary>
    public InkColors WithTextHalo( TextHaloColor textHalo )
    {
        if ( textHalo == TextHalo )
        {
            return this;
        }

        if ( _otherTextHalo is null )
        {
            _otherTextHalo = new( Profile, Halo, _drawnOn )
            {
                Mapping = Mapping,
                ApplyToCanvas = ApplyToCanvas,
                ApplyToUi = ApplyToUi,
                TextHalo = textHalo,
                _otherTextHalo = this
            };
        }

        return _otherTextHalo;
    }

    /// <summary>
    /// These colours without a custom mapping, for a page drawn into a frame that maps the whole canvas once everything on it is painted.
    /// </summary>
    public InkColors Unmapped( ) => Mapping is null ? this : For( Profile, Halo ).WithTextHalo( TextHalo );

    public static InkColors For( ColorProfile profile, StrokeHalo halo = StrokeHalo.Off )
    {
        if ( halo is StrokeHalo.On or StrokeHalo.Auto && Enum.IsDefined( profile ) )
        {
            return Haloed[( int ) profile * 2 + ( int ) halo - 1];
        }

        return profile switch
        {
            ColorProfile.Print => Print,
            ColorProfile.HighContrast => HighContrast,
            _ => AsDrawn
        };
    }

    /// <summary>
    /// These colours for a drawing taken off the board it was drawn on, as Copy as image does: its ink is shown as it is on that board,
    /// though the picture has no board, and text halos that read the background read that board, as on screen. A drawing without all of its
    /// page's shapes gives the page's <paramref name="redactions"/>, so that no halo reads what one of them hides on the board.
    /// </summary>
    public InkColors Over( Backdrop drawnOn, RedactionStack? redactions = null ) =>
        Profile == ColorProfile.Normal && !TextHaloOverBackground ? this : Copy( drawnOn, Desktop, redactions );

    /// <summary>
    /// These colours for a picture of what the screen shows made without the screen: an export, a copy or a capture. Text halos that read
    /// the background then read what the screen shows under a live page, its frozen desktop or nothing known, rather than a fresh capture or
    /// no desktop at all, so they come out as on screen. Views whose text halos follow the text's colour come back unchanged.
    /// </summary>
    public InkColors OverScreen( Viewport screen ) => TextHaloOverBackground
        ? Copy( _drawnOn, new( screen.Frozen, screen.DesktopArea ), Redactions )
        : this;

    /// <summary>The board the drawing was drawn on, for a drawing shown off it; text halos that read the background read it.</summary>
    public Backdrop? DrawnOn => _drawnOn;

    /// <summary>What the screen shows under a live page, for a picture made without the screen; null on screen.</summary>
    public ScreenDesktop? Desktop { get; private init; }

    /// <summary>The redactions of the page the drawing was taken off; null for a drawing shown with its own.</summary>
    public RedactionStack? Redactions { get; private init; }

    private InkColors Copy( Backdrop? drawnOn, ScreenDesktop? desktop, RedactionStack? redactions ) => new( Profile, Halo, drawnOn )
    {
        Redactions = redactions,
        Mapping = Mapping,
        ApplyToCanvas = ApplyToCanvas,
        ApplyToUi = ApplyToUi,
        TextHalo = TextHalo,
        Desktop = desktop
    };

    /// <summary>
    /// The backdrop as shown: in Print a board is paper, and so is the margin around an image scene's picture. Images and the desktop
    /// never change.
    /// </summary>
    public Backdrop Shown( Backdrop backdrop ) => Profile != ColorProfile.Print
        ? backdrop
        : backdrop.Color switch
        {
            { } color when color with { A = 255 } != Paper => backdrop with { Color = Paper with { A = color.A } },
            _ => backdrop
        };

    /// <summary>An ink colour as shown over <paramref name="background"/>, the background as shown; alpha is kept.</summary>
    public Rgba Ink( Rgba color, Backdrop background, bool highlighter = false )
    {
        if ( Profile == ColorProfile.Normal )
        {
            return color;
        }

        var (lightness, chroma, hue) = Lch( color );
        if ( Profile == ColorProfile.Print )
        {
            if ( highlighter )
            {
                return color;
            }

            // A grey folds about the middle, so white chalk prints black; a colour only darkens to what paper shows.
            var grey = lightness <= 0.5f ? lightness : 1 - lightness;
            var colored = MathF.Min( lightness, PrintMaxLightness );
            lightness = grey + (colored - grey) * Math.Clamp( (chroma - Grey) / (Colored - Grey), 0, 1 );
        }
        else
        {
            chroma *= 1.25f;
            if ( !highlighter && (_drawnOn ?? background).Board is { } board )
            {
                lightness = Lch( board )
                                .Lightness >=
                            0.5f
                    ? MathF.Min( lightness, 0.5f )
                    : MathF.Max( lightness, OnDark );
            }
        }

        return Rgb( lightness, chroma, hue, color.A );
    }

    /// <summary>
    /// A text's colour as shown. On a card it is set apart from the card as shown, whatever the board, so a white label on a black card
    /// stays white in Print and a sticky note's dark text stays dark in High contrast.
    /// </summary>
    /// <remarks>
    /// A card counts as much as its alpha and the text's <paramref name="opacity"/> let it cover: a clear card is no card, and a faint one
    /// lets the board shown through, composited over it as the renderer does, in sRGB. The board is the one the drawing was on for a drawing
    /// shown off it, as by Copy as image. Over the desktop, whose lightness is unknown, a card that covers less than half is no card.
    /// </remarks>
    public Rgba Text( Rgba text, Rgba? card, Backdrop background, float opacity = 1 )
    {
        var cover = card is { } backing ? backing.A / 255f * Math.Clamp( opacity, 0, 1 ) : 0;
        var board = Shown( _drawnOn ?? background ).Board;

        if ( Profile == ColorProfile.Normal || cover <= 0 || board is null && cover < 0.5f )
        {
            return Ink( text, background );
        }

        var shown = Ink( card!.Value, background );
        var under = board is { } paper ? Over( shown, paper, cover ) : shown;
        var (lightness, chroma, hue) = Lch( text );
        chroma *= Profile == ColorProfile.HighContrast ? 1.25f : 1;
        lightness = Lch( under )
                        .Lightness >=
                    0.5f
            ? MathF.Min( lightness, TextOnLight )
            : MathF.Max( lightness, OnDark );

        return Rgb( lightness, chroma, hue, text.A );
    }

    /// <summary>
    /// Whether ink is hard to see over a colour, both as shown: their OKLab lightness differs by less than <see cref="HaloLightness"/> and they
    /// are closer than <see cref="HaloDistance"/>, so yellow on white is, black on white is not, and red on a grey of its lightness is.
    /// </summary>
    public static bool Faint( Rgba ink, Rgba under )
    {
        var (inkLightness, inkChroma, inkHue) = Lch( ink );
        var (underLightness, underChroma, underHue) = Lch( under );
        var lightness = inkLightness - underLightness;
        if ( MathF.Abs( lightness ) >= HaloLightness )
        {
            return false;
        }

        var a = inkChroma * MathF.Cos( inkHue ) - underChroma * MathF.Cos( underHue );
        var b = inkChroma * MathF.Sin( inkHue ) - underChroma * MathF.Sin( underHue );

        return lightness * lightness + a * a + b * b < HaloDistance * HaloDistance;
    }

    /// <summary>A halo's colour for ink as shown: black under light ink and white under dark ink, as text halos are.</summary>
    public static Rgba HaloColor( Rgba ink ) => ink.IsLight( ) ? new( 0, 0, 0 ) : new( 255, 255, 255 );

    /// <summary>The colour where a stroke halo fully covers an opaque board, before final pixel mappings.</summary>
    public static Rgba StrokeHaloOver( Rgba ink, Rgba board, float opacity )
    {
        var alpha = MathF.Round( StrokeHaloAlpha * (opacity * ink.A / byte.MaxValue) );

        return Over( HaloColor( ink ), board, alpha / byte.MaxValue );
    }

    /// <summary><paramref name="top"/> covering <paramref name="cover"/> of <paramref name="bottom"/>, mixed in sRGB as Skia blends.</summary>
    private static Rgba Over( Rgba top, Rgba bottom, float cover ) => new( Mix( top.R, bottom.R, cover ), Mix( top.G, bottom.G, cover ),
        Mix( top.B, bottom.B, cover ) );

    private static byte Mix( byte top, byte bottom, float cover ) => ( byte ) MathF.Round( top * cover + bottom * (1 - cover) );

    /// <summary>OKLab lightness, chroma and hue of an sRGB colour.</summary>
    public static (float Lightness, float Chroma, float Hue) Lch( Rgba color )
    {
        var (r, g, b) = (Linear( color.R ), Linear( color.G ), Linear( color.B ));
        var l = MathF.Cbrt( 0.4122214708f * r + 0.5363325363f * g + 0.0514459929f * b );
        var m = MathF.Cbrt( 0.2119034982f * r + 0.6806995451f * g + 0.1073969566f * b );
        var s = MathF.Cbrt( 0.0883024619f * r + 0.2817188376f * g + 0.6299787005f * b );
        var lightness = 0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s;
        var a = 1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s;
        var bb = 0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s;

        return (lightness, MathF.Sqrt( a * a + bb * bb ), MathF.Atan2( bb, a ));
    }

    /// <summary>The sRGB colour nearest an OKLab lightness, chroma and hue: the chroma shrinks until the colour fits sRGB.</summary>
    public static Rgba Rgb( float lightness, float chroma, float hue, byte alpha )
    {
        lightness = Math.Clamp( lightness, 0, 1 );
        var (low, high) = (0f, chroma);
        var fitted = Linear( lightness, 0, hue );
        for ( var step = 0; step < 24; step++ )
        {
            var middle = step == 0 ? chroma : (low + high) / 2;
            var candidate = Linear( lightness, middle, hue );
            if ( Fits( candidate ) )
            {
                fitted = candidate;
                if ( step == 0 )
                {
                    break;
                }

                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return new( Encode( fitted.R ), Encode( fitted.G ), Encode( fitted.B ), alpha );
    }

    private static bool Fits( (float R, float G, float B) color ) =>
        color is { R: >= -1e-4f and <= 1.0001f, G: >= -1e-4f and <= 1.0001f, B: >= -1e-4f and <= 1.0001f };

    private static (float R, float G, float B) Linear( float lightness, float chroma, float hue )
    {
        var a = chroma * MathF.Cos( hue );
        var b = chroma * MathF.Sin( hue );
        var l = MathF.Pow( lightness + 0.3963377774f * a + 0.2158037573f * b, 3 );
        var m = MathF.Pow( lightness - 0.1055613458f * a - 0.0638541728f * b, 3 );
        var s = MathF.Pow( lightness - 0.0894841775f * a - 1.2914855480f * b, 3 );

        return (4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s, -1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s,
            -0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s);
    }

    private static float Linear( byte channel )
    {
        var value = channel / 255f;

        return value <= 0.04045f ? value / 12.92f : MathF.Pow( (value + 0.055f) / 1.055f, 2.4f );
    }

    private static byte Encode( float linear )
    {
        linear = Math.Clamp( linear, 0, 1 );
        var value = linear <= 0.0031308f ? linear * 12.92f : 1.055f * MathF.Pow( linear, 1 / 2.4f ) - 0.055f;

        return ( byte ) Math.Clamp( MathF.Round( value * 255 ), 0, 255 );
    }
}

/// <summary>
/// What the screen shows under a live page: the frozen desktop over <paramref name="Area"/>, the scene's area its monitor shows at 100%,
/// or the live desktop, whose pixels the overlay does not know.
/// </summary>
public sealed record ScreenDesktop( FrozenBackground? Frozen, Rect2 Area );
