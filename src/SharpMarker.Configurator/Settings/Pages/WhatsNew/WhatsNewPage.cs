using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using SharpMarker.Config;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

internal sealed class WhatsNewPage : ISettingsPage
{
    internal const string DismissName = "whatsNewDismiss";

    private const string TryPrefix = "whatsNewTry";

    private const double IconStroke = 1.5;

    private const int PageHeadingLevel = 1;

    internal WhatsNewPage( ConfiguratorText language, BuildInfo build, Action<ConfiguratorFieldTarget> reveal, Action dismiss )
    {
        var text = language.WhatsNew;
        var close = Button( DismissName, text.Dismiss, dismiss );
        var page = SettingsLayout.Page( language.Settings.Title( ConfiguratorSections.WhatsNew ), text.Version( build.Version ), close );
        var rows = new StackPanel( );
        foreach ( var (id, target) in WhatsNewText.Entries )
        {
            var words = text.For( id );
            var button = Button( TryButtonName( id ), text.TryIt, ( ) => reveal( target ) );
            SettingsLayout.Labelled( button, text.TryFeature( words.Title ) );
            rows.Children.Add( Row( words, target, button ) );
        }

        SettingsLayout.Separate( rows );
        page.Children.Add( SettingsLayout.Card( rows ) );
        View = page;
    }

    public Control View { get; }

    internal static string TryButtonName( WhatsNewEntryId id ) => $"{TryPrefix}{id}";

    internal static void PrepareStartupHeading( string? releaseSection, object? content, ConfiguratorText text )
    {
        if ( releaseSection != ConfiguratorSections.WhatsNew || Heading( content ) is not { } heading )
        {
            return;
        }

        var version = text.WhatsNew.Version( BuildInfo.Parse( CompanionLaunch.OwnBuild ).Version );
        AutomationProperties.SetHelpText( heading, version );
        AutomationProperties.SetHeadingLevel( heading, PageHeadingLevel );
        heading.Focusable = true;
        heading.IsTabStop = false;
    }

    internal static bool TryFocusStartupHeading( string section, object? content ) =>
        section == ConfiguratorSections.WhatsNew && Heading( content ) is { Focusable: true } heading && heading.Focus( );

    private static TextBlock? Heading( object? content ) => (content as Control)
        ?.GetVisualDescendants( )
        .OfType<TextBlock>( )
        .FirstOrDefault( control => control.Name == EditorNames.PageTitle );

    private static Border Row( (string Title, string Description) words, ConfiguratorFieldTarget target, Button button )
    {
        var kit = CompanionTheme.Kit;
        var labels = SettingsLayout.Labels( words.Title, words.Description );
        var icon = new Path
        {
            Data = SectionIcons.For( target.Section ),
            Stroke = kit.Brushes.Text,
            StrokeThickness = IconStroke,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Width = kit.Metrics.IconSize,
            Height = kit.Metrics.IconSize,
            VerticalAlignment = VerticalAlignment.Center
        };
        var info = new Grid { ColumnDefinitions = new ColumnDefinitions( "Auto,*" ), ColumnSpacing = 2 * CompanionTheme.Unit };
        Grid.SetColumn( labels, 1 );
        info.Children.Add( icon );
        info.Children.Add( labels );

        return kit.Row( info, button );
    }

    private static Button Button( string name, string text, Action run )
    {
        var button = new Button { Name = name, Content = text, Theme = CompanionTheme.Kit.SecondaryButton };
        button.Click += ( _, _ ) => run( );

        return button;
    }
}
