using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using SharpMarker.Services.Shortcuts;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>
/// The panel under a row when a chord the person recorded or typed is one Hyprland takes first: it names each Hyprland bind, then offers
/// Keep anyway (focused) and Cancel. It warns and never blocks; Escape cancels.
/// </summary>
internal sealed class HyprlandWarningPanel
{
    private const double PanelPadding = 12;

    private const double WarningGlyphSize = 14;

    private static readonly Geometry Warning = Geometry.Parse( "M 7 1 L 13 11.5 L 1 11.5 Z M 7 5 L 7 8 M 7 9.75 L 7 9.8" );

    internal HyprlandWarningPanel( string suffix, ImmutableArray<HyprlandTakenKey> warnings, Action keep, Action cancel, KeybindingsText text )
    {
        var kit = CompanionTheme.Kit;
        Keep = Button( KeybindingNames.OfSuffix( KeybindingNames.HyprlandKeep, suffix ), text.KeepAnyway, kit.PrimaryButton, text.KeepAnywayTip );
        Keep.Click += ( _, _ ) => keep( );
        var dismiss = Button( KeybindingNames.OfSuffix( KeybindingNames.HyprlandCancel, suffix ), text.Cancel, kit.SecondaryButton, text.CancelTip );
        dismiss.Click += ( _, _ ) => cancel( );

        var content = new StackPanel { Spacing = CompanionTheme.Unit };
        foreach ( var warning in warnings )
        {
            content.Children.Add( Line( text.HyprlandWarning( warning.Label, warning.Bind.Action ) ) );
        }

        content.Children.Add( new WrapPanel { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit, Children = { Keep, dismiss } } );
        View = new Border
        {
            Name = KeybindingNames.OfSuffix( KeybindingNames.HyprlandWarning, suffix ),
            Background = CompanionTheme.Brushes.Warning.Fill,
            BorderBrush = CompanionTheme.Brushes.Warning.Foreground,
            BorderThickness = new Thickness( 1 ),
            CornerRadius = new CornerRadius( CompanionTheme.Metrics.ControlRadius ),
            Padding = new Thickness( PanelPadding ),
            Child = content
        };

        View.KeyDown += ( _, args ) => Cancelled( args, cancel );
    }

    internal Border View { get; }

    internal Button Keep { get; }

    private static void Cancelled( KeyEventArgs args, Action cancel )
    {
        if ( args.Key != Key.Escape )
        {
            return;
        }

        args.Handled = true;
        cancel( );
    }

    /// <summary>The warning glyph beside a sentence that wraps in the room left of it.</summary>
    private static Grid Line( string sentence )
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

        var words = new TextBlock
        {
            Text = sentence,
            FontSize = CompanionTheme.Type.Body.Size,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };

        Grid.SetColumn( words, 1 );

        return new Grid { ColumnDefinitions = new ColumnDefinitions( "Auto,*" ), ColumnSpacing = CompanionTheme.Unit, Children = { mark, words } };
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
