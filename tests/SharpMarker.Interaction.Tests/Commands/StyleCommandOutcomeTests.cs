using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Style commands change the next drawing's style or restyle the selection as one undo step.</summary>
public sealed class StyleCommandOutcomeTests
{
    // The default thickness step is max(0.5, (Max − Min) / 20) = (50 − 1) / 20.
    private const float Step = 2.45f;

    private const float DefaultWidth = 6;

    private const float DefaultFontSize = 20;

    public static TheoryData<string, object> DrawingValues => new( )
    {
        { "set_drawing_color", new Rgba( 10, 20, 30 ) },
        { "set_drawing_thickness", 12f },
        { "set_drawing_fill", new Rgba( 1, 2, 3 ) },
        { "set_drawing_opacity", 0.5f },
        { "set_drawing_font_size", 32f }
    };

    [Theory]
    [MemberData( nameof( DrawingValues ) )]
    public void DrawingValueCommandStylesTheNextDrawing( string command, object value )
    {
        var s = Scenario.Start( );

        s.RunById( command, value );

        Assert.Empty( s.Scene.Shapes );

        object observed = command switch
        {
            "set_drawing_color" => DrawStroke( s )
                .Style.Stroke,
            "set_drawing_thickness" => DrawStroke( s )
                .Style.Width,
            "set_drawing_fill" => DrawRectangle( s )
                .Style.Fill!,
            "set_drawing_opacity" => DrawStroke( s )
                .Style.Opacity,
            _ => WriteText( s, "next" )
                .TextStyle.Size
        };

        Assert.Equal( value, observed );
    }

    /// <summary>Without a value, or with one it cannot read, a value command asks for one and changes nothing, whether or not anything is selected.</summary>
    [Theory]
    [InlineData( "set_drawing_color", null )]
    [InlineData( "set_drawing_thickness", null )]
    [InlineData( "set_drawing_opacity", null )]
    [InlineData( "set_drawing_font_size", null )]
    [InlineData( "set_drawing_color", "not a colour" )]
    public void DrawingValueCommandWithoutAValueAsksForOne( string command, object? value )
    {
        var s = Scenario.Start( );
        var session = s.Session;

        s.RunById( command, value );

        Assert.Equal( "Choose a value first", s.App.State.Notices.Text );
        Assert.Same( session, s.Session );
    }

    [Theory]
    [InlineData( CommandNames.IncreaseThickness, "+", DefaultWidth + Step )]
    [InlineData( CommandNames.IncreaseThickness, "=", DefaultWidth + Step )]
    [InlineData( CommandNames.DecreaseThickness, "-", DefaultWidth - Step )]
    [InlineData( CommandNames.DecreaseThickness, "_", DefaultWidth - Step )]
    public void ThicknessKeyChangesTheNextStrokeWidthByOneStep( string command, string key, float expected )
    {
        var s = Scenario.Start( );

        s.PressDefaultKey( command, key );

        Assert.Equal( expected, s.Session.Tools.StyleFor( Tool.Pen )
            .Width, 3 );

        Assert.Equal( expected, DrawStroke( s )
            .Style.Width, 3 );
    }

    [Theory]
    [InlineData( CommandNames.IncreaseThickness, "+", DefaultFontSize + Step )]
    [InlineData( CommandNames.DecreaseThickness, "-", DefaultFontSize - Step )]
    public void ThicknessKeyChangesTheTextSizeInsteadWhileTextIsTheStickyTool( string command, string key, float expected )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode );

        s.PressDefaultKey( command, key );

        Assert.Equal( expected, s.Session.Tools.Text.Size, 3 );
        Assert.Equal( DefaultWidth, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );
    }

    [Theory]
    [InlineData( CommandNames.IncreaseFontSize, "Ctrl+Shift++", DefaultFontSize + Step )]
    [InlineData( CommandNames.IncreaseFontSize, "Ctrl+Shift+=", DefaultFontSize + Step )]
    [InlineData( CommandNames.DecreaseFontSize, "Ctrl+Shift+-", DefaultFontSize - Step )]
    [InlineData( CommandNames.DecreaseFontSize, "Ctrl+Shift+_", DefaultFontSize - Step )]
    public void FontSizeKeyChangesTheNextTextSizeByOneStepAndResizesTextBeingTyped( string command, string key, float expected )
    {
        var s = Scenario.Start( );

        s.PressDefaultKey( command, key );

        Assert.Equal( expected, s.Session.Tools.Text.Size, 3 );
        Assert.Equal( DefaultWidth, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        s
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 300 )
            .Release( )
            .Text( "typed" );

        s
            .PressDefaultKey( command, key )
            .Key( TestKeys.Enter );

        // The draft starts at the new default size, and the press while typing moves it one more step.
        var twoSteps = expected + (expected - DefaultFontSize);
        var typed = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( twoSteps, typed.TextStyle.Size, 3 );
    }

    public static TheoryData<string, string, object> SelectionValues => new( )
    {
        { "set_selection_stroke_color", "rectangle", new Rgba( 10, 20, 30 ) },
        { "set_selection_thickness", "rectangle", 12f },
        { "set_selection_fill", "rectangle", new Rgba( 1, 2, 3 ) },
        { "set_selection_opacity", "rectangle", 0.5f },
        { "set_selection_font_size", "text", 48f },
        { "set_selection_text", "text", "changed" },
        { "set_selection_callout_radius", "callout", 32f },
        { "set_selection_arrow_head_length", "arrow", 48f },
        { "set_selection_arrow_head_angle", "arrow", 45f }
    };

    [Theory]
    [MemberData( nameof( SelectionValues ) )]
    public void SelectionValueCommandChangesTheSelectedObjectInOneIdentityPreservingStep( string command, string kind, object value )
    {
        var s = SelectedShape( kind );
        var before = Assert.Single( s.Scene.Shapes );
        var undo = s.UndoCount;

        s.RunById( command, value );

        var after = Assert.Single( s.Scene.Shapes );
        object observed = command switch
        {
            "set_selection_stroke_color" => after.Style.Stroke,
            "set_selection_thickness" => after.Style.Width,
            "set_selection_fill" => after.Style.Fill!,
            "set_selection_opacity" => after.Style.Opacity,
            "set_selection_font_size" => (( TextShape ) after).TextStyle.Size,
            "set_selection_text" => (( TextShape ) after).Text,
            "set_selection_callout_radius" => (( CalloutShape ) after).Radius,
            "set_selection_arrow_head_length" => (( ArrowShape ) after).HeadLength,
            _ => (( ArrowShape ) after).HeadAngle
        };

        Assert.Equal( value, observed );
        Assert.Equal( before.Id, after.Id );
        Assert.Equal( undo + 1, s.UndoCount );
    }

    [Fact]
    public void SelectionFillWithoutAColourRemovesTheFill( )
    {
        var s = SelectedShape( "rectangle" )
            .RunById( CommandNames.SetSelectionFill, new Rgba( 1, 2, 3 ) );

        s.RunById( CommandNames.SetSelectionFill );

        Assert.Null( Assert.Single( s.Scene.Shapes )
            .Style.Fill );
    }

    [Fact]
    public void NextStylePresetChoosesThePresetForTheNextDrawingWithoutAnUndoStep( )
    {
        var s = Scenario
            .Start( )
            .PressDefaultKey( CommandNames.ChooseStylePreset, "Ctrl+Alt+Shift+P" );

        Assert.Equal( "Drawing preset: Highlighter", s.App.State.Notices.Text );
        Assert.Equal( 0, s.UndoCount );
        var drawn = DrawStroke( s ).Style;

        Assert.Equal( new Rgba( 255, 230, 70 ), drawn.Stroke );
        Assert.Equal( 18, drawn.Width );
        Assert.Equal( 0.35f, drawn.Opacity );
    }

    [Fact]
    public void CtrlAltAAppliesTheChosenPresetToTheSelectionInOneStep( )
    {
        var s = SelectedShape( "rectangle" );
        var before = Assert.Single( s.Scene.Shapes );

        s.PressDefaultKey( CommandNames.ApplyStylePreset, "Ctrl+Alt+A" );

        Assert.Equal( "Choose a style preset first", s.App.State.Notices.Text );
        Assert.Same( before, Assert.Single( s.Scene.Shapes ) );

        s.Command( CommandNames.ChooseStylePreset );
        var undo = s.UndoCount;

        s.PressDefaultKey( CommandNames.ApplyStylePreset, "Ctrl+Alt+A" );

        var after = Assert.Single( s.Scene.Shapes );
        Assert.Equal( before.Id, after.Id );
        Assert.Equal( new Rgba( 255, 230, 70 ), after.Style.Stroke );
        Assert.Equal( 18, after.Style.Width );
        Assert.Equal( 0.35f, after.Style.Opacity );
        Assert.Equal( undo + 1, s.UndoCount );
    }

    [Fact]
    public void CtrlAltSPromptsForANameAndSavesTheNextDrawingStyleAsAPreset( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.B );

        s.PressDefaultKey( CommandNames.SaveStylePreset, "Ctrl+Alt+S" );

        Assert.Contains( "preset-name", s.Surfaces );
        Assert.Equal( "Enter a name; Enter saves, Escape cancels.", s.App.State.Notices.Text );

        s
            .Text( "Blue ink" )
            .Key( TestKeys.Enter );

        Assert.DoesNotContain( "preset-name", s.Surfaces );
        var saved = Assert.Single( s.Effects.OfType<SaveStyleLibrary>( ) );
        var preset = Assert.Single( saved.Presets, preset => preset.Name == "Blue ink" );
        Assert.Equal( s.Session.Tools.StyleFor( Tool.Pen ), preset.Style );
        Assert.Equal( new Rgba( 64, 156, 255 ), preset.Style.Stroke );
    }

    [Fact]
    public void NextPaletteCyclesThePaletteAndItsColoursBecomeTheToolbarSwatches( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        ImmutableArray<Rgba> second = [new( 1, 1, 1 ), new( 2, 2, 2 ), new( 3, 3, 3 )];
        s.App.ConfigureStyles( BuiltInStyles.Presets, [.. BuiltInStyles.Palettes, new ColorPalette( "Greys", second )] );

        s.PressDefaultKey( CommandNames.ChoosePalette, "Ctrl+Alt+Shift+C" );

        Assert.Equal( "Palette: Wayscriber 0.9", s.App.State.Notices.Text );
        Assert.Equal( BuiltInStyles.Palettes[1].Colors, Swatches( s ) );

        s.Command( CommandNames.ChoosePalette );

        Assert.Equal( "Palette: Greys", s.App.State.Notices.Text );
        Assert.Equal( second, Swatches( s ) );

        s.Command( CommandNames.ChoosePalette );

        Assert.Equal( "Palette: Wayscriber", s.App.State.Notices.Text );
        Assert.Equal( BuiltInStyles.Palettes[0].Colors, Swatches( s ) );
    }

    [Fact]
    public void CtrlAltShiftSPromptsForANameAndSavesTheChosenPaletteUnderIt( )
    {
        var s = Scenario.Start( );

        s.PressDefaultKey( CommandNames.SavePalette, "Ctrl+Alt+Shift+S" );

        Assert.Contains( "palette-name", s.Surfaces );

        s
            .Text( "Deck" )
            .Key( TestKeys.Enter );

        var saved = Assert.Single( s.Effects.OfType<SaveStyleLibrary>( ) );
        var palette = Assert.Single( saved.Palettes, palette => palette.Name == "Deck" );
        Assert.Equal( BuiltInStyles.Palettes[0].Colors, palette.Colors );
    }

    [Theory]
    [InlineData( "set_color_red", "R", "black", 255, 64, 64 )]
    [InlineData( CommandNames.SetColorGreen, "G", "black", 67, 217, 81 )]
    [InlineData( CommandNames.SetColorBlue, "B", "black", 64, 156, 255 )]
    [InlineData( CommandNames.SetColorYellow, "Y", "black", 255, 214, 10 )]
    [InlineData( CommandNames.SetColorOrange, "O", "black", 255, 149, 0 )]
    [InlineData( CommandNames.SetColorPink, "P", "black", 255, 64, 255 )]
    [InlineData( CommandNames.SetColorWhite, "W", "black", 255, 255, 255 )]
    [InlineData( CommandNames.SetColorBlack, "K", "white", 0, 0, 0 )]
    public void ColourKeySetsTheNamedColourForTheNextDrawing( string command, string key, string start, byte r, byte g, byte b )
    {
        var s = Scenario.Start( new AppConfig { Drawing = new( ) { DefaultColor = start } } );
        var expected = new Rgba( r, g, b );
        Assert.NotEqual( expected, s.Session.Tools.StyleFor( Tool.Pen )
            .Stroke );

        s.PressDefaultKey( command, key );

        Assert.Equal( expected, s.Session.Tools.StyleFor( Tool.Pen )
            .Stroke );

        Assert.Equal( expected, DrawStroke( s )
            .Style.Stroke );
    }

    /// <summary>Pink took P from purple, as in Wayscriber; purple still sets its own colour from the palette or a binding.</summary>
    [Fact]
    public void PurpleStaysAColourWithoutADefaultKey( )
    {
        var s = Scenario
            .Start( )
            .RunById( CommandNames.SetColorPurple );

        Assert.Equal( new Rgba( 175, 82, 222 ), DrawStroke( s )
            .Style.Stroke );
    }

    private static Shape DrawStroke( Scenario s )
    {
        s
            .Command( CommandNames.EnterPenMode )
            .Press( 200, 200 )
            .Move( 260, 230 )
            .Move( 300, 260 )
            .Release( );

        return s.Scene.Shapes[^1];
    }

    private static Shape DrawRectangle( Scenario s )
    {
        s
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        return s.Scene.Shapes[^1];
    }

    private static TextShape WriteText( Scenario s, string text )
    {
        s
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 300 )
            .Release( )
            .Text( text )
            .Key( TestKeys.Enter );

        return Assert.IsType<TextShape>( s.Scene.Shapes[^1] );
    }

    private static Scenario SelectedShape( string kind )
    {
        var s = Scenario.Start( );
        switch ( kind )
        {
            case "rectangle":
                DrawRectangle( s );

                break;
            case "text":
                WriteText( s, "draft" );

                break;
            case "callout":
                s
                    .Command( CommandNames.EnterCalloutMode )
                    .Press( 300, 300 )
                    .Release( );

                break;
            default:
                s
                    .Command( CommandNames.EnterArrowMode )
                    .Press( 200, 200 )
                    .Move( 320, 260 )
                    .Release( );

                break;
        }

        return s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );
    }

    private static Rgba[] Swatches( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "toolbar:swatch:", StringComparison.Ordinal ) )
            .Select( node => (( WidgetVisual ) node.Payload).Color!.Value )
    ];
}
