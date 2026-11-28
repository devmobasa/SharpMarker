namespace SharpMarker.Configurator;

/// <summary>The Keybindings page's note in the Windows preview: where its shortcuts work, and where the Windows-wide ones are set.</summary>
public abstract partial class EditorText
{
    public abstract string WindowsShortcutScope { get; }
}
