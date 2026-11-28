using System.Globalization;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChinesePickerText : PickerText
{
    private readonly string _fillColor;

    private readonly string _outlineColor;

    private readonly string _quickColor;

    private readonly string _percent;

    private readonly string _chroma;

    private readonly string _degrees;

    private readonly string _hardToSeeOn;

    public SimplifiedChinesePickerText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        CloseTheColorPickerFirst = transform( "先关闭颜色选择器" );
        PenColor = transform( "画笔颜色" );
        TextColor = transform( "文本颜色" );
        NoteColor = transform( "便签颜色" );
        BoardColor = transform( "画板颜色" );
        _fillColor = transform( "填充 · {0} 个形状" );
        _outlineColor = transform( "轮廓 · {0} 个形状" );
        _quickColor = transform( "快捷颜色 {0} · {1}" );
        Copy = transform( "复制" );
        Paste = transform( "粘贴" );
        Pick = transform( "取色" );
        Revert = transform( "还原" );
        Default = transform( "默认" );
        Done = transform( "完成" );
        NoRecentColors = transform( "暂无最近颜色" );
        Lightness = transform( "亮度" );
        Chroma = transform( "色度" );
        Hue = transform( "色相" );
        Alpha = transform( "不透明度" );
        MakeReadable = transform( "提高对比度" );
        _percent = transform( "{0}%" );
        _chroma = transform( "{0:0.000}" );
        _degrees = transform( "{0}°" );
        _hardToSeeOn = transform( "在“{0}”上难以看清" );
    }

    public override string CloseTheColorPickerFirst { get; }

    public override string PenColor { get; }

    public override string TextColor { get; }

    public override string NoteColor { get; }

    public override string BoardColor { get; }

    public override string FillColor( int count ) => string.Format( CultureInfo.InvariantCulture, _fillColor, count );

    public override string OutlineColor( int count ) => string.Format( CultureInfo.InvariantCulture, _outlineColor, count );

    public override string QuickColor( int slot, string key ) => string.Format( CultureInfo.InvariantCulture, _quickColor, slot, key );

    public override string Copy { get; }

    public override string Paste { get; }

    public override string Pick { get; }

    public override string Revert { get; }

    public override string Default { get; }

    public override string Done { get; }

    public override string NoRecentColors { get; }

    public override string Lightness { get; }

    public override string Chroma { get; }

    public override string Hue { get; }

    public override string Alpha { get; }

    public override string MakeReadable { get; }

    public override string LightnessValue( double lightness ) =>
        string.Format( CultureInfo.InvariantCulture, _percent, OklchReadouts.Percent( lightness ) );

    public override string ChromaValue( double chroma ) => string.Format( CultureInfo.InvariantCulture, _chroma, chroma );

    public override string HueValue( double hue ) =>
        string.Format( CultureInfo.InvariantCulture, _degrees, OklchReadouts.Degrees( hue ) );

    public override string AlphaValue( double alpha ) => string.Format( CultureInfo.InvariantCulture, _percent, OklchReadouts.Percent( alpha ) );

    public override string HardToSeeOn( string board ) => string.Format( CultureInfo.InvariantCulture, _hardToSeeOn, board );
}
