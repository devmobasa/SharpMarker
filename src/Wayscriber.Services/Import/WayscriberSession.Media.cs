using System.Text.Json;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Rendering;
using Wayscriber.Services.Images;

namespace Wayscriber.Services.Import;

internal sealed partial class WayscriberSession
{
    private const float DefaultTextSizePoints = 20;

    private const byte TextBackgroundAlpha = 77;

    private const float ContrastMidpointBrightness = Rgba.MaximumBrightness / 2f;

    private static readonly Rgba LightStickyNoteInk = new( byte.MaxValue, byte.MaxValue, byte.MaxValue );

    private TextShape Text( JsonElement value, Style style, BoardLook look )
    {
        var textStyle = ReadTextStyle( value );
        if ( Flag( value, "background_enabled" ) )
        {
            textStyle = textStyle with { Background = TextBackground( look, style.Stroke ) };
        }

        return LayoutText( value, style, textStyle, Word( value, "text" ), OptionalWidth( value ) );
    }

    private TextShape StickyNote( JsonElement value )
    {
        var text = value
            .GetProperty( "text" )
            .GetString( );
        if ( text is null )
        {
            throw new FormatException( );
        }

        var background = Color( value.GetProperty( "background" ) );
        var textStyle = ReadTextStyle( value ) with { Background = background };
        var style = new Style( StickyNoteInk( background ), DefaultStrokeWidthPixels, null, 1, LineCap.Round, LineJoin.Round );
        var wrapWidth = OptionalWidth( value ) ?? StickyNotes.WrapWidth( textStyle.Size );

        return LayoutText( value, style, textStyle, text, wrapWidth );
    }

    private static TextStyle ReadTextStyle( JsonElement value )
    {
        var font = value.GetProperty( "font_descriptor" );
        var weight = WayscriberTypography.FontWeight( Word( font, "weight", "normal" ) ) ?? DrawingDefaultLimits.DefaultFontWeight;
        var fontStyle = Word( font, "style" )
            .Trim( )
            .ToLowerInvariant( );

        var italic = fontStyle is "italic" or "oblique";
        var size = Number( value, "size", DefaultTextSizePoints ) * WayscriberTypography.PixelsPerPoint;

        return new( Word( font, "family", FontNames.Sans ), size, weight, italic );
    }

    private TextShape LayoutText( JsonElement value, Style style, TextStyle textStyle, string text, float? wrapWidth )
    {
        var origin = Point( value, "x", "y" );
        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( origin, 0 ),
            Style = style,
            Text = text,
            TextStyle = textStyle,
            WrapWidth = wrapWidth
        };

        // Native admission is pure: reject length, style and geometry before allocating font/glyph/caret structures.
        var page = Scene.Create( nameof( TextShape ) ) with { Shapes = [shape] };
        if ( !DocumentValidator.ValidatePage( page, _assets.ToImmutable( ), _kinds ).IsEmpty )
        {
            throw new FormatException( );
        }

        using var metrics = new SkiaTextLayoutEngine( );
        var layout = metrics.Layout( shape.Text, textStyle, shape.WrapWidth );
        if ( !layout.Lines.IsEmpty )
        {
            origin = new( origin.X, origin.Y - layout.Lines[0].Baseline );
        }

        return shape with { Placement = new( origin, 0 ) };
    }

    private static Rgba StickyNoteInk( Rgba background ) => background.IsLight( ) ? StickyNotes.Ink : LightStickyNoteInk;

    private static Rgba TextBackground( BoardLook look, Rgba ink )
    {
        // The imported board is known only when opaque. A live/unknown backdrop uses Wayscriber's text-colour fallback.
        var ground = look.Color is { A: byte.MaxValue } color ? color : ink;
        var channel = ground.Brightness( ) > ContrastMidpointBrightness ? ( byte ) 0 : byte.MaxValue;

        return new( channel, channel, channel, TextBackgroundAlpha );
    }

    private static float? OptionalWidth( JsonElement value )
    {
        if ( !value.TryGetProperty( "wrap_width", out var width ) || width.ValueKind == JsonValueKind.Null )
        {
            return null;
        }

        return width.GetSingle( );
    }

    private ImageShape Image( JsonElement value )
    {
        var data = value.GetProperty( "data" );
        var bytes = data.GetProperty( "bytes" ).GetBytesFromBase64( );
        var admitted = ImageImporter.Admit( bytes, CancellationToken.None );
        if ( admitted.Asset is not { } asset || admitted.Png is null )
        {
            throw new FormatException( );
        }

        _images[asset.Id] = admitted.Png;
        _assets[asset.Id] = asset;

        return new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( Point( value, "x", "y" ), 0 ),
            Style = ReadStyle( value ),
            Asset = asset.Id,
            Size = Size( value )
        };
    }
}
