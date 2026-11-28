using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Configurator;

/// <summary>
/// Inside Hyprland, the page shows which shortcuts Hyprland takes before the overlay sees them: a badge on each row, the "Taken by Hyprland"
/// filter, a warning when a recorded or typed chord is one of them, and, when the shortcut being found is one, what Hyprland does with it
/// above the commands that hold it. Outside Hyprland, and without a source, none of this shows.
/// </summary>
internal sealed partial class KeybindingsPage
{
    private const double FindCardPadding = 12;

    private readonly HyprlandKeySource? _hyprland;

    private readonly Border _hyprlandFind = new( ) { Name = KeybindingNames.HyprlandFind, IsVisible = false };

    private HyprlandKeyMap HyprlandMap => _hyprland?.Map ?? HyprlandKeyMap.Empty;

    /// <summary>Adds the place for what a found shortcut does in Hyprland, and follows the source's readings while the page is shown.</summary>
    private void AddHyprland( )
    {
        View.Children.Add( _hyprlandFind );
        if ( _hyprland is not { } source )
        {
            return;
        }

        _toolbar.HyprlandRefresh.Click += ( _, _ ) => source.Refresh( );
        View.AttachedToVisualTree += ( _, _ ) => Follow( source );
        View.DetachedFromVisualTree += ( _, _ ) => source.Changed -= Sync;
    }

    private void Follow( HyprlandKeySource source )
    {
        source.Changed -= Sync;
        source.Changed += Sync;
        Sync( );
    }

    /// <summary>Shows each row's Hyprland badge and the toolbar's Hyprland actions for the current reading.</summary>
    private void ShowHyprlandRows( KeybindingEditor model )
    {
        foreach ( var row in _rows )
        {
            row.ShowHyprland( model.HyprlandKeys( row.Command.Id ) );
        }

        _toolbar.ShowHyprland( _hyprland?.Reading ?? HyprlandBindsReading.NotHyprland );
    }

    /// <summary>
    /// Above the commands bound to the shortcut being found, or to a search that is one chord, shows what Hyprland does with that shortcut,
    /// since Hyprland runs it before any of them.
    /// </summary>
    private void ShowHyprlandFind( KeybindingEditor model )
    {
        var chord = _findChord ?? SearchChord( );
        _hyprlandFind.IsVisible = false;
        _hyprlandFind.Child = null;
        if ( chord is null || model.HyprlandTakers( chord ) is not { IsEmpty: false } takers )
        {
            return;
        }

        var label = MouseButtonNames.ToLabel( ChordText.Parse( chord ).Display );
        _hyprlandFind.Child = FindCard( label, takers );
        _hyprlandFind.IsVisible = true;
    }

    /// <summary>The search text when it is exactly one chord, such as "ctrl+alt+delete"; otherwise null.</summary>
    private string? SearchChord( )
    {
        var query = _toolbar.SearchText.Trim( );
        if ( query.Length == 0 || query.Any( char.IsWhiteSpace ) )
        {
            return null;
        }

        return ChordText.Parse( query ).Valid ? query : null;
    }

    private StackPanel FindCard( string label, ImmutableArray<HyprlandBind> takers )
    {
        var card = new StackPanel { Spacing = CompanionTheme.Unit };
        foreach ( var bind in takers )
        {
            card.Children.Add( FindEntry( label, bind ) );
        }

        return card;
    }

    private Border FindEntry( string label, HyprlandBind bind )
    {
        var yours = bind.RunsSharpMarker;
        var title = _text.Keybindings.HyprlandBadge( bind.Action );
        var sentence = yours ? _text.Keybindings.HyprlandFindYours( label ) : _text.Keybindings.HyprlandFindTaken( label );
        var entry = new Border
        {
            Background = yours ? CompanionTheme.Brushes.Surface : CompanionTheme.Brushes.Warning.Fill,
            BorderBrush = yours ? CompanionTheme.Brushes.Border : CompanionTheme.Brushes.Warning.Foreground,
            BorderThickness = new Thickness( 1 ),
            CornerRadius = new CornerRadius( CompanionTheme.Metrics.ControlRadius ),
            Padding = new Thickness( FindCardPadding ),
            Child = FindLines( title, sentence, bind )
        };

        AutomationProperties.SetName( entry, string.Join( ' ', title, sentence ) );

        return entry;
    }

    /// <summary>What the bind does, what pressing the chord does, and what Hyprland runs when that differs from the description.</summary>
    private StackPanel FindLines( string title, string sentence, HyprlandBind bind )
    {
        var lines = new StackPanel { Spacing = 2 };
        lines.Children.Add( FindLine( title, 14, CompanionTheme.Brushes.Text, CompanionTheme.Type.BodyStrong.Weight ) );
        lines.Children.Add( FindLine( sentence, 12.5, CompanionTheme.Brushes.TextMuted, FontWeight.Normal ) );
        if ( bind.Action != bind.Command )
        {
            lines.Children.Add( FindLine( _text.Keybindings.HyprlandRuns( bind.Command ), 12, CompanionTheme.Brushes.TextFaint, FontWeight.Normal ) );
        }

        return lines;
    }

    private static TextBlock FindLine( string text, double size, IBrush brush, FontWeight weight ) => new( )
    {
        Text = text,
        FontSize = size,
        FontWeight = weight,
        Foreground = brush,
        TextWrapping = TextWrapping.Wrap
    };

    /// <summary>
    /// Shows the Hyprland warning under the row when a chord new to the command is one a bind other than Wayscriber's own takes first, and
    /// returns whether it did. Keep anyway goes on with <paramref name="keep"/>; Cancel runs <paramref name="cancel"/>.
    /// </summary>
    private bool WarnHyprland( KeybindingRow row, IEnumerable<string> chords, Action keep, Action cancel )
    {
        var warnings = Model( ).HyprlandWarnings( row.Command.Id, chords );
        if ( warnings.IsEmpty )
        {
            return false;
        }

        var panel = new HyprlandWarningPanel( row.Suffix, warnings, ( ) => KeepAnyway( keep ), cancel, _text.Keybindings );
        Enter( new KeybindingInteractionEvent.HyprlandWarned( row ) );
        row.ShowInline( panel.View );
        panel.Keep.Focus( );

        return true;
    }

    private void KeepAnyway( Action keep )
    {
        Enter( Ended );
        keep( );
    }
}
