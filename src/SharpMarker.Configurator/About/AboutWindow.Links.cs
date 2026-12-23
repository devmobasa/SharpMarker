using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Foundation;

namespace SharpMarker.Configurator;

/// <summary>
/// About's links, as Wayscriber 0.9's About offers them: the website, the documentation, the release notes and a problem report that
/// carries this build's details, each a page on wayscriber.com, and the license under them. The window itself still sends nothing.
/// </summary>
public sealed partial class AboutWindow
{
    private Border Links( )
    {
        var rows = new StackPanel( );
        rows.Children.Add( PageRow( AboutNames.Website, _text.About.Website, AboutLinks.Host, AboutLinks.Website ) );
        rows.Children.Add( Divider( ) );
        rows.Children.Add( PageRow( AboutNames.Documentation, _text.About.Documentation, _text.About.DocumentationDetail, AboutLinks.Documentation ) );
        rows.Children.Add( Divider( ) );
        rows.Children.Add( PageRow( AboutNames.ReleaseNotes, _text.About.ReleaseNotes, _text.About.ReleaseNotesDetail, AboutLinks.ReleaseNotes ) );
        rows.Children.Add( Divider( ) );
        rows.Children.Add( ReportRow( ) );

        return Surface( rows );
    }

    private Button PageRow( string name, string title, string detail, string page )
    {
        var row = LinkRow( name, title, detail );
        row.Click += async ( _, _ ) => await OpenLinkAsync( new Uri( page ) );

        return row;
    }

    private Button ReportRow( )
    {
        var row = LinkRow( AboutNames.Report, _text.About.ReportProblem, _text.About.ReportProblemDetail );
        row.Click += async ( _, _ ) => await ReportAsync( );

        return row;
    }

    /// <summary>A whole row that opens its page: the title over a line that says what is there, and an arrow at the end.</summary>
    private static Button LinkRow( string name, string title, string detail )
    {
        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add( new TextBlock
        {
            Text = title,
            FontSize = CompanionTheme.Type.Body.Size,
            FontWeight = CompanionTheme.Type.BodyStrong.Weight,
            Foreground = CompanionTheme.Brushes.Text,
            TextWrapping = TextWrapping.Wrap
        } );

        text.Children.Add( new TextBlock
        {
            Text = detail,
            FontSize = CompanionTheme.Type.Caption.Size,
            Foreground = CompanionTheme.Brushes.TextMuted,
            TextWrapping = TextWrapping.Wrap
        } );

        var row = new Button
        {
            Name = name,
            Theme = CompanionTheme.Kit.GhostButton,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness( CompanionTheme.Unit / 2 ),
            Padding = new Thickness( 1.5 * CompanionTheme.Unit, CompanionTheme.Unit )
        };

        var arrow = Glyph( row, AboutIcons.Open( ) );
        arrow.VerticalAlignment = VerticalAlignment.Center;
        arrow.Margin = new Thickness( CompanionTheme.Unit, 0, 0, 0 );
        Grid.SetColumn( arrow, 1 );

        row.Content = new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ), Children = { text, arrow } };
        AutomationProperties.SetName( row, title );
        AutomationProperties.SetHelpText( row, detail );

        return row;
    }

    private TextBlock License( )
    {
        return new TextBlock
        {
            Name = AboutNames.License,
            Text = _text.About.License,
            FontSize = CompanionTheme.Type.Caption.Size,
            Foreground = CompanionTheme.Brushes.TextMuted,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
    }

    /// <summary>
    /// Copies this build's details and opens the report page with the same text in its fragment: the page fills them into the report
    /// form, and the clipboard keeps them for a page that does not.
    /// </summary>
    internal async Task<bool> ReportAsync( )
    {
        var details = _text.About.Details( _build );
        await CopyAsync( details, null );

        return await OpenLinkAsync( AboutLinks.ReportWith( details ) );
    }

    internal Task<bool> OpenLinkAsync( Uri page ) => OpenPageAsync( page, _text.About.LinkFailure );

    /// <summary>
    /// Opens a page in the browser. A failure names the page without its fragment, which may carry the report's details; a page that
    /// opens clears an earlier page failure under the cards and leaves a copy failure visible.
    /// </summary>
    private async Task<bool> OpenPageAsync( Uri page, Func<string, string> failure )
    {
        try
        {
            if ( await OpenAsync( page ) )
            {
                if ( _failure == FailureKind.Page )
                {
                    _error.IsVisible = false;
                    _failure = null;
                }

                return true;
            }

            ShowFailure( failure( page.GetLeftPart( UriPartial.Query ) ), FailureKind.Page );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            ShowFailure( failure( error.Message ), FailureKind.Page );
        }

        return false;
    }

    private Task<bool> OpenAsync( Uri page ) => _openPage is not null ? _openPage( page ) : Launcher.LaunchUriAsync( page );
}
