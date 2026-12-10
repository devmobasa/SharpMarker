using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Services.Previews;
using Tessera;

namespace SharpMarker.Configurator;

/// <summary>Two real-painter previews and a window-local background choice above Drawing's settings.</summary>
internal sealed class StylePreviewCard : IDisposable
{
    private const double HalfHeight = 176;

    private readonly ConfiguratorText _text;

    private readonly Func<AppConfig> _draft;

    private readonly Func<StylePreviewRenderer> _renderer;

    private readonly TextBlock _help;

    private readonly StylePreviewImage _light;

    private readonly StylePreviewImage _dark;

    private readonly Border _lightHalf;

    private readonly Border _darkHalf;

    private readonly Dictionary<StylePreviewBackground, ToggleButton> _segments = [];

    private readonly Action<StylePreviewBackground> _choose;

    private readonly Dictionary<StylePreviewBoard, string> _failures = [];

    internal StylePreviewCard( ConfiguratorText text, Func<AppConfig> draft, Func<StylePreviewRenderer> renderer,
        StylePreviewBackground background, Action<StylePreviewBackground> choose )
    {
        _text = text;
        _draft = draft;
        _renderer = renderer;
        _choose = choose;
        _help = SettingsLayout.Note( text.Previews.Help );
        _help.Name = StylePreviewNames.Help;
        AutomationProperties.SetLiveSetting( _help, AutomationLiveSetting.Polite );
        _lightHalf = Half( StylePreviewBoard.Whiteboard, out _light );
        _darkHalf = Half( StylePreviewBoard.Blackboard, out _dark );
        var halves = new StylePreviewHalves( _lightHalf, _darkHalf );
        var header = new AdaptiveRow( SettingsLayout.CardTitle( text.Previews.Title ), Segments( ) );
        var content = new StackPanel { Spacing = CompanionTheme.Unit, Children = { header, _help, halves } };
        View = SettingsLayout.Card( content );
        View.Name = StylePreviewNames.Card;
        View.Padding = new Thickness( 2 * CompanionTheme.Unit );
        View.Focusable = true;
        Select( background );
    }

    internal Border View { get; }

    internal void Refresh( )
    {
        var key = StylePreviewRenderer.DrawingPreviewKey( _draft( ) );
        _light.Show( key );
        _dark.Show( key );
    }

    private WrapPanel Segments( )
    {
        var strip = new WrapPanel { ItemSpacing = 2, LineSpacing = 2 };
        AddSegment( strip, StylePreviewBackground.Both, _text.Previews.Both );
        AddSegment( strip, StylePreviewBackground.Whiteboard, _text.Previews.Whiteboard );
        AddSegment( strip, StylePreviewBackground.Blackboard, _text.Previews.Blackboard );

        return strip;
    }

    private void AddSegment( WrapPanel strip, StylePreviewBackground choice, string label )
    {
        var button = new ToggleButton { Name = StylePreviewNames.Segment( choice ), Theme = CompanionTheme.Kit.Segment, Content = label };
        AutomationProperties.SetName( button, label );
        button.Click += ( _, _ ) =>
        {
            Select( choice );
            _choose( choice );
        };
        _segments.Add( choice, button );
        strip.Children.Add( button );
    }

    private void Select( StylePreviewBackground choice )
    {
        foreach ( var (background, button) in _segments )
        {
            button.IsChecked = background == choice;
        }

        _lightHalf.IsVisible = choice != StylePreviewBackground.Blackboard;
        _darkHalf.IsVisible = choice != StylePreviewBackground.Whiteboard;
        Refresh( );
    }

    private Border Half( StylePreviewBoard board, out StylePreviewImage image )
    {
        var label = board == StylePreviewBoard.Whiteboard ? _text.Presets.HardToSeeOnWhiteboard : _text.Presets.HardToSeeOnBlackboard;
        var warning = Chip( "● " + label );
        warning.Name = StylePreviewNames.Warning( board );
        warning.Background = CompanionTheme.Brushes.Warning.Fill;
        (( TextBlock ) warning.Child!).Foreground = PaletteChipWarning.DotFill;
        warning.IsVisible = false;
        var sample = new StylePreviewImage( StylePreviewNames.Image( board ), ( width, height, scale ) =>
        {
            var result = _renderer( ).Render( _draft( ), board, width, height, scale, _text.Previews );
            warning.IsVisible = result.HardToSee;
            AutomationProperties.SetName( ImageFor( board ), result.Description );

            return result.Pixels;
        }, reason => ShowFailure( board, reason ) )
        { Height = HalfHeight };

        image = sample;
        var chips = new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness( CompanionTheme.Unit ),
            ItemSpacing = CompanionTheme.Unit,
            Children = { Chip( _text.Previews.Board( board ) ), warning }
        };

        var content = new Grid { Children = { sample, chips } };

        return new Border { CornerRadius = new CornerRadius( CompanionTheme.Metrics.CardRadius ), ClipToBounds = true, Child = content };
    }

    private Control ImageFor( StylePreviewBoard board ) => board == StylePreviewBoard.Whiteboard ? _light : _dark;

    private static Border Chip( string text ) => new( )
    {
        CornerRadius = new CornerRadius( CompanionTheme.Metrics.CardRadius ),
        Padding = new Thickness( CompanionTheme.Unit, CompanionTheme.Unit / 2 ),
        Background = CompanionTheme.Brushes.Sunken,
        Child = new TextBlock { Text = text, FontSize = CompanionTheme.Type.Caption.Size, Foreground = CompanionTheme.Brushes.Text }
    };

    private void ShowFailure( StylePreviewBoard board, string? reason )
    {
        if ( reason is null )
        {
            _failures.Remove( board );
        }
        else
        {
            _failures[board] = reason;
        }

        _help.Text = _failures.Count == 0 ? _text.Previews.Help : _text.Previews.Failure( _failures.Values.First( ) );
    }

    public void Dispose( )
    {
        _light.Dispose( );
        _dark.Dispose( );
    }
}
