using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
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
            var contents = new StackPanel { Spacing = CompanionTheme.Unit, Children = { image, new TextBlock( ) } };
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
                ThemeCard.ShowCaption( button, ( TextBlock ) contents.Children[1], theme, theme == selected, _text.Interface );
                (( StylePreviewImage ) contents.Children[0]).Show( _session.Document.Config.Ui );
            }
        }

        Show( context.Value );

        return new( new TextBlock { Name = context.Name }, buttons[UiTheme.Auto], Show, Below: cards );
    }

    private static string ThemeToken( UiTheme theme ) => theme
        .ToString( )
        .ToLowerInvariant( );

    private void ShowThemePreviews( )
    {
        foreach ( var image in _appearancePreviews.Where( image => image.Tag is UiTheme ) )
        {
            image.Show( _session.Document.Config.Ui );
        }
    }
}
