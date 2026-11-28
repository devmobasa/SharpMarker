using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Enum choices keep the configuration's tokens from selection through the saved file. Positions with a miniature-screen picker have
/// their own tests.
/// </summary>
public sealed class EnumChoiceSettingsTests
{
    private const string DragTokens = "Select|Pen|ShapePen|Highlighter|Line|Arrow|Rectangle|Ellipse|Polygon|Callout|Stamp|Eraser|Redaction";

    private const string ButtonDragTokens = "default|" + DragTokens;

    [AvaloniaTheory]
    [InlineData( false, "Off|Auto|On" )]
    [InlineData( true, "关|自动|开" )]
    public async Task CompressionShowsItsCurrentValueAndSavesAutoThenOn( bool chinese, string captions )
    {
        var language = chinese ? UiLanguageNames.SimplifiedChinese : UiLanguageNames.English;
        var text = ConfiguratorLanguages.Shipped.Resolve( language, new( ) );
        await SettingsWindowTests.WithText( text, async ( window, document, paths ) =>
        {
            var combo = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( "session", "compress" ) );
            var initial = combo.SelectedItem;

            var initialText = combo
                .GetVisualDescendants( )
                .OfType<TextBlock>( )
                .Select( block => block.Text )
                .ToArray( );

            // Select an offered item first: the old list threw JsonException here before any assertion could mask the crash.
            combo.SelectedIndex = 1;
            Assert.Equal( SessionCompression.Auto, document.Config.Session.Compress );
            Assert.Equal( "off", initial );
            Assert.Contains( captions.Split( '|' )[0], initialText );
            Assert.Equal( ["off", "auto", "on"], combo.Items.Cast<string>( ) );

            var renderedCaptions = combo.Items
                .Cast<string>( )
                .Select( value => Assert.IsType<TextBlock>( combo.ItemTemplate!.Build( value ) ).Text );

            Assert.Equal( captions.Split( '|' ), renderedCaptions );

            await AssertSavedToken( document, paths, "session", "compress", "auto" );
            combo.SelectedItem = "on";
            Assert.Equal( SessionCompression.On, document.Config.Session.Compress );
            await AssertSavedToken( document, paths, "session", "compress", "on" );
        }, section: "session" );
    }

    [AvaloniaTheory]
    [InlineData( "overlay", "defaultMode", "Transparent|Whiteboard|Blackboard" )]
    [InlineData( "overlay", "colorProfile", "Normal|Print|HighContrast" )]
    [InlineData( "toolbar", "layout", "Simple|Regular|Advanced" )]
    [InlineData( "toolbar", "display", "Full|Micro|Hidden" )]
    [InlineData( "passthrough", "chip", "Full|Compact|Hidden" )]
    [InlineData( "passthrough", "chipPosition", "Top|Bottom|TopLeft|TopRight|BottomLeft|BottomRight" )]
    [InlineData( "passthrough", "drawTool", "Pen|Highlighter|Laser" )]
    [InlineData( "ui", "reducedMotion", "auto|on|off" )]
    [InlineData( "drawing", "strokeHalo", "off|on|auto" )]
    [InlineData( "drawing", "dragTool", DragTokens )]
    [InlineData( "drawing", "shiftDragTool", DragTokens )]
    [InlineData( "drawing", "ctrlDragTool", DragTokens )]
    [InlineData( "drawing", "ctrlShiftDragTool", DragTokens )]
    [InlineData( "drawing", "tabDragTool", DragTokens )]
    [InlineData( "drawing", "dragTools.left.dragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.left.shiftDragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.left.ctrlDragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.left.ctrlShiftDragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.left.tabDragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.right.dragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.right.shiftDragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.right.ctrlDragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.right.ctrlShiftDragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.right.tabDragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.middle.dragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.middle.shiftDragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.middle.ctrlDragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.middle.ctrlShiftDragTool", ButtonDragTokens )]
    [InlineData( "drawing", "dragTools.middle.tabDragTool", ButtonDragTokens )]
    [InlineData( "drawing", "redactionStyle", "Secure|Blur|Pixelate|BlackOut" )]
    [InlineData( "toolbar", "strokeControls", "panel|meter|stepper" )]
    [InlineData( "drawing", "eraserMode", "Object|Pixel" )]
    [InlineData( "drawing", "arrowStyle", "Standard|Pointy|Curved" )]
    [InlineData( "drawing", "arrowHeads", "End|Start|Both" )]
    [InlineData( "pdf", "pageSize", "Screen|A4|Letter|Custom" )]
    [InlineData( "pdf", "orientation", "Auto|Portrait|Landscape" )]
    [InlineData( "pdf", "fit", "Viewport|FitViewportToPage|FitContentToPage" )]
    [InlineData( "pdf", "labelPosition", "TopLeft|TopRight|BottomLeft|BottomRight|BottomCenter" )]
    [InlineData( "pdf", "labelContent", "CustomTemplate|BoardAndPage|DocumentPage|BoardName|PageName" )]
    [InlineData( "logging", "minimumLevel", "Trace|Debug|Information|Warning|Error|Critical|None" )]
    public async Task EveryEnumFieldOffersAndSavesItsTokensInDeclarationOrder( string section, string key, string tokens )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var combo = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( section, key ) );
            var expected = tokens.Split( '|' );
            Assert.Equal( expected, combo.Items.Cast<string>( ) );
            Assert.Equal( TokenIn( SettingsDefaults.Serialize( document.Config ), section, key ), combo.SelectedItem );

            foreach ( var token in expected )
            {
                combo.SelectedItem = token;
                await AssertSavedToken( document, paths, section, key, token );
            }
        }, section: section );
    }

    [AvaloniaTheory]
    [InlineData( "dragTool" )]
    [InlineData( "shiftDragTool" )]
    [InlineData( "ctrlDragTool" )]
    [InlineData( "ctrlShiftDragTool" )]
    [InlineData( "tabDragTool" )]
    public async Task ClearingADragSelectionKeepsTheDraftAndAValidChoiceStillSaves( string key )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var combo = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( "drawing", key ) );
            var initial = document.Config;
            combo.SelectedItem = null;
            Assert.Equal( initial, document.Config );
            Assert.False( document.Dirty );

            combo.SelectedItem = "Eraser";
            await AssertSavedToken( document, paths, "drawing", key, "Eraser" );
        }, section: "drawing" );
    }

    [AvaloniaFact]
    public async Task AnUnknownSelectionNeverWritesAnInvalidTokenAndAValidChoiceStillSaves( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var combo = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( "session", "compress" ) );
            combo.SelectedItem = null;
            Assert.False( document.Dirty );

            // A replayed or replaced item source may contain a value that the configuration serializer cannot read.
            combo.ItemsSource = new[] { "unknown", "on" };
            combo.SelectedItem = "unknown";
            Assert.Equal( SessionCompression.Off, document.Config.Session.Compress );
            Assert.False( document.Dirty );

            combo.SelectedItem = "on";
            await AssertSavedToken( document, paths, "session", "compress", "on" );
        }, section: "session" );
    }

    private static async Task AssertSavedToken( ConfigurationDocument document, AppPaths paths, string section, string key, string token )
    {
        Assert.Equal( token, TokenIn( SettingsDefaults.Serialize( document.Config ), section, key ) );
        Assert.True( await document.SaveAsync( ) );
        var saved = JsonNode.Parse( await File.ReadAllTextAsync( paths.Config ) );
        Assert.Equal( token, TokenIn( saved!, section, key ) );
        Assert.Empty( new ConfigurationStore( paths ).Load( ).Issues );
    }

    private static string TokenIn( JsonNode data, string section, string key )
    {
        var value = data[section]!;
        foreach ( var part in key.Split( '.' ) )
        {
            value = value[part]!;
        }

        return value.GetValue<string>( );
    }
}
