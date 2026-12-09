using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Services.Portals;

namespace SharpMarker.Configurator;

public sealed partial class EditorWindow
{
    private const string ThemeCardSuffix = "_card_";

    private const double ThemeCardWidth = 160;

    private const double ThemePreviewHeight = 56;

    private readonly List<StylePreviewImage> _appearancePreviews = [];

    private DesktopAppearance _desktopAppearance = new( );

    internal void ApplyDesktopAppearance( DesktopAppearance appearance )
    {
        _desktopAppearance = appearance;
        foreach ( var image in _appearancePreviews.Where( image => image.Tag is UiTheme ) )
        {
            image.Show( (_session.Document.Config.Ui, appearance) );
        }
    }

    private UiConfig PreviewAppearance( UiTheme theme ) => _session.Document.Config.Ui with
    {
        Theme = theme,
        DesktopLight = _desktopAppearance.Light,
        DesktopAccent = _desktopAppearance.Accent
    };

    private FieldParts ThemeField( FieldContext context )
    {
        var cards = new WrapPanel { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit };
        var buttons = new Dictionary<UiTheme, Button>( );
        foreach ( var theme in new[] { UiTheme.Dark, UiTheme.Light, UiTheme.Auto } )
        {
            var chosen = theme;
            var image = new StylePreviewImage( context.Name + ThemeCardSuffix + theme,
                ( width, height, scale ) => PreviewRenderer.RenderChrome( PreviewAppearance( chosen ), width, height, scale ),
                _ => { } )
            { Width = ThemeCardWidth, Height = ThemePreviewHeight, Tag = chosen };
            image.Show( _session.Document.Config.Ui );
            _appearancePreviews.Add( image );
            var contents = new StackPanel { Spacing = CompanionTheme.Unit, Children = { image, new TextBlock { Text = ThemeCaption( theme ) } } };
            var button = new Button { Content = contents, Theme = CompanionTheme.Kit.SecondaryButton, Name = context.Name + ThemeCardSuffix + theme };
            button.Padding = new Thickness( CompanionTheme.Unit );
            button.Click += ( _, _ ) => context.Change( JsonValue.Create( ThemeToken( chosen ) ) );
            buttons.Add( theme, button );
            cards.Children.Add( button );
        }

        void Show( JsonNode? value )
        {
            var selected = _session.Document.Config.Ui.Theme;
            foreach ( var (theme, button) in buttons )
            {
                var contents = ( StackPanel ) button.Content!;
                (( TextBlock ) contents.Children[1]).Text = ThemeCaption( theme ) + (theme == selected ? " · " + _text.Interface.InUse : "");
                (( StylePreviewImage ) contents.Children[0]).Show( _session.Document.Config.Ui );
            }
        }

        Show( context.Value );

        return new( new TextBlock { Name = context.Name }, buttons[UiTheme.Auto], Show, Below: cards );
    }

    private string ThemeCaption( UiTheme theme ) => theme switch
    {
        UiTheme.Dark => _text.Interface.Dark,
        UiTheme.Light => _text.Interface.Light,
        _ => _text.Interface.Auto
    };

    private static string ThemeToken( UiTheme theme ) => theme
        .ToString( )
        .ToLowerInvariant( );

    /// <summary>The value an accent choice writes: the default, the desktop's, or a colour to edit, starting from the default one.</summary>
    private static string AccentValue( int choice ) => choice switch
    {
        AccentChoices.Default => UiAccentNames.Default,
        AccentChoices.Desktop => UiAccentNames.Desktop,
        _ => UiAccentNames.DefaultColor
    };

    private static int AccentChoice( string? value ) => value switch
    {
        UiAccentNames.Default => AccentChoices.Default,
        UiAccentNames.Desktop => AccentChoices.Desktop,
        _ => AccentChoices.Custom
    };

    private FieldParts AccentField( FieldContext context )
    {
        var mode = new ComboBox { ItemsSource = new[] { _text.Interface.DefaultAccent, _text.Interface.DesktopAccent, _text.Interface.CustomAccent } };
        var field = new ColorField( _text.Controls, context.Name, context.Label, false, value => context.Change( JsonValue.Create( value ) ), compact: true );
        var showing = false;
        mode.SelectionChanged += ( _, _ ) =>
        {
            if ( !showing )
            {
                context.Change( JsonValue.Create( AccentValue( mode.SelectedIndex ) ) );
            }
        };

        void Show( JsonNode? node )
        {
            var value = node?.GetValue<string>( );
            showing = true;
            mode.SelectedIndex = AccentChoice( value );
            field.IsVisible = mode.SelectedIndex == AccentChoices.Custom;
            field.Show( field.IsVisible ? value : UiAccentNames.DefaultColor );
            showing = false;
            foreach ( var image in _appearancePreviews.Where( image => image.Tag is UiTheme ) )
            {
                image.Show( _session.Document.Config.Ui );
            }
        }

        Show( context.Value );
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = CompanionTheme.Unit, Children = { mode, field } };

        return new( row, mode, Show );
    }
}

file static class AccentChoices
{
    internal const int Default = 0;

    internal const int Desktop = 1;

    internal const int Custom = 2;
}
