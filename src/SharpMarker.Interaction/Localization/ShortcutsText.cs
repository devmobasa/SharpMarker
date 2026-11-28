namespace SharpMarker.Interaction.Localization;

/// <summary>The shortcut editor's prompts, conflicts and outcomes.</summary>
public abstract partial class ShortcutsText
{
    public abstract string CloseTheShortcutEditorFirst { get; }

    public abstract string ShortcutsChangedChooseAKeyAgain { get; }

    public abstract string PressTheNewShortcutEscapeCancels { get; }

    public abstract string AddingAShortcut { get; }

    public abstract string PressTheNewShortcutEscapeGoesBack { get; }
}
