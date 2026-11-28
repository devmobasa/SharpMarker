namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseShortcutsText : ShortcutsText
{
    public SimplifiedChineseShortcutsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        FinishPointer = transform( "先完成指针操作" );
        AddHint = transform( "+ 添加" );
        ChangeHint = transform( "←/→ 选择 · Enter 更改 · Delete 移除 · Escape 关闭" );
        AddFooter = transform( "←/→ 选择 · Enter 添加快捷键 · Escape 关闭" );
        _nowNone = transform( "当前：无快捷键" );
        _now = transform( "当前：{0}" );
        _changeTheShortcutFor = transform( "更改 {0} 的快捷键" );
        _replacing = transform( "正在替换 {0}" );
        CloseTheShortcutEditorFirst = transform( "先关闭快捷键编辑器" );
        ShortcutsChangedChooseAKeyAgain = transform( "快捷键已更改；请重新选择按键" );
        PressTheNewShortcutEscapeCancels = transform( "按下新快捷键 · Escape 取消" );
        AddingAShortcut = transform( "添加快捷键" );
        PressTheNewShortcutEscapeGoesBack = transform( "按下新快捷键 · Escape 返回" );
    }

    public override string CloseTheShortcutEditorFirst { get; }

    public override string ShortcutsChangedChooseAKeyAgain { get; }

    public override string PressTheNewShortcutEscapeCancels { get; }

    public override string AddingAShortcut { get; }

    public override string PressTheNewShortcutEscapeGoesBack { get; }
}
