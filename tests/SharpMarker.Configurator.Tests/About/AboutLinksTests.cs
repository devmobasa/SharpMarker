using System.Text;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.LogicalTree;
using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.AboutWindowTests;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// About's links, as Wayscriber 0.9's About offers them: each opens its page on wayscriber.com, the report also carries the build's
/// details, and the license shows under them.
/// </summary>
public sealed class AboutLinksTests
{
    [AvaloniaTheory]
    [InlineData( AboutNames.Website, "https://wayscriber.com/" )]
    [InlineData( AboutNames.Documentation, "https://wayscriber.com/docs/" )]
    [InlineData( AboutNames.ReleaseNotes, "https://wayscriber.com/docs/release-notes.html" )]
    public async Task EachLinkOpensItsPage( string name, string page )
    {
        var opened = new List<Uri>( );
        var window = Open( Opening( opened, ConfiguratorText.English ) );
        try
        {
            Click( Find<Button>( window, name ) );
            await Settle( );

            Assert.Equal( [new Uri( page )], opened );
            Assert.False( Find<TextBlock>( window, AboutNames.Error )
                .IsVisible );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task TheReportCopiesTheDetailsAndOpensTheReportPageWithTheSameText( )
    {
        var opened = new List<Uri>( );
        var window = Open( Opening( opened, ConfiguratorText.English ) );
        try
        {
            Click( Find<Button>( window, AboutNames.Report ) );
            await Settle( );

            var details = "Wayscriber\nVersion: 0.1.0\nCommit: " + Revision;
            var page = Assert.Single( opened );
            Assert.Equal( "https://wayscriber.com/report", page.GetLeftPart( UriPartial.Path ) );
            Assert.Equal( "#d=" + Convert.ToBase64String( Encoding.UTF8.GetBytes( details ) ), page.Fragment );
            Assert.Equal( details, await window.Clipboard!.TryGetTextAsync( ) );
            Assert.True( Find<Border>( window, AboutNames.Confirmation )
                .IsVisible );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task APageThatDoesNotOpenSaysSoWithoutTheReportDetailsAndAnOpenedPageClearsIt( )
    {
        var opens = false;
        var window = Open( new AboutWindow( Build, _ => Task.CompletedTask, TimeSpan.FromSeconds( 1.5 ), ConfiguratorText.English, null,
            _ => Task.FromResult( opens ) ) );

        try
        {
            var error = Find<TextBlock>( window, AboutNames.Error );
            Click( Find<Button>( window, AboutNames.Report ) );
            await Settle( );

            Assert.True( error.IsVisible );
            Assert.Equal( "Could not open the page: https://wayscriber.com/report", error.Text );

            opens = true;
            Click( Find<Button>( window, AboutNames.Website ) );
            await Settle( );

            Assert.False( error.IsVisible );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void EachRowSaysWhereItGoesAndTheLicenseShowsUnderThem( )
    {
        var window = Open( new AboutWindow( Build, text: ConfiguratorText.English ) );
        try
        {
            Assert.Equal( ["Website", "wayscriber.com"], Texts( window, AboutNames.Website ) );
            Assert.Equal( ["Documentation", "Setup, config, troubleshooting"], Texts( window, AboutNames.Documentation ) );
            Assert.Equal( ["Release notes", "What changed in each version"], Texts( window, AboutNames.ReleaseNotes ) );
            Assert.Equal( ["Report a problem", "Opens wayscriber.com · your app details come along"], Texts( window, AboutNames.Report ) );
            Assert.Equal( "Report a problem", AutomationProperties.GetName( Find<Button>( window, AboutNames.Report ) ) );
            Assert.Equal( "MIT licensed · made for Wayland", Find<TextBlock>( window, AboutNames.License )
                .Text );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void SimplifiedChineseNamesTheLinksAndTheLicense( )
    {
        var window = Open( new AboutWindow( Build, text: ConfiguratorLanguage.Resolve( UiLanguageNames.SimplifiedChinese ) ) );
        try
        {
            Assert.Equal( ["网站", "wayscriber.com"], Texts( window, AboutNames.Website ) );
            Assert.Equal( ["文档", "安装、配置与疑难解答"], Texts( window, AboutNames.Documentation ) );
            Assert.Equal( ["发行说明", "各版本的变化"], Texts( window, AboutNames.ReleaseNotes ) );
            Assert.Equal( ["报告问题", "打开 wayscriber.com · 会附带应用信息"], Texts( window, AboutNames.Report ) );
            Assert.Equal( "MIT 许可 · 为 Wayland 打造", Find<TextBlock>( window, AboutNames.License )
                .Text );
        }
        finally
        {
            window.Close( );
        }
    }

    private static AboutWindow Opening( List<Uri> opened, ConfiguratorText text )
    {
        return new AboutWindow( Build, null, TimeSpan.FromSeconds( 1.5 ), text, null, page =>
        {
            opened.Add( page );

            return Task.FromResult( true );
        } );
    }

    private static string[] Texts( AboutWindow window, string row ) =>
        Find<Button>( window, row )
            .GetLogicalDescendants( )
            .OfType<TextBlock>( )
            .Select( text => text.Text ?? "" )
            .ToArray( );
}
