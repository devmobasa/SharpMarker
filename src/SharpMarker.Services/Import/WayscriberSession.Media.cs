using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SharpMarker.Services.Images;

namespace SharpMarker.Services.Import;

internal sealed partial class WayscriberSession
{
    private const float DefaultTextSizePoints = 20;

    private const byte TextBackgroundAlpha = 77;

    private const float ContrastMidpointBrightness = Rgba.MaximumBrightness / 2f;

    private TextShape Text( JsonElement value, Style style, BoardLook look )
    {
        var font = value.GetProperty( "font_descriptor" );
        var weight = WayscriberTypography.FontWeight( Word( font, "weight", "normal" ) ) ?? DrawingDefaultLimits.DefaultFontWeight;
        var fontStyle = Word( font, "style" )
            .Trim( )
            .ToLowerInvariant( );

        var italic = fontStyle is "italic" or "oblique";
        var size = Number( value, "size", DefaultTextSizePoints ) * WayscriberTypography.PixelsPerPoint;
        var origin = Point( value, "x", "y" );
        var textStyle = new TextStyle( Word( font, "family", "Sans" ), size, weight, italic );
        if ( Flag( value, "background_enabled" ) )
        {
            textStyle = textStyle with { Background = TextBackground( look, style.Stroke ) };
        }

        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( origin, 0 ),
            Style = style,
            Text = Word( value, "text" ),
            TextStyle = textStyle,
            WrapWidth = OptionalWidth( value )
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
