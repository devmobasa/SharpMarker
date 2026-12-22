using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Configurator.Model;
using Tessera;

namespace SharpMarker.Configurator;

internal sealed partial class SaveBar
{
    /// <summary>
    /// Closing with unsaved edits, a save conflict or a broken file shows a notice above the save bar, with its own choices.
    /// The choices, and each group of them, wrap onto further right-aligned lines when one line would run past the window.
    /// </summary>
    internal Border Notice( )
    {
        _notice.Background = CompanionTheme.Brushes.Warning.Fill;
        _notice.CornerRadius = new CornerRadius( CompanionTheme.Metrics.CardRadius );
        _notice.Padding = new Thickness( 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit );
        _noticeText.Name = EditorNames.SaveNotice;
        _noticeText.TextWrapping = TextWrapping.Wrap;
        _noticeText.VerticalAlignment = VerticalAlignment.Center;
        var choices = new WrapPanel
        {
            ItemSpacing = CompanionTheme.Unit,
            LineSpacing = CompanionTheme.Unit,
            ItemsAlignment = WrapPanelItemsAlignment.End,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                _closing,
                _draft,
                _conflict,
                _stylesConflict,
                _broken,
                _stylesBroken
            }
        };

        _broken.Theme = CompanionTheme.Kit.SecondaryButton;
        _broken.Height = 4 * CompanionTheme.Unit;
        _stylesBroken.Theme = CompanionTheme.Kit.SecondaryButton;
        _stylesBroken.Height = 4 * CompanionTheme.Unit;
        _notice.Child = new AdaptiveRow( _noticeText, choices ) { MinStartWidth = 20 * CompanionTheme.Unit, StackedAlignment = HorizontalAlignment.Right };

        _noticeRow.Background = CompanionTheme.Brushes.Page;
        _noticeRow.BorderBrush = CompanionTheme.Brushes.BorderMuted;
        _noticeRow.BorderThickness = new Thickness( 0, 1, 0, 0 );
        _noticeRow.Padding = new Thickness( 4 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit, 3 * CompanionTheme.Unit, 0 );
        _noticeRow.IsVisible = false;
        _noticeRow.Child = _notice;

        return _noticeRow;
    }

    /// <summary>
    /// The save bar: whether edits are saved, the settings file, and the actions. Save and Discard appear only with unsaved
    /// edits, Save the one primary action; Reload only without them, as a quiet button, since nothing then waits to be done.
    /// </summary>
    internal Border Footer( )
    {
        var actionHeight = 4.5 * CompanionTheme.Unit;
        _discard = new ConfirmAction( _host.Text( ).Controls, EditorNames.Discard, Text.Discard, Text.Discard, actionHeight,
            async ( ) => await _flow.ReadAgainAsync( SaveScope.Both, discard: true ), destructive: true, question: DiscardQuestion );

        ToolTip.SetTip( _reload, Text.ReloadHelp );
        _reload.Theme = CompanionTheme.Kit.GhostButton;
        _save.Theme = CompanionTheme.Kit.PrimaryButton;
        _reload.Height = actionHeight;
        _save.Height = actionHeight;

        var actions = new WrapPanel
        {
            ItemSpacing = CompanionTheme.Unit,
            LineSpacing = CompanionTheme.Unit,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                _host.ResetAll( ),
                _reload,
                _discard.Trigger,
                _save
            }
        };

        var bar = new AdaptiveRow( SaveState( ), actions ) { MinStartWidth = 22 * CompanionTheme.Unit, StackedAlignment = HorizontalAlignment.Right };

        // With the top hairline, the padding leaves equal space above and below, so the bar's buttons line up with About.
        _bar.Background = CompanionTheme.Brushes.Page;
        _bar.BorderBrush = CompanionTheme.Brushes.BorderMuted;
        _bar.BorderThickness = new Thickness( 0, 1, 0, 0 );
        _bar.Padding = new Thickness( 4 * CompanionTheme.Unit, 1.75 * CompanionTheme.Unit, 3 * CompanionTheme.Unit, 1.75 * CompanionTheme.Unit + 1 );
        _bar.Child = new StackPanel { Spacing = CompanionTheme.Unit, Children = { _discard.Prompt, bar } };

        return _bar;
    }

    /// <summary>One unsaved change is discarded at once; more than one asks first and says how many would be lost.</summary>
    private string? DiscardQuestion( )
    {
        var count = _flow.UnsavedCount;

        return count > 1 ? Text.DiscardQuestion( count ) : null;
    }

    private StackPanel SaveState( )
    {
        var state = new StackPanel { Orientation = Orientation.Horizontal, Spacing = CompanionTheme.Unit, Children = { _dot, _state } };
        AutomationProperties.SetLiveSetting( _state, AutomationLiveSetting.Polite );
        AutomationProperties.SetLiveSetting( _status, AutomationLiveSetting.Polite );

        var path = new TextBlock
        {
            Name = EditorNames.ConfigPath,
            Text = _host.Session.Document.WritePath,
            FontSize = CompanionTheme.Type.Description.Size,
            Foreground = CompanionTheme.Brushes.TextFaint,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        ToolTip.SetTip( path, _host.Session.Document.WritePath );
        _copyPath.Prepare( Text );

        // A left-aligned grid sizes its star column to the path, so the copy button follows it and a long path is trimmed.
        var file = new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ), HorizontalAlignment = HorizontalAlignment.Left };
        file.Children.Add( path );
        Grid.SetColumn( _copyPath.View, 1 );
        file.Children.Add( _copyPath.View );

        return new StackPanel { Spacing = 2, Children = { state, _status, _problems.View, file } };
    }
}
