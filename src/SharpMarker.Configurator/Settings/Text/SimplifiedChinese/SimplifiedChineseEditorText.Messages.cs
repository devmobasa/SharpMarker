namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseEditorText : EditorText
{
    public override string AddFontLabel( string label ) => $"要添加的 {label}";

    public override string CopyFailure( string detail ) => $"无法复制路径：{detail}";

    public override string SaveFailure( string detail ) => $"保存失败：{detail}";

    public override string FixToSave( string problem, int additional )
    {
        if ( additional == 0 )
        {
            return $"修正后才能保存 · {problem}";
        }

        return FormattableString.Invariant( $"修正后才能保存 · {problem}（另有 {additional} 项）" );
    }

    public override string FontUnavailable( string key ) => $"字体不可用 · {key}";

    public override string BindingConflicts( int count ) => FormattableString.Invariant( $"{count} 项快捷键冲突 · 查看快捷键绑定" );

    public override string DocumentNote( string label, string detail ) => $"{label} · {detail}";

    public override string Percent( double value ) => FormattableString.Invariant( $"{value:0.#}%" );

    public override string Pixels( string value ) => $"{value} 像素";

    public override string AdjacentUnit( double value, string? unit ) => FormattableString.Invariant( $"{value:0.##}{unit}" );

    public override string ButtonHeading( string label ) => $"{label} 按键";

    public override string DragToolLabel( string button, string gesture ) => $"{button} {gesture} 工具";

    public override string DragColorLabel( string button, string gesture ) => $"{button} {gesture} 颜色";
}
