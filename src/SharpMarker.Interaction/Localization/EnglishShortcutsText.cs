namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishShortcutsText : ShortcutsText
{
    public EnglishShortcutsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        FinishPointer = transform( "Finish the pointer interaction first" );
        AddHint = transform( "+ Add" );
        ChangeHint = transform( "←/→ choose · Enter changes it · Delete removes it · Escape closes" );
        AddFooter = transform( "←/→ choose · Enter adds a shortcut · Escape closes" );
        _nowNone = transform( "Now: no shortcut" );
        _now = transform( "Now: {0}" );
        _changeTheShortcutFor = transform( "Change the shortcut for {0}" );
        _replacing = transform( "Replacing {0}" );
        CloseTheShortcutEditorFirst = transform( "Close the shortcut editor first" );
        ShortcutsChangedChooseAKeyAgain = transform( "Shortcuts changed; choose a key again" );
        PressTheNewShortcutEscapeCancels = transform( "Press the new shortcut · Escape cancels" );
        AddingAShortcut = transform( "Adding a shortcut" );
        PressTheNewShortcutEscapeGoesBack = transform( "Press the new shortcut · Escape goes back" );
    }

    public override string CloseTheShortcutEditorFirst { get; }

    public override string ShortcutsChangedChooseAKeyAgain { get; }

    public override string PressTheNewShortcutEscapeCancels { get; }

    public override string AddingAShortcut { get; }

    public override string PressTheNewShortcutEscapeGoesBack { get; }
}
