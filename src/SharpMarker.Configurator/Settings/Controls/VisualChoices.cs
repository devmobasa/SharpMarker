using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>A setting chosen from labelled thumbnails.</summary>
internal sealed class VisualChoices : WrapPanel
{
    private const double PreviewWidth = 144;

    private const double PreviewHeight = 52;

    private const string PreviewSuffix = "_preview";

    private readonly List<(string Token, RadioButton Choice, StylePreviewImage Image)> _choices = [];

    internal VisualChoices( FieldContext context, ChoiceText text, IEnumerable<string> tokens, Func<string, string, StylePreviewImage> preview,
        List<StylePreviewImage> lifetime )
    {
        Name = context.Name;
        ItemSpacing = CompanionTheme.Unit;
        LineSpacing = CompanionTheme.Unit;
        foreach ( var token in tokens )
        {
            var caption = ChoiceCaptions.Caption( context.Key, token, text );
            var name = context.Name + NameParts.Separator + token;
            var image = preview( name + PreviewSuffix, token );
            image.Width = PreviewWidth;
            image.Height = PreviewHeight;
            var choice = Card( name, context.Name, caption, image );
            choice.IsCheckedChanged += ( _, _ ) =>
            {
                if ( choice.IsChecked == true )
                {
                    context.Change( JsonValue.Create( token ) );
                }
            };

            lifetime.Add( image );
            _choices.Add( (token, choice, image) );
            Children.Add( choice );
        }
    }

    internal FieldParts Parts( FieldContext context, ChoiceText text, Func<object> imageContent )
    {
        Show( context.Value );

        return new( new TextBlock( ), this, Show, value => ChoiceCaptions.Caption( context.Key, value?.GetValue<string>( ), text ), Below: this );

        void Show( JsonNode? value )
        {
            var selected = value?.GetValue<string>( );
            var content = imageContent( );
            foreach ( var (token, choice, image) in _choices )
            {
                choice.IsChecked = token == selected;
                image.Show( content );
            }
        }
    }

    internal bool FocusChoice( ) => (_choices.FirstOrDefault( entry => entry.Choice.IsChecked == true ).Choice ?? _choices[0].Choice).Focus( );

    private static RadioButton Card( string name, string group, string caption, StylePreviewImage image )
    {
        var choice = new RadioButton
        {
            Name = name,
            GroupName = group,
            Padding = new Thickness( CompanionTheme.Unit ),
            Theme = SettingsTheme.PreviewChoice
        };
        var label = new TextBlock { Text = caption, HorizontalAlignment = HorizontalAlignment.Center };
        label.Bind( TextBlock.ForegroundProperty, choice.GetObservable( TemplatedControl.ForegroundProperty ) );
        choice.Content = new StackPanel { Spacing = CompanionTheme.Unit, Children = { image, label } };
        AutomationProperties.SetName( choice, caption );

        return choice;
    }
}
