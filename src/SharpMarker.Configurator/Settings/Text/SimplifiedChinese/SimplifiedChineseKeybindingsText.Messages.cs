namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseKeybindingsText : KeybindingsText
{
    public override string UnsupportedTitleFor( string id ) => $"不支持的绑定 · {id}";

    public override string RemoveItem( string value ) => $"移除 {value}";

    public override string AddShortcut( string label ) => $"为 {label} 添加快捷键";

    public override string ResetShortcut( string label ) => $"将 {label} 重置为默认快捷键";

    public override string EditShortcuts( string label ) => $"以文本编辑 {label} 的快捷键";

    public override string KeepShortcut( string label ) => $"在 {label} 上保留共用快捷键";

    public override string CommandId( string id ) => $"命令 ID：{id}";

    public override string DefaultCaption( string chords ) => $"默认：{chords}";

    public override string ResetDefault( string chords ) => $"重置为默认值：{chords}";

    public override string RecordingName( string label ) => $"正在为 {label} 录制快捷键。请按键，或按 Esc 取消。";

    public override string ChipName( string chord, string label ) => $"{chord}，{label} 的快捷键";

    public override string ShowingChord( string chord ) => $"正在显示绑定到 {chord} 的命令";

    public override string FilterCount( string label, int count ) => FormattableString.Invariant( $"{label}，{count}" );

    public override string ShownCount( int count ) => FormattableString.Invariant( $"重置显示项（{count}）" );

    public override string GoTo( string category ) => $"转到 {category}";

    public override string NoSearchMatch( string query ) => $"没有与“{query}”匹配的快捷键绑定。";

    public override string NoChordMatch( string chord ) => $"没有命令使用 {chord}。";

    public override string SwapTip( string label ) => $"将此命令原来的快捷键分配给 {label}";

    public override string ShowCommand( string label ) => $"显示 {label}";

    public override string ScrollTo( string label ) => $"滚动到 {label}";

    public override string ConflictSentence( string chord, string names ) => $"{chord} 已由 {names} 使用。";

    public override string ListLast( string first, string last ) => $"{first} 和 {last}";

    public override string CannotBind( string key ) => $"无法绑定 {key}";

    public override string ShiftRefusal( string token ) => $"Shift 会将 {token} 变成其他字符，因此此快捷键永远不会触发";

    public override string RecorderRefusal( string reason ) => $"{reason}。请尝试其他按键，或按 Esc 取消。";

    public override string MultipleKeys( string input ) => $"绑定“{input}”中指定了多个按键。";

    public override string UnsupportedKey( string token ) => $"不支持按键“{token}”。";

    public override string NoKey( string input ) => $"绑定“{input}”中未指定按键。";

    public override string TextProblem( string token, string reason ) => $"{token}：{reason}";

    public override string UnknownCommand( string id ) => $"未知命令：{id}";

    public override string UnsupportedBinding( string label, string input ) => $"{label}：不支持的绑定“{input}”";

    public override string ExplicitCollision( string chord, string label, string winner ) =>
        $"{chord}：{label} 与 {winner} 冲突；{winner} 优先（显式绑定）";

    public override string DefaultCollision( string chord, string label, string winner ) =>
        $"{chord}：{label} 与 {winner} 冲突；{winner} 优先（默认绑定）";

    public override string ResetOne( int count ) => FormattableString.Invariant( $"重置 {count} 个快捷键？" );

    public override string ResetMany( int count ) => FormattableString.Invariant( $"重置 {count} 个快捷键？" );

    public override string ResetOneTaking( int count, string chords ) =>
        FormattableString.Invariant( $"重置 {count} 个快捷键？这会移除其他命令的 {chords} 绑定。" );

    public override string ResetManyTaking( int count, string chords ) =>
        FormattableString.Invariant( $"重置 {count} 个快捷键？这会移除其他命令的 {chords} 绑定。" );
}
