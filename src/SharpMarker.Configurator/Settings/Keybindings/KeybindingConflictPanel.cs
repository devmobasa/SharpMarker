using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>What the conflict panel's buttons do.</summary>
internal sealed record ConflictChoices( Action Replace, Action Swap, Action Cancel, Action<CommandId> Show );

/// <summary>
/// The panel under a row when a chord the person chose belongs to other commands: it names them and offers Replace (the
/// default, focused), Swap when the chord replaced an existing one, Cancel, and a link that reveals each other command.
/// </summary>
internal sealed class KeybindingConflictPanel
{
    private const double PanelPadding = 12;

    private const double WarningGlyphSize = 14;

    private static readonly Geometry Warning = Geometry.Parse( "M 7 1 L 13 11.5 L 1 11.5 Z M 7 5 L 7 8 M 7 9.75 L 7 9.8" );

    private readonly ConfiguratorText _text;

    internal KeybindingConflictPanel( string suffix, PendingConflict pending, ConflictChoices choices, ConfiguratorText text )
    {
        _text = text;
        Replace = Button( KeybindingNames.OfSuffix( KeybindingNames.ConflictReplace, suffix ), text.Keybindings.Replace, CompanionTheme.Kit.PrimaryButton,
            text.Keybindings.ReplaceTip );
        Replace.Click += ( _, _ ) => choices.Replace( );

        var buttons = new WrapPanel { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit };
        buttons.Children.Add( Replace );
        if ( pending.CanSwap )
        {
            buttons.Children.Add( SwapButton( suffix, pending, choices ) );
        }

        var cancel = Button( KeybindingNames.OfSuffix( KeybindingNames.ConflictCancel, suffix ), text.Keybindings.Cancel, CompanionTheme.Kit.SecondaryButton,
            text.Keybindings.CancelTip );
        cancel.Click += ( _, _ ) => choices.Cancel( );
        buttons.Children.Add( cancel );

        var content = new StackPanel { Spacing = CompanionTheme.Unit };
        foreach ( var conflict in pending.Conflicts )
        {
            content.Children.Add( Line( suffix, conflict, choices ) );
        }

        content.Children.Add( buttons );
        View = new Border
        {
            Name = KeybindingNames.OfSuffix( KeybindingNames.ConflictPanel, suffix ),
            Background = CompanionTheme.Brushes.Warning.Fill,
            BorderBrush = CompanionTheme.Brushes.Warning.Foreground,
            BorderThickness = new Thickness( 1 ),
            CornerRadius = new CornerRadius( CompanionTheme.Metrics.ControlRadius ),
            Padding = new Thickness( PanelPadding ),
            Child = content
        };

        View.KeyDown += ( _, args ) => Cancelled( args, choices );
    }

    internal Border View { get; }

    internal Button Replace { get; }

    private static void Cancelled( KeyEventArgs args, ConflictChoices choices )
    {
        if ( args.Key != Key.Escape )
        {
            return;
        }

        args.Handled = true;
        choices.Cancel( );
    }

    private Button SwapButton( string suffix, PendingConflict pending, ConflictChoices choices )
    {
        var other = pending.Conflicts[0].Others[0];
        var label = _text.Commands.Entries[other].Label;
        var swap = Button( KeybindingNames.OfSuffix( KeybindingNames.ConflictSwap, suffix ), _text.Keybindings.Swap, CompanionTheme.Kit.SecondaryButton,
            _text.Keybindings.SwapTip( label ) );
        swap.Click += ( _, _ ) => choices.Swap( );

        return swap;
    }

    private StackPanel Line( string suffix, ChordConflict conflict, ConflictChoices choices )
    {
        var mark = new Path
        {
            Data = Warning,
            Width = WarningGlyphSize,
            Height = WarningGlyphSize,
            Stroke = CompanionTheme.Brushes.Warning.Foreground,
            StrokeThickness = 1.25,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            VerticalAlignment = VerticalAlignment.Center
        };

        var text = new TextBlock
        {
            Text = _text.Keybindings.ConflictSentence( conflict.Label, _text.Keybindings.CommandList( conflict.Others, _text.Commands ) ),
            FontSize = CompanionTheme.Type.Body.Size,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };

        var line = new WrapPanel { ItemSpacing = CompanionTheme.Unit, LineSpacing = 4, VerticalAlignment = VerticalAlignment.Center };
        line.Children.Add( mark );
        line.Children.Add( text );
        foreach ( var other in conflict.Others )
        {
            line.Children.Add( ShowLink( suffix, other, conflict.Others.Length > 1, choices ) );
        }

        return new StackPanel { Children = { line } };
    }

    private Button ShowLink( string suffix, CommandId other, bool named, ConflictChoices choices )
    {
        var label = _text.Commands.Entries[other].Label;
        var link = new Button
        {
            Name = KeybindingNames.OfSuffix( KeybindingNames.ConflictShow, suffix ) + (named ? NameParts.Separator + KeybindingNames.Suffix( other ) : ""),
            Content = named ? _text.Keybindings.ShowCommand( label ) : _text.Keybindings.Show,
            Theme = CompanionTheme.Kit.GhostButton,
            Height = 24,
            Padding = new Thickness( 6, 0 ),
            FontSize = CompanionTheme.Type.Body.Size,
            Foreground = CompanionTheme.Brushes.TextAccent
        };

        AutomationProperties.SetName( link, _text.Keybindings.ShowCommand( label ) );
        ToolTip.SetTip( link, _text.Keybindings.ScrollTo( label ) );
        link.Click += ( _, _ ) => choices.Show( other );

        return link;
    }

    private static Button Button( string name, string text, ControlTheme theme, string tip )
    {
        var button = new Button
        {
            Name = name,
            Content = text,
            Theme = theme,
            Height = KeybindingTheme.IconButtonSize,
            FontSize = CompanionTheme.Type.Body.Size
        };
        ToolTip.SetTip( button, tip );

        return button;
    }
}
