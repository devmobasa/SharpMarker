using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input.Platform;
using SharpMarker.Foundation;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>
/// The save bar's button that copies the settings file's path: a copy glyph that shows a check for a moment once the path is copied, and why
/// the last copy failed, which the status line shows.
/// </summary>
internal sealed class CopyPathButton
{
    /// <summary>How long the check shows after a copy before the copy glyph returns.</summary>
    internal static readonly TimeSpan CopiedTime = TimeSpan.FromSeconds( 1.5 );

    internal Button View { get; } = new( );

    /// <summary>Why the settings path could not be copied; kept apart from a save's failure, which copying must not take back.</summary>
    internal string? Failure { get; private set; }

    /// <summary>Makes the button ready for a new save bar: its name, size and copy glyph, and its tooltip in the words of the text.</summary>
    internal void Prepare( EditorText text )
    {
        View.Name = EditorNames.CopyPath;
        View.Theme = CompanionTheme.Kit.GhostButton;
        View.Width = 3 * CompanionTheme.Unit;
        View.Height = 3 * CompanionTheme.Unit;
        View.Margin = new Thickness( 4, 0, 0, 0 );
        View.Content = Glyph( View, AboutIcons.Copy( ) );
        AutomationProperties.SetName( View, text.CopyPath );
        ToolTip.SetTip( View, text.CopyPath );
    }

    /// <summary>
    /// Copies the path to the clipboard and shows a check, or keeps why it could not in <see cref="Failure"/>. Answers whether it copied, so
    /// the window can bring the copy glyph back after <see cref="CopiedTime"/>.
    /// </summary>
    internal async Task<bool> CopyAsync( Func<IClipboard?> clipboardOf, string path, Func<ConfiguratorText> text )
    {
        Failure = null;
        try
        {
            var clipboard = clipboardOf( );
            if ( clipboard is null )
            {
                throw new InvalidOperationException( text( ).About.ClipboardUnavailable );
            }

            await clipboard.SetTextAsync( path );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            Failure = text( ).Editor.CopyFailure( error.Message );

            return false;
        }

        var check = AboutIcons.Check( );
        check.Stroke = CompanionTheme.Brushes.Success.Foreground;
        View.Content = check;
        ToolTip.SetTip( View, text( ).About.Copied );

        return true;
    }

    /// <summary>Brings the copy glyph and its tooltip back after a copy, in the words of the text as it is now.</summary>
    internal void ShowCopyGlyph( EditorText text )
    {
        View.Content = Glyph( View, AboutIcons.Copy( ) );
        ToolTip.SetTip( View, text.CopyPath );
    }

    private static Path Glyph( Button button, Path glyph )
    {
        glyph.Bind( Shape.StrokeProperty, button.GetObservable( TemplatedControl.ForegroundProperty ) );

        return glyph;
    }
}
