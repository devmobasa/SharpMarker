using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

/// <summary>Chooses the layout from thumbnails of its toolbar commands.</summary>
internal sealed class ToolbarLayoutPicker : WrapPanel
{
    private const double PreviewWidth = 144;

    private const double PreviewHeight = 52;

    private const string PreviewSuffix = "_preview";

    private readonly List<(ToolbarLayout Layout, RadioButton Card, StylePreviewImage Image)> _cards = [];

    internal static FieldParts Create( FieldContext context, ConfiguratorText text, Func<AppConfig> draft, Func<StylePreviewRenderer> renderer,
        List<StylePreviewImage> previews )
    {
        var picker = new ToolbarLayoutPicker( context, text, draft, renderer, previews );

        return new( new TextBlock( ), picker, _ => picker.Show( draft( ) ),
            value => ChoiceCaptions.Caption( context.Key, value?.GetValue<string>( ), text.Choices ), Below: picker );
    }

    private ToolbarLayoutPicker( FieldContext context, ConfiguratorText text, Func<AppConfig> draft, Func<StylePreviewRenderer> renderer,
        List<StylePreviewImage> previews )
    {
        Name = context.Name;
        ItemSpacing = CompanionTheme.Unit;
        LineSpacing = CompanionTheme.Unit;
        foreach ( var layout in ToolbarConfig.GridLayouts )
        {
            var token = layout.ToString( );
            var caption = ChoiceCaptions.Caption( context.Key, token, text.Choices );
            var name = context.Name + NameParts.Separator + token;
            var image = new StylePreviewImage( name + PreviewSuffix, ( width, height, scale ) =>
                renderer( ).RenderToolbarLayout( draft( ), layout, width, height, scale ), _ => { } )
            { Width = PreviewWidth, Height = PreviewHeight };

            var card = Card( name, context.Name, caption, image );
            card.Click += ( _, _ ) => context.Change( JsonValue.Create( token ) );

            previews.Add( image );
            _cards.Add( (layout, card, image) );
            Children.Add( card );
        }

        Show( draft( ) );
    }

    internal void Show( AppConfig config )
    {
        foreach ( var (layout, card, image) in _cards )
        {
            card.IsChecked = config.Toolbar.Layout == layout;
            image.Show( (config.Toolbar, config.Ui) );
        }
    }

    internal bool FocusChoice( ) => _cards.First( entry => entry.Card.IsChecked == true ).Card.Focus( );

    private static RadioButton Card( string name, string group, string caption, StylePreviewImage image )
    {
        var card = new RadioButton
        {
            Name = name,
            GroupName = group,
            Padding = new Thickness( CompanionTheme.Unit ),
            Theme = SettingsTheme.PreviewChoice
        };
        var label = new TextBlock { Text = caption, HorizontalAlignment = HorizontalAlignment.Center };
        label.Bind( TextBlock.ForegroundProperty, card.GetObservable( TemplatedControl.ForegroundProperty ) );
        card.Content = new StackPanel { Spacing = CompanionTheme.Unit, Children = { image, label } };
        AutomationProperties.SetName( card, caption );

        return card;
    }
}
