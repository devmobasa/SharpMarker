using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The highlighter has a colour and an opacity of its own. While it is the tool, a style edit changes only it, however the edit is made. An
/// edit made with another tool keeps them, and only a new width of the pen gives it a new width too.
/// </summary>
public sealed class HighlighterStyleTests
{
    private static readonly Rgba Chosen = new( 10, 200, 30 );

    private static readonly Rgba Yellow = new( 255, 230, 70 );

    // The default thickness step is (50 - 1) / 20.
    private const float Step = 2.45f;

    /// <summary>The width that <see cref="Customized"/> gives the highlighter.</summary>
    private const float OwnWidth = 30;

    public static TheoryData<string, object, Style> OwnValues => new( )
    {
        { CommandNames.SetDrawingColor, Chosen, Default with { Stroke = Chosen } },
        { CommandNames.SetDrawingThickness, 30f, Default with { Width = 30 } },
        { CommandNames.SetDrawingOpacity, 0.8f, Default with { Opacity = 0.8f } }
    };

    [Theory]
    [MemberData( nameof( OwnValues ) )]
    public void AnEditWithTheHighlighterChangesOnlyTheHighlighter( string command, object value, Style expected )
    {
        var s = Highlighting( );
        var others = Others( s );

        s.Command( command, value );

        Assert.Equal( expected, Highlighter( s ) );
        Assert.Equal( others, Others( s ) );
        Assert.Equal( expected, Draw( s ).Style );
    }

    [Theory]
    [InlineData( "stroke" )]
    [InlineData( "width" )]
    [InlineData( "opacity" )]
    public void TheToolbarsControlsPreviewAndKeepWhatTheyChangeOnTheHighlighterAlone( string property )
    {
        var s = Highlighting( );
        var others = Others( s );
        PropertyValue value = property switch
        {
            "stroke" => new PropertyValue.Color( Chosen ),
            "width" => new PropertyValue.Number( 24 ),
            _ => new PropertyValue.Number( 0.7f )
        };

        var expected = property switch
        {
            "stroke" => Default with { Stroke = Chosen },
            "width" => Default with { Width = 24 },
            _ => Default with { Opacity = 0.7f }
        };

        var edit = s.App.BeginStyleEdit( );
        Assert.True( edit!.Preview( property, value ) );
        Assert.Equal( expected, s.App.State.PreviewTools!.StyleFor( Tool.Highlighter ) );
        edit.Commit( );

        Assert.Equal( expected, Highlighter( s ) );
        Assert.Equal( others, Others( s ) );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void ColourAndThicknessKeysAndTheWheelStartFromTheHighlightersOwnStyle( )
    {
        var s = Highlighting( );
        var others = Others( s );

        s.Command( CommandNames.SetColorGreen ).Command( CommandNames.IncreaseThickness );

        Assert.Equal( DrawingColors.Named( "green" ), Highlighter( s ).Stroke );
        Assert.Equal( 16 + Step, Highlighter( s ).Width );

        s.Move( 300, 300 ).Scroll( 1 );

        Assert.Equal( 17 + Step, Highlighter( s ).Width );
        Assert.Equal( others, Others( s ) );
    }

    [Fact]
    public void AColourPickedFromTheScreenIsTheHighlightersAlone( )
    {
        var s = Highlighting( );
        var others = Others( s );

        s
            .Command( CommandNames.PickScreenColor )
            .Press( 390, 310 )
            .Release( );
        s.Complete( Assert.Single( s.Effects.OfType<SampleScreen>( ) ), Chosen );

        Assert.Equal( Default with { Stroke = Chosen }, Highlighter( s ) );
        Assert.Equal( others, Others( s ) );
    }

    [Fact]
    public void ThePalettesColourStepPreviewsWhatItApplies( )
    {
        var s = Highlighting( );
        var others = Others( s );

        s
            .Command( PaletteCommandNames.Colour )
            .Key( TestKeys.Home )
            .Key( TestKeys.Down )
            .Advance( 80 );
        var previewed = s.App.State.PreviewTools!.Styles;
        s.Key( TestKeys.Enter );

        Assert.Equal( previewed, s.Session.Tools.Styles );
        Assert.NotEqual( Yellow, Highlighter( s ).Stroke );
        Assert.Equal( others, Others( s ) );
    }

    public static TheoryData<string, object, float> LaterEdits => new( )
    {
        { CommandNames.SetDrawingColor, new Rgba( 1, 2, 3 ), OwnWidth },
        { CommandNames.SetDrawingOpacity, 0.9f, OwnWidth },
        { CommandNames.SetDrawingThickness, 20f, 50 }
    };

    [Theory]
    [MemberData( nameof( LaterEdits ) )]
    public void ALaterEditWithThePenKeepsTheHighlightersStyleUntilThePenGetsAnotherWidth( string command, object value, float width )
    {
        var s = Customized( ).Command( CommandNames.EnterPenMode );

        s.Command( command, value );

        Assert.Equal( Default with { Stroke = Chosen, Opacity = 0.8f, Width = width }, Highlighter( s ) );
    }

    [Fact]
    public void AHighlighterNobodyChangedKeepsItsDerivedLook( )
    {
        var s = Scenario
            .Start( new AppConfig { Drawing = new( ) { HighlighterOpacity = 0.6f } } )
            .Command( CommandNames.SetColorBlue )
            .Command( CommandNames.SetDrawingOpacity, 0.5f )
            .Command( CommandNames.SetDrawingThickness, 20f );

        Assert.Equal( Default with { Opacity = 0.6f, Width = 50 }, Highlighter( s ) );
    }

    [Theory]
    [InlineData( CommandNames.EnterPenMode )]
    [InlineData( CommandNames.EnterHighlighterMode )]
    public void ABoardsPenColourIsNeverTheHighlighters( string tool )
    {
        var s = Customized( ).Command( tool );

        s.Command( CommandNames.ToggleWhiteboard );

        Assert.Equal( DrawingColors.Named( "black" ), s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
        Assert.Equal( Chosen, Highlighter( s ).Stroke );
        Assert.Equal( 0.8f, Highlighter( s ).Opacity );

        s.Command( CommandNames.ReturnToTransparent );

        Assert.Equal( DrawingColors.Named( "red" ), s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
        Assert.Equal( Chosen, Highlighter( s ).Stroke );
    }

    [Fact]
    public void ANamedPresetChosenWithTheHighlighterStylesOnlyItAndChosenAgainGivesItsStyleBack( )
    {
        var s = Customized( );
        var before = s.Session.Tools;
        var others = Others( s );
        var preset = s.App.State.StyleLibrary.Presets[0];

        s.Command( CommandNames.ChooseStylePreset, preset.Id );

        Assert.Equal( preset.Style, Highlighter( s ) );
        Assert.Equal( others, Others( s ) );
        Assert.Equal( before.Text, s.Session.Tools.Text );

        s.Command( CommandNames.ChooseStylePreset, preset.Id );

        Assert.Equal( before, s.Session.Tools );
    }

    [Fact]
    public void ANamedPresetChosenWithThePenKeepsTheHighlightersColourAndOpacity( )
    {
        var s = Customized( ).Command( CommandNames.EnterPenMode );
        var preset = s.App.State.StyleLibrary.Presets[0];

        s.Command( CommandNames.ChooseStylePreset, preset.Id );

        Assert.Equal( preset.Style, s.Session.Tools.StyleFor( Tool.Pen ) );
        Assert.Equal( Default with { Stroke = Chosen, Opacity = 0.8f, Width = 2.5f * preset.Style.Width }, Highlighter( s ) );
    }

    [Fact]
    public void AShapeDraggedWithTheHighlighterChosenTakesTheEditAndTheHighlighterKeepsItsColour( )
    {
        var config = new AppConfig { Drawing = new( ) { DragTools = new( ) { Right = new( ) { DragTool = DragTool.Line } } } };
        var s = Scenario
            .StartCanvas( config )
            .Command( CommandNames.EnterHighlighterMode );

        s
            .Press( 300, 300, button: MouseButton.Right )
            .Move( 420, 380 )
            .Key( TestKeys.B )
            .Scroll( 1 )
            .Release( button: MouseButton.Right );

        var line = Assert.IsType<LineShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( DrawingColors.Named( "blue" ), line.Style.Stroke );
        Assert.Equal( 7, line.Style.Width );
        Assert.Equal( Yellow, Highlighter( s ).Stroke );
    }

    /// <summary>A thick pen makes the highlighter wider than the thickness range. A step may narrow it but never cuts it to the range.</summary>
    [Fact]
    public void AStepNeverCutsAHighlighterWiderThanTheThicknessRange( )
    {
        var s = Scenario
            .Start( new AppConfig { Drawing = new( ) { DefaultThickness = 30 } } )
            .Command( CommandNames.EnterHighlighterMode );

        s
            .Command( CommandNames.IncreaseThickness )
            .Command( CommandNames.IncreaseMarkerOpacity )
            .Move( 300, 300 )
            .Scroll( 1 );
        Assert.Equal( 75, Highlighter( s ).Width );

        s.Command( CommandNames.DecreaseThickness );
        Assert.Equal( 75 - Step, Highlighter( s ).Width );
    }

    [Theory]
    [InlineData( null, 0.6f )]
    [InlineData( 0.8f, 0.8f )]
    public void AReloadedOpacityReachesOnlyAHighlighterStillAtTheConfiguredOne( float? chosen, float expected )
    {
        var s = Highlighting( );
        if ( chosen is { } opacity )
        {
            s.Command( CommandNames.SetDrawingOpacity, opacity );
        }

        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { HighlighterOpacity = 0.6f } } );

        Assert.Equal( expected, Highlighter( s ).Opacity );
    }

    private static Style Default => ToolSettings.Create( ).StyleFor( Tool.Highlighter );

    private static Style Highlighter( Scenario s ) => s.Session.Tools.StyleFor( Tool.Highlighter );

    private static KeyValuePair<Tool, Style>[] Others( Scenario s ) =>
        [.. s.Session.Tools.Styles.Where( pair => pair.Key != Tool.Highlighter ).OrderBy( pair => pair.Key )];

    private static Scenario Highlighting( ) => Scenario.Start( ).Command( CommandNames.EnterHighlighterMode );

    private static Scenario Customized( ) => Highlighting( )
        .Command( CommandNames.SetDrawingColor, Chosen )
        .Command( CommandNames.SetDrawingOpacity, 0.8f )
        .Command( CommandNames.SetDrawingThickness, OwnWidth );

    private static Shape Draw( Scenario s )
    {
        s
            .Press( 300, 300 )
            .Move( 360, 330 )
            .Release( );

        return Assert.Single( s.Scene.Shapes );
    }
}
