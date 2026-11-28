namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChinesePresetsText : PresetsText
{
    public override string DeleteQuestion( string name ) => $"删除“{name}”？";

    public override string DeletePresetName( string name ) => $"删除预设 {name}";

    public override string DeletePaletteName( string name ) => $"删除调色板 {name}";

    public override string MoveColorLeft( string number ) => $"将颜色 {number} 左移";

    public override string MoveColorRight( string number ) => $"将颜色 {number} 右移";

    public override string RemoveColor( string number ) => $"移除颜色 {number}";

    public override string ColorName( string number ) => $"颜色 {number}";

    public override string KeyedColor( string color, string keys ) => $"{color} · 快捷键 {keys}";

    public override string OnlyFirstShown( int count ) => FormattableString.Invariant( $"工具栏和径向菜单只显示前 {count} 种颜色。" );

    public override string SlotTitle( int number, string tool ) => FormattableString.Invariant( $"槽位 {number} · {tool}" );

    public override string ClearSlotQuestion( string slot ) => $"清除 {slot}？保存前仅更改草稿。";

    public override string ClearSlotName( int number ) => FormattableString.Invariant( $"清除槽位 {number}" );

    public override string SlotColor( int number ) => FormattableString.Invariant( $"槽位 {number} 的颜色" );

    public override string SlotWidth( int number ) => FormattableString.Invariant( $"槽位 {number} 的宽度" );

    public override string SlotOpacity( int number ) => FormattableString.Invariant( $"槽位 {number} 的不透明度" );

    public override string Width( float width ) => FormattableString.Invariant( $"{width:0.#} 像素" );

    public override string Percent( double fraction ) => FormattableString.Invariant( $"{Math.Round( fraction * PresetNames.PercentScale )}%" );

    public override string SlotSummary( float width, double opacity ) =>
        FormattableString.Invariant( $"宽度 {width:0.#} 像素 · 不透明度 {Math.Round( opacity * PresetNames.PercentScale )}%" );

    public override string UnboundSlot( int number ) =>
        FormattableString.Invariant( $"保存预设 {number} 尚无快捷键；请在快捷键绑定中分配。" );

    public override string SaveSlot( string keys ) => $"在叠层中，按 {keys} 可将当前工具保存在此处。";

    public override string TooLong( int maximum ) => FormattableString.Invariant( $"最多使用 {maximum} 个字符。" );

    public override string TooManyColors( int maximum ) => FormattableString.Invariant( $"调色板最多容纳 {maximum} 种颜色。" );

    public override string Taken( string name ) => $"另一项已命名为“{name}”。";

    public override string PaletteIssue( int number, string problem ) => FormattableString.Invariant( $"调色板 {number}：{problem}" );

    public override string PresetIssue( int number, string problem ) => FormattableString.Invariant( $"预设 {number}：{problem}" );

    public override string SlotIssue( int number, string problem ) => FormattableString.Invariant( $"槽位 {number}：{problem}" );

    public override string OneColor( int count ) => FormattableString.Invariant( $"快捷颜色 · {count} 种颜色" );

    public override string ManyColors( int count ) => FormattableString.Invariant( $"快捷颜色 · {count} 种颜色" );

    public override string SlotSearch( string detail ) => $"预设槽位 · {detail}";

    public override string SlotSearchDetail( float width, string color ) => FormattableString.Invariant( $"{width:0.#} 像素 · {color}" );

    public override string PresetSearch( string tool ) => $"命名预设 · {tool}";
}
