using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>The shortcut editor's prompts, conflicts and outcomes.</summary>
public sealed partial class ShortcutsText
{
    public required string CloseTheShortcutEditorFirst { get; init; }

    public required string ShortcutsChangedChooseAKeyAgain { get; init; }

    public required string PressTheNewShortcutEscapeCancels { get; init; }

    public required string AddingAShortcut { get; init; }

    public required string PressTheNewShortcutEscapeGoesBack { get; init; }

    public required string FinishPointer { get; init; }

    public required string AddHint { get; init; }

    public required string ChangeHint { get; init; }

    public required string AddFooter { get; init; }

    public required string NowNoneFormat { get; init; }

    public required string NowFormat { get; init; }

    public required string ChangeTheShortcutForFormat { get; init; }

    public required string ReplacingFormat { get; init; }

    public string Now( string keys ) =>
        string.Format( CultureInfo.InvariantCulture, keys.Length == 0 ? NowNoneFormat : NowFormat, keys );

    public string ChangeTheShortcutFor( string label ) =>
        string.Format( CultureInfo.InvariantCulture, ChangeTheShortcutForFormat, label );

    public string Replacing( string display ) =>
        string.Format( CultureInfo.InvariantCulture, ReplacingFormat, display );

    public static ShortcutsText English { get; } = new( )
    {
        FinishPointer = "Finish the pointer interaction first",
        AddHint = "+ Add",
        ChangeHint = "←/→ choose · Enter changes it · Delete removes it · Esc closes",
        AddFooter = "←/→ choose · Enter adds a shortcut · Esc closes",
        NowNoneFormat = "Now: no shortcut",
        NowFormat = "Now: {0}",
        ChangeTheShortcutForFormat = "Change the shortcut for {0}",
        ReplacingFormat = "Replacing {0}",
        CloseTheShortcutEditorFirst = "Close the shortcut editor first",
        ShortcutsChangedChooseAKeyAgain = "Shortcuts changed; choose a key again",
        PressTheNewShortcutEscapeCancels = "Press the new shortcut · Esc cancels",
        AddingAShortcut = "Adding a shortcut",
        PressTheNewShortcutEscapeGoesBack = "Press the new shortcut · Esc goes back"
    };

    public static ShortcutsText SimplifiedChinese { get; } = new( )
    {
        FinishPointer = "先完成指针操作",
        AddHint = "+ 添加",
        ChangeHint = "←/→ 选择 · Enter 更改 · Delete 移除 · Esc 关闭",
        AddFooter = "←/→ 选择 · Enter 添加快捷键 · Esc 关闭",
        NowNoneFormat = "当前：无快捷键",
        NowFormat = "当前：{0}",
        ChangeTheShortcutForFormat = "更改 {0} 的快捷键",
        ReplacingFormat = "正在替换 {0}",
        CloseTheShortcutEditorFirst = "先关闭快捷键编辑器",
        ShortcutsChangedChooseAKeyAgain = "快捷键已更改；请重新选择按键",
        PressTheNewShortcutEscapeCancels = "按下新快捷键 · Esc 取消",
        AddingAShortcut = "添加快捷键",
        PressTheNewShortcutEscapeGoesBack = "按下新快捷键 · Esc 返回"
    };
}
