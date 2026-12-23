using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SharpMarker.Foundation;
using SharpMarker.Services.Diagnostics;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

internal sealed partial class DiagnosticsPage
{
    private static readonly TimeSpan CopiedTime = TimeSpan.FromSeconds( 1.5 );

    private static readonly Geometry WarningGeometry = Geometry.Parse( "M 8 2.5 L 8 9.5 M 8 13 L 8 13.25" );

    private static readonly Geometry MissingGeometry = Geometry.Parse( "M 4 4 L 12 12 M 12 4 L 4 12" );

    private static readonly Geometry InfoGeometry = Geometry.Parse( "M 8 7 L 8 12.5 M 8 3.75 L 8 4" );

    private const double GlyphSize = 16;

    private const double CopySize = 3 * CompanionTheme.Unit;

    private readonly Dictionary<Button, (object? Caption, IDisposable Reset)> _copyResets = [];

    private StackPanel Section( DoctorSection section )
    {
        var rows = new StackPanel( );
        for ( var index = 0; index < section.Rows.Length; index++ )
        {
            rows.Children.Add( Row( section.Id, index, section.Rows[index] ) );
        }

        SettingsLayout.Separate( rows );

        var title = SectionTitle( section );

        return new StackPanel { Spacing = 2 * CompanionTheme.Unit, Children = { title, SettingsLayout.Card( rows ) } };
    }

    private Border Row( DoctorSectionId section, int index, DoctorRow row )
    {
        // The label takes two fifths of a row and the value the rest, so long protocol names and paths wrap rather than clip.
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions( "Auto,2*,3*,Auto,Auto" ), ColumnSpacing = 1.5 * CompanionTheme.Unit };
        var glyph = Glyph( row.Status );
        AutomationProperties.SetName( glyph, _text.Report.Statuses[row.Status] );
        grid.Children.Add( glyph );

        var label = new TextBlock
        {
            Text = row.Label,
            FontSize = CompanionTheme.Type.Body.Size,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn( label, 1 );
        grid.Children.Add( label );

        var value = Value( section, index, row, out var selectable );
        Grid.SetColumn( value, 2 );
        grid.Children.Add( value );

        var copy = CopyButton( section, index, row.Label, selectable );
        Grid.SetColumn( copy, 3 );
        grid.Children.Add( copy );

        AddFix( grid, section, index, row.Fix );
        var border = new Border
        {
            Name = DiagnosticsNames.RowTarget( section, index ),
            Padding = new Thickness( 2 * CompanionTheme.Unit, 1.25 * CompanionTheme.Unit, CompanionTheme.Unit, 1.25 * CompanionTheme.Unit ),
            BorderBrush = CompanionTheme.Brushes.BorderMuted,
            Child = grid
        };
        _rows[(section, index)] = (border, selectable);

        return border;
    }

    /// <summary>The value, selectable, with its explanation in muted text below.</summary>
    private static StackPanel Value( DoctorSectionId section, int index, DoctorRow row, out SelectableTextBlock selectable )
    {
        selectable = new SelectableTextBlock
        {
            Name = DiagnosticsNames.RowValue( section, index ),
            Text = row.Value,
            FontSize = CompanionTheme.Type.Body.Size,
            TextWrapping = TextWrapping.Wrap
        };

        var value = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { selectable } };

        if ( !string.IsNullOrEmpty( row.Detail ) )
        {
            value.Children.Add( new TextBlock
            {
                Text = row.Detail,
                FontSize = CompanionTheme.Type.Description.Size,
                Foreground = CompanionTheme.Brushes.TextMuted,
                TextWrapping = TextWrapping.Wrap
            } );
        }

        return value;
    }

    /// <summary>A check for fine, an exclamation mark worth a look, a cross for something missing that Wayscriber needs, an i for facts.</summary>
    private static Path Glyph( DoctorStatus status )
    {
        var (geometry, brush) = status switch
        {
            DoctorStatus.Ok => (AboutIcons.CheckGeometry, CompanionTheme.Brushes.Success.Foreground),
            DoctorStatus.Warning => (WarningGeometry, CompanionTheme.Brushes.Warning.Foreground),
            DoctorStatus.Missing => (MissingGeometry, CompanionTheme.Brushes.Danger.Foreground),
            _ => (InfoGeometry, CompanionTheme.Brushes.TextFaint)
        };

        return new Path
        {
            Data = geometry,
            Stroke = brush,
            Width = GlyphSize,
            Height = GlyphSize,
            StrokeThickness = 1.75,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Stretch = Stretch.None,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private Button CopyButton( DoctorSectionId section, int index, string rowLabel, SelectableTextBlock value )
    {
        var label = _text.CopyValue( rowLabel );
        var button = new Button
        {
            Name = DiagnosticsNames.RowCopy( section, index ),
            Theme = CompanionTheme.Kit.GhostButton,
            Width = CopySize,
            Height = CopySize,
            VerticalAlignment = VerticalAlignment.Center
        };

        button.Content = CopyGlyph( button );
        AutomationProperties.SetName( button, label );
        ToolTip.SetTip( button, label );
        button.Click += async ( _, _ ) => await CopyAsync( value.Text ?? "", button );

        return button;
    }

    private static Path CopyGlyph( Button button )
    {
        var glyph = AboutIcons.Copy( );
        glyph.Bind( Shape.StrokeProperty, button.GetObservable( TemplatedControl.ForegroundProperty ) );

        return glyph;
    }

    /// <summary>Copies exactly <paramref name="text"/>; the button shows a check for a moment, and a failure stays in the status line.</summary>
    private async Task CopyAsync( string text, Button source )
    {
        try
        {
            await _write( TopLevel.GetTopLevel( View ), text );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            _failure = _about.CopyFailure( error.Message );
            ShowStatus( );

            return;
        }

        var caption = source.Content;
        if ( _copyResets.Remove( source, out var previous ) )
        {
            previous.Reset.Dispose( );
            caption = previous.Caption;
        }

        source.Content = Copied( source );
        var reset = DispatcherTimer.RunOnce( ( ) =>
        {
            _copyResets.Remove( source );
            source.Content = caption;
        }, CopiedTime );

        _copyResets[source] = (caption, reset);
    }

    /// <summary>Copy debug info says Copied in words; a row's copy button shows a check.</summary>
    private object Copied( Button source )
    {
        if ( source == _copyAll )
        {
            return _about.Copied;
        }

        var check = AboutIcons.Check( );
        check.Stroke = CompanionTheme.Brushes.Success.Foreground;

        return check;
    }

    private async Task WriteClipboardAsync( TopLevel? window, string text )
    {
        var clipboard = window?.Clipboard;
        if ( clipboard is null )
        {
            throw new InvalidOperationException( _about.ClipboardUnavailable );
        }

        await clipboard.SetTextAsync( text );
    }
}
