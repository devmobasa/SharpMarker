using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator.Tests;

/// <summary>At the default window size the whole sidebar shows without scrolling: header, search, every section and heading, and About.</summary>
public sealed class SidebarFitTests
{
    private const double MinimumHitHeight = 28;

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task TheSidebarsScrollExtentFitsItsViewportAtTheDefaultSizeWithEveryStatus( bool chinese )
    {
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;
        await SettingsWindowTests.WithText( text, async ( window, document, _ ) =>
        {
            window.DiagnosticsSource = _ => Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) );
            document.Update( config => config with
            {
                Daemon = config.Daemon with { Enabled = false },
                Keybindings = config.Keybindings
                    .SetItem( new( CommandIds.ToolPen ), ["Ctrl+Alt+Shift+K"] )
                    .SetItem( new( "tool.eraser" ), ["Ctrl+Alt+Shift+K"] )
            } );

            window.Rebuild( );
            window.RefreshSidebarStatus( );
            await AboutWindowTests.Settle( );
            foreach ( var section in new[] { "background", "keybindings", "diagnostics" } )
            {
                AssertStatusFits( window, section );
            }

            Assert.Equal( (960, 872), (window.Bounds.Width, window.Bounds.Height) );
            var scroll = EditorTests
                .Sections( window )
                .GetVisualDescendants( )
                .OfType<ScrollViewer>( )
                .First( );

            Assert.True( scroll.Extent.Height <= scroll.Viewport.Height + 0.5, scroll.Extent.Height + " does not fit " + scroll.Viewport.Height );
            Assert.Equal( 0, scroll.Offset.Y );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EverySectionHeadingSearchAndAboutIsVisibleInsideTheWindow( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var items = EditorTests
                .Sections( window )
                .GetVisualDescendants( )
                .OfType<ListBoxItem>( )
                .ToArray( );

            Assert.Equal( 21, items.Count( item => item.Tag is string ) );
            Assert.Equal( 5, items.Count( item => item.Tag is null ) );
            foreach ( var item in items )
            {
                Assert.True( item.IsEffectivelyVisible );
                Assert.True( Inside( window, item ), item.Name + " is outside the window" );
            }

            foreach ( var item in items.Where( item => item.Tag is string ) )
            {
                Assert.Equal( MinimumHitHeight, item.Bounds.Height );
            }

            foreach ( var name in new[] { EditorNames.SettingsSearch, EditorNames.About } )
            {
                var control = AboutWindowTests.Find<Control>( window, name );

                Assert.True( control.IsEffectivelyVisible );
                Assert.True( Inside( window, control ), name + " is outside the window" );
            }

            var about = AboutWindowTests.Find<Button>( window, EditorNames.About );

            Assert.Equal( "About Wayscriber", AutomationProperties.GetName( about ) );
            Assert.True( about.Bounds.Height >= MinimumHitHeight );
            await Task.CompletedTask;
        } );
    }

    private static void AssertStatusFits( Window window, string section )
    {
        var status = AboutWindowTests.Find<Border>( window, "sidebar_status_" + section );
        var item = status.GetVisualAncestors( ).OfType<ListBoxItem>( ).First( );
        Assert.True( status.IsEffectivelyVisible );

        var statusText = AutomationProperties.GetName( status );
        Assert.NotEmpty( statusText! );
        Assert.Equal( statusText, ToolTip.GetTip( status ) );
        Assert.Contains( statusText!, AutomationProperties.GetName( item )! );
        Assert.Equal( 28, item.Bounds.Height );

        var origin = status.TranslatePoint( default, item )!.Value;
        Assert.InRange( origin.X, 0, item.Bounds.Width - status.Bounds.Width );
        Assert.InRange( origin.Y, 0, item.Bounds.Height - status.Bounds.Height );

        var badge = item.GetVisualDescendants( ).OfType<CountBadge>( ).Single( );
        Assert.Equal( section == "keybindings", badge.IsVisible );
        if ( badge.IsVisible )
        {
            var badgeOrigin = badge.TranslatePoint( default, item )!.Value;
            Assert.True( origin.X + status.Bounds.Width <= badgeOrigin.X );
        }
    }

    private static bool Inside( Window window, Control control )
    {
        var origin = control.TranslatePoint( new Point( 0, 0 ), window )!.Value;
        var bottom = origin.Y + control.Bounds.Height;

        return origin.Y >= 0 && bottom <= window.Bounds.Height && origin.X >= 0;
    }
}
