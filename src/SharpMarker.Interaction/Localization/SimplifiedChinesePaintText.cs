using SharpMarker.Domain;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChinesePaintText : PaintText
{
    private readonly string _pixels;

    private readonly string _inlinePixels;

    public SimplifiedChinesePaintText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _boxSize = transform( "{0} × {1}" );
        _length = transform( "{0} 像素" );
        Mixed = transform( "混合" );
        None = transform( "无" );
        EntryHint = transform( "Enter 应用 · Esc 取消" );
        PixelUnit = transform( "像素" );
        PenFeel = transform( "笔感" );
        Color = transform( "颜色" );
        Original = transform( "原始" );
        Preview = transform( "预览" );
        FontSample = transform( "中文 Aa Bb 0123" );
        _pixels = transform( "{0:0.##}px" );
        _inlinePixels = transform( "{0:0.##} px" );
    }

    public override string Mixed { get; }

    public override string None { get; }

    public override string EntryHint { get; }

    public override string PixelUnit { get; }

    public override string PenFeel { get; }

    public override string Color { get; }

    public override string Original { get; }

    public override string Preview { get; }

    public override string FontSample { get; }

    public override string SliderValue( float value, string unit, bool inline )
    {
        if ( unit == SliderUnitNames.Pixels )
        {
            return string.Format( System.Globalization.CultureInfo.InvariantCulture, inline ? _inlinePixels : _pixels, value );
        }

        return value.ToString( ValueFormats.TwoDecimals, System.Globalization.CultureInfo.InvariantCulture ) + unit;
    }

    public override string ColorValue( Rgba? value, bool mixed )
    {
        if ( mixed )
        {
            return Mixed;
        }

        return value is { } color ? color.ToHex( ) : None;
    }
}
