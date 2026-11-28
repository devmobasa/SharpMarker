using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// Removing a template leaves a notice in its place, "Removed “Kanban”. Undo", which puts the template back where it was. The notice
/// stays until the next removal, an edit anywhere else, or leaving the page.
/// </summary>
internal sealed partial class BoardsPage
{
    private readonly Border _removedNotice = new( );

    private readonly TextBlock _removedText = new( ) { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };

    private readonly Button _undo = new( );

    private Removal? _removal;

    /// <summary>The template last removed, where it was, and the configuration as it stood once it was gone.</summary>
    private sealed record Removal( BoardTemplateConfig Template, int Place, string Stamp );

    /// <summary>Whether the removal notice is showing.</summary>
    internal bool IsOfferingUndo => _removal is not null;

    internal Button UndoButton => _undo;

    /// <summary>Takes the notice away, as leaving the page or the next removal does; the removal can no longer be undone.</summary>
    internal void DismissRemoval( )
    {
        _removal = null;
        _templates.Children.Remove( _removedNotice );
    }

    private void BuildRemovedNotice( )
    {
        _removedNotice.Name = BoardsNames.Removed;
        _removedNotice.Background = CompanionTheme.Brushes.Selected;
        _removedNotice.CornerRadius = new CornerRadius( CompanionTheme.Metrics.CardRadius );
        _removedNotice.Padding = new Thickness( 2 * CompanionTheme.Unit, CompanionTheme.Unit );
        AutomationProperties.SetLiveSetting( _removedText, AutomationLiveSetting.Polite );
        _undo.Name = BoardsNames.Undo;
        _undo.Content = _text.Boards.Undo;
        _undo.Theme = CompanionTheme.Kit.SecondaryButton;
        _undo.Height = SettingsTheme.ControlHeight;
        _undo.Click += ( _, _ ) => Undo( );
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ), ColumnSpacing = 2 * CompanionTheme.Unit };
        row.Children.Add( _removedText );
        Grid.SetColumn( _undo, 1 );
        row.Children.Add( _undo );
        _removedNotice.Child = row;
    }

    /// <summary>Puts the notice where the card was, naming the template that went.</summary>
    private void OfferUndo( BoardTemplateConfig template, int place, int position )
    {
        DismissRemoval( );
        var name = template.Name is { Length: > 0 } text ? text : template.Id;
        _removedText.Text = _text.Boards.Removed( name );
        AutomationProperties.SetName( _undo, _text.Boards.UndoRemoval( name ) );
        _templates.Children.Insert( Math.Min( position, _templates.Children.Count ), _removedNotice );
        _removal = new Removal( template, place, SettingsDefaults.Stamp( _document.Config ) );
    }

    /// <summary>Puts the template back in its place, unless another template has its id by now, with its card where the notice was.</summary>
    private void Undo( )
    {
        if ( _removal is not { } removal )
        {
            return;
        }

        DismissRemoval( );
        var restored = false;
        Update( boards =>
        {
            restored = boards.Templates.All( template => template.Id != removal.Template.Id );

            return restored ? Inserted( boards, removal ) : boards;
        } );

        if ( restored )
        {
            Restore( removal );
        }
    }

    private static BoardsConfig Inserted( BoardsConfig boards, Removal removal )
    {
        var place = Math.Min( removal.Place, boards.Templates.Length );

        return boards with { Templates = boards.Templates.Insert( place, removal.Template ) };
    }

    private void Restore( Removal removal )
    {
        var place = Math.Min( removal.Place, _cards.Count );
        var card = Make( place, removal.Template );
        _cards.Insert( place, card );
        foreach ( var later in _cards.Skip( place + 1 ) )
        {
            later.Index++;
        }

        ReconcileGallery( );
        ShowStart( );
        SelectCard( card, spotlight: false );
    }

    /// <summary>Takes the notice away when the configuration changed since the removal, which is an edit elsewhere.</summary>
    private void DismissWhenEdited( )
    {
        if ( _removal is { } removal && removal.Stamp != SettingsDefaults.Stamp( _document.Config ) )
        {
            DismissRemoval( );
        }
    }
}
