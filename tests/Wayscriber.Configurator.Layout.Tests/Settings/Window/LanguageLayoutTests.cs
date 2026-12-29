using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Tessera;

namespace Wayscriber.Configurator.Tests;

/// <summary>Lengthening probes for every Settings page and companion at both supported window sizes.</summary>
public sealed partial class LanguageLayoutTests
{
    private const double NormalWidth = 960;

    private const double NormalHeight = 872;

    private const double LayoutTolerance = 1;

    private static readonly ConcurrentDictionary<string, byte> ExportedAuditImages = new( StringComparer.Ordinal );

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    [InlineData( null, false )]
    [InlineData( null, true )]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task EverySectionAndSearchRendersWithoutTextOverlap( bool? pseudo, bool minimum )
    {
        var text = ConfiguratorTestText.ForScenario( pseudo, lengthened: true );
        await PresetsTestHost.Run( async host =>
        {
            host.Window.FontFamily = new( ChineseFontFixture.LatinFamily );
            host.Window.Width = minimum ? host.Window.MinWidth : NormalWidth;
            host.Window.Height = minimum ? host.Window.MinHeight : NormalHeight;
            var sections = EditorTests.Sections( host.Window ).Items.OfType<ListBoxItem>( ).Select( item => item.Tag ).OfType<string>( ).ToArray( );
            foreach ( var section in sections )
            {
                EditorTests.SelectSection( host.Window, section );
                await Capture( host.Window, section, pseudo, minimum );
                if ( pseudo is null && IsExportingScreenshots( ) )
                {
                    await CapturePageScroll( host.Window, section, minimum );
                }
            }

            host.Type( EditorNames.SettingsSearch, "language" );
            await Capture( host.Window, "search", pseudo, minimum );
        }, PresetsTestHost.Seeded( ), text: text );
    }

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    [InlineData( null, false )]
    [InlineData( null, true )]
    public async Task AboutAndBothPickersFitTheirWindow( bool? pseudo, bool minimum )
    {
        var text = ConfiguratorTestText.ForScenario( pseudo, lengthened: true );
        Window[] windows =
        [
            new AboutWindow( AboutWindowTests.Build, text ),
            new PickerApp( new PickerOwner( ), false, text ).CreateWindow( ),
            new PickerApp( new PickerOwner( ), true, text ).CreateWindow( )
        ];
        string[] names = ["about", "png-picker", "session-picker"];
        for ( var index = 0; index < windows.Length; index++ )
        {
            var window = windows[index];
            window.FontFamily = new( ChineseFontFixture.LatinFamily );
            window.Show( );
            try
            {
                if ( minimum && window.CanResize && window.MinWidth > 0 && window.MinHeight > 0 )
                {
                    window.Width = Math.Max( 1, window.MinWidth );
                    window.Height = Math.Max( 1, window.MinHeight );
                }

                await Capture( window, names[index], pseudo, minimum );
            }
            finally
            {
                window.Close( );
            }
        }
    }

    [AvaloniaFact]
    public async Task LengthenedSaveAndCloseActionsWrapAtMinimumSize( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Window.Width = host.Window.MinWidth;
            host.Window.Height = host.Window.MinHeight;
            host.Find<ComboBox>( "ui_language" ).SelectedIndex = 1;
            await Capture( host.Window, "dirty-footer", true, true );
            host.Window.Close( );
            await Capture( host.Window, "close-prompt", true, true );
        }, PresetsTestHost.Seeded( ), section: "ui", text: ConfiguratorTestText.Lengthened( ) );
    }

    private async Task Capture( Window window, string section, bool? pseudo, bool minimum )
    {
        window.UpdateLayout( );
        await AboutWindowTests.Settle( );
        AssertAdaptiveRows( window );
        AssertWrappingGroups( window );
        AssertSidebarCaptions( window );
        AssertFooterBounds( window );
        AssertChoiceCaptions( window );
        var name = ExportName( section, pseudo, minimum );
        foreach ( var scale in ScreenshotScales.For( name ) )
        {
            var fileName = AboutScreenshotTests.FileName( name, scale );
            Assert.True( ExportedAuditImages.TryAdd( fileName, 0 ), "Duplicate audit export: " + fileName );
        }

        await ScreenshotScales.CaptureAll( window, name );
    }

    private static string ExportName( string section, bool? pseudo, bool minimum )
    {
        var locale = pseudo switch
        {
            null => "-chinese",
            true => "-long",
            false => "-english"
        };
        var size = minimum ? "-minimum" : "-normal";

        return "language-" + section + locale + size;
    }

    private static string ScrollSectionName( string section, int offset ) => section + "-scroll-" + offset;

    private static bool IsExportingScreenshots( ) =>
        Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is { Length: > 0 };

    private async Task CapturePageScroll( EditorWindow window, string section, bool minimum )
    {
        var page = AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage );
        var step = Math.Max( 1, page.Viewport.Height - ScrollOverlap );
        var maximum = Math.Max( 0, page.Extent.Height - page.Viewport.Height );
        for ( var offset = step; offset < maximum + step; offset += step )
        {
            page.Offset = new( 0, Math.Min( offset, maximum ) );
            await Capture( window, ScrollSectionName( section, ( int ) offset ), null, minimum );
        }
    }

    private const double ScrollOverlap = 40;

    private static void AssertAdaptiveRows( Window window )
    {
        foreach ( var row in window.GetVisualDescendants( ).OfType<AdaptiveRow>( ).Where( row => row.IsEffectivelyVisible ) )
        {
            var start = row.Children[0].Bounds;
            var end = row.Children[1].Bounds;
            Assert.False( start.Deflate( LayoutTolerance ).Intersects( end.Deflate( LayoutTolerance ) ), "Overlapping adaptive row" );
            Assert.True( end.Right <= row.Bounds.Width + LayoutTolerance, "End of adaptive row leaves parent" );
            Assert.True( start.Right <= row.Bounds.Width + LayoutTolerance, "Start of adaptive row leaves parent" );
        }
    }

    private static void AssertWrappingGroups( Window window )
    {
        foreach ( var panel in window.GetVisualDescendants( ).OfType<Panel>( ) )
        {
            if ( !panel.IsEffectivelyVisible || !IsHorizontalGroup( panel ) )
            {
                continue;
            }

            var children = panel.Children.Where( child => child.IsVisible && child.Bounds.Width > 0 ).ToArray( );
            foreach ( var child in children )
            {
                Assert.True( child.Bounds.Right <= panel.Bounds.Width + LayoutTolerance, $"{child.Name} leaves wrapping parent" );
                var point = child.TranslatePoint( default, window )!.Value;
                Assert.True( point.X + child.Bounds.Width <= window.Bounds.Width + LayoutTolerance, $"{child.Name} leaves window horizontally" );
            }

            for ( var index = 0; index < children.Length; index++ )
            {
                foreach ( var next in children.Skip( index + 1 ) )
                {
                    Assert.False( children[index].Bounds.Deflate( LayoutTolerance ).Intersects( next.Bounds.Deflate( LayoutTolerance ) ),
                        $"Overlapping wrapping siblings: {children[index].Name}, {next.Name}" );
                }
            }
        }
    }

    private static bool IsHorizontalGroup( Panel panel ) => panel is WrapPanel or StackPanel { Orientation: Avalonia.Layout.Orientation.Horizontal };

    /// <summary>Every visible section or search scope keeps its caption, and a scope its count, inside the entry.</summary>
    private static void AssertSidebarCaptions( Window window )
    {
        foreach ( var item in window.GetVisualDescendants( ).OfType<ListBoxItem>( ).Where( IsSidebarEntry ) )
        {
            var captions = item
                .GetVisualDescendants( )
                .OfType<TextBlock>( )
                .ToArray( );

            Assert.InRange( captions.Length, 1, 2 );

            foreach ( var caption in captions )
            {
                var point = caption.TranslatePoint( default, item )!.Value;
                Assert.True( point.X >= 0 && point.X + caption.Bounds.Width <= item.Bounds.Width + LayoutTolerance );
                Assert.True( caption.TextLayout.WidthIncludingTrailingWhitespace <= caption.Bounds.Width + LayoutTolerance,
                    "Sidebar caption paints outside bounds" );
            }
        }
    }

    private static bool IsSidebarEntry( ListBoxItem item ) =>
        item.IsEffectivelyVisible && (item.Tag is string || item.Name == EditorNames.SearchScopeAll);

    private static void AssertFooterBounds( Window window )
    {
        string[] names =
        [
            EditorNames.Save,
            EditorNames.Discard,
            EditorNames.Reload,
            EditorNames.ResetAll,
            EditorNames.CopyPath,
            EditorNames.ContinueEditing,
            EditorNames.DiscardAndClose,
            EditorNames.SaveAndClose
        ];
        var frame = new Rect( window.Bounds.Size ).Inflate( LayoutTolerance );
        foreach ( var button in window.GetVisualDescendants( ).OfType<Button>( )
                     .Where( button => button.IsEffectivelyVisible && names.Contains( button.Name ) ) )
        {
            var point = button.TranslatePoint( default, window )!.Value;
            Assert.True( frame.Contains( new Rect( point, button.Bounds.Size ) ), $"Essential footer action {button.Name} leaves window" );
        }
    }

    private static void AssertChoiceCaptions( Window window )
    {
        foreach ( var combo in window.GetVisualDescendants( ).OfType<ComboBox>( ).Where( combo => combo.IsEffectivelyVisible ) )
        {
            foreach ( var caption in combo.GetVisualDescendants( ).OfType<TextBlock>( ).Where( caption => caption.IsEffectivelyVisible ) )
            {
                Assert.True( caption.TextLayout.WidthIncludingTrailingWhitespace <= caption.Bounds.Width + LayoutTolerance,
                    $"Choice {combo.Name} paints outside bounds" );
                if ( caption.GetVisualParent( ) is Control parent )
                {
                    var point = caption.TranslatePoint( default, parent )!.Value;
                    Assert.True( point.X + caption.Bounds.Width <= parent.Bounds.Width + LayoutTolerance, $"Choice {combo.Name} leaves parent" );
                }
            }
        }
    }
}
