using System.Globalization;

namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseEditorText : EditorText
{
    public override string General => "常规";

    public override string GroupSection( string group, string section ) => $"{group}：{section}";

    public override string GroupExpanded( string group ) => $"{group}：已展开";

    public override string GroupCollapsed( string group ) => $"{group}：已收起";

    public override string ChangedValue( string label, string value ) => $"{label}：{value}";

    public override string Changed => "已更改";

    public override string EverythingDefault => "所有设置均为默认值";

    public override string ChangedSection( string title, int count ) => $"{title}，{count} 项已更改";

    public override string ChangedShortcuts( int count ) => $"{count} 个快捷键已更改 › 快捷键";
}
