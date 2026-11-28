using System.Globalization;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseHudText : HudText
{
    private readonly string _scroll;

    private readonly string _repeat;

    private static readonly Dictionary<MouseButton, string> ButtonCaptions = new( )
    {
        [MouseButton.Left] = "左键点击",
        [MouseButton.Right] = "右键点击",
        [MouseButton.Middle] = "中键点击",
        [MouseButton.Back] = "后退键",
        [MouseButton.Forward] = "前进键",
        [MouseButton.Extra1] = "附加键 1",
        [MouseButton.Extra2] = "附加键 2",
        [MouseButton.Extra3] = "附加键 3",
        [MouseButton.Extra4] = "附加键 4",
        [MouseButton.StylusPrimary] = "触控笔主键",
        [MouseButton.StylusSecondary] = "触控笔副键"
    };

    public SimplifiedChineseHudText( Func<string, string>? transform = null ) : base( transform, ButtonCaptions )
    {
        transform ??= static value => value;
        _scroll = transform( "滚动 {0}" );
        _repeat = transform( "{0} ×{1}" );
    }

    public override string Scroll( string direction ) => string.Format( CultureInfo.InvariantCulture, _scroll, direction );

    public override string Repeat( string label, int count ) => string.Format( CultureInfo.InvariantCulture, _repeat, label, count );
}
