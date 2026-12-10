using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator.Tests;

public sealed class CliPathCardTests
{
    [AvaloniaTheory]
    [InlineData( false, "Move Wayscriber to Applications", "settings-diagnostics-mac-install" )]
    [InlineData( true, "移到“应用程序”", "settings-diagnostics-mac-install-zh" )]
    public async Task MacCardExplainsWhereToMoveAnExtractedApp( bool chinese, string message, string render )
    {
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;
        var card = new CliPathCard( text.Diagnostics.CliPath, static ( ) => null, ( ) => new( CliPathOutcome.NeedsApplications ), mac: true );

        await card.RefreshAsync( add: true );

        Assert.Contains( card.View.GetVisualDescendants( ).OfType<TextBlock>( ),
            block => block.Text?.Contains( message, StringComparison.Ordinal ) == true );

        await CaptureCard( card, render );
    }

    [AvaloniaTheory]
    [InlineData( false, "Settings PATH", "append", "settings-diagnostics-mac-path" )]
    [InlineData( true, "设置应用的 PATH", "末尾", "settings-diagnostics-mac-path-zh" )]
    public async Task MacCardIdentifiesTheInspectedPathAndAsksTheUserToAppendTheLinkFolder(
        bool chinese, string scope, string append, string render )
    {
        const string path = "/Users/demo/.local/share/wayscriber/bin/wayscriber";
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;
        var card = new CliPathCard( text.Diagnostics.CliPath, ( ) => new( path, "1.2.3" ),
            ( ) => new( CliPathOutcome.NeedsShellPath, path ), mac: true );

        await card.RefreshAsync( add: true );

        var blocks = card.View.GetVisualDescendants( ).OfType<TextBlock>( ).ToArray( );
        Assert.Contains( blocks, block => block.Text?.Contains( scope, StringComparison.Ordinal ) == true );
        Assert.Contains( blocks, block => block.Text?.Contains( append, StringComparison.OrdinalIgnoreCase ) == true );
        var reading = Assert.Single( card.View.GetVisualDescendants( ).OfType<SelectableTextBlock>( ) );
        Assert.Contains( "1.2.3", reading.Text, StringComparison.Ordinal );

        await CaptureCard( card, render );
    }

    [AvaloniaTheory]
    [InlineData( false, "install guide", "remove a stale link", "settings-diagnostics-mac-occupied" )]
    [InlineData( true, "安装文档", "移除失效的链接", "settings-diagnostics-mac-occupied-zh" )]
    public async Task MacCardPointsToLinkRemovalWhenTheDestinationIsOccupied( bool chinese, string guide, string removal, string render )
    {
        const string path = "/Users/demo/bin/wayscriber";
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;
        var card = new CliPathCard( text.Diagnostics.CliPath, ( ) => new( path, "1.2.3" ),
            ( ) => new( CliPathOutcome.DestinationOccupied, path ), mac: true );

        await card.RefreshAsync( add: true );

        var status = Assert.Single( card.View.GetVisualDescendants( ).OfType<TextBlock>( ),
            block => block.Text?.Contains( "readlink", StringComparison.Ordinal ) == true );
        Assert.Contains( path, status.Text, StringComparison.Ordinal );
        Assert.Contains( guide, status.Text, StringComparison.Ordinal );
        Assert.Contains( removal, status.Text, StringComparison.Ordinal );

        await CaptureCard( card, render );
    }

    [AvaloniaTheory]
    [InlineData( false, "registered Windows PATH", "settings-diagnostics-windows-path" )]
    [InlineData( true, "Windows 中已注册的 PATH", "settings-diagnostics-windows-path-zh" )]
    public async Task WindowsCardNamesTheRegisteredPathAndShowsThePowerShellCheck( bool chinese, string scope, string render )
    {
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;
        var card = new CliPathCard( text.Diagnostics.CliPath, static ( ) => null );

        await card.RefreshAsync( add: false );

        Assert.Contains( card.View.GetVisualDescendants( ).OfType<TextBlock>( ),
            block => block.Text?.Contains( "Get-Command wayscriber", StringComparison.Ordinal ) == true );
        var reading = Assert.Single( card.View.GetVisualDescendants( ).OfType<SelectableTextBlock>( ) );
        Assert.Contains( scope, reading.Text, StringComparison.Ordinal );

        await CaptureCard( card, render );
    }

    [AvaloniaFact]
    public async Task OnlyOneAddRunsAtATime( )
    {
        using var release = new ManualResetEventSlim( );
        var installs = 0;
        var card = new CliPathCard( ConfiguratorText.English.Diagnostics.CliPath, static ( ) => null, Install );

        CliPathResult Install( )
        {
            release.Wait( TestContext.Current.CancellationToken );
            Interlocked.Increment( ref installs );

            return new( CliPathOutcome.AddedOnWindows, "/bin/wayscriber" );
        }

        var first = card.RefreshAsync( add: true );
        var second = card.RefreshAsync( add: true );

        try
        {
            Assert.True( second.IsCompleted );
        }
        finally
        {
            release.Set( );
            await Task.WhenAll( first, second );
        }

        Assert.Equal( 1, installs );
        Assert.Contains( card.View.GetVisualDescendants( ).OfType<TextBlock>( ),
            block => block.Text?.Contains( "Sign out of Windows and back in", StringComparison.Ordinal ) == true );
    }

    [AvaloniaFact]
    public async Task TheCardShowsTheFirstBinaryAndReportsAConflictInChinese( )
    {
        const string path = "/old/wayscriber";
        var installs = 0;
        var card = new CliPathCard( ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ).Diagnostics.CliPath,
            ( ) => new( path, "0.9.0" ), Install );

        CliPathResult Install( )
        {
            installs++;

            return new( CliPathOutcome.Collision, path );
        }

        await card.RefreshAsync( add: true );

        Assert.Equal( 1, installs );
        var reading = Assert.Single( card.View.GetVisualDescendants( ).OfType<SelectableTextBlock>( ) );
        Assert.Contains( path, reading.Text, StringComparison.Ordinal );
        Assert.Contains( "0.9.0", reading.Text, StringComparison.Ordinal );
        Assert.Contains( card.View.GetVisualDescendants( ).OfType<TextBlock>( ),
            block => block.Text?.Contains( "已保留", StringComparison.Ordinal ) == true );
    }

    private static async Task CaptureCard( CliPathCard card, string name )
    {
        var window = new Window { Width = 660, Height = 240, Content = card.View };
        window.Show( );
        try
        {
            await ScreenshotScales.CaptureAll( window, name );
        }
        finally
        {
            window.Close( );
        }
    }
}
