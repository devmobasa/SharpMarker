using System.Text;
using System.Text.RegularExpressions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public class InterfaceLanguageSurfaceTests
{
    protected virtual UiText Text => PseudoLocale.Text;

    [Theory]
    [InlineData( CommandNames.ToggleHelp, TestSurfaceNames.Help )]
    [InlineData( CommandNames.OpenCommandPalette, TestSurfaceNames.Palette )]
    [InlineData( CommandNames.EditBoard, TestSurfaceNames.BoardEditor )]
    [InlineData( CommandNames.OpenSessionPanel, TestSurfaceNames.Sessions )]
    [InlineData( CommandNames.ToggleSceneList, TestSurfaceNames.Boards )]
    [InlineData( CommandNames.PeekBoards, TestSurfaceNames.Peek )]
    [InlineData( CommandNames.ToggleMeasure, "measure" )]
    [InlineData( CommandNames.ToggleRadialMenu, TestSurfaceNames.RadialMenu )]
    [InlineData( CommandNames.OpenFontPicker, "fonts" )]
    public void MainSurfacesHaveNoUntranslatedChrome( string command, string id )
    {
        var s = Start( );
        s.App.ConfigureFonts( new( [new( "Sans" )] ) );
        if ( command == CommandNames.OpenFontPicker )
        {
            s.Command( CommandNames.EnterTextMode );
        }

        s.Command( command );
        Assert.Contains( id, s.Surfaces );
        AssertTranslated( s );
    }

    [Fact]
    public void SelectedShapesTranslateEveryPropertiesSchema( )
    {
        var session = Session.Create( );
        foreach ( var shape in OverlayEnglishGoldenTests.Shapes( session ) )
        {
            var document = session.Document with { Scenes = [session.Document.Active with { Shapes = [shape] }] };
            var s = Scenario.Start( session: session with { Document = document }, size: new( 1920, 4000 ), uiText: Text )
                .Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects ).Command( CommandNames.OpenSelectionProperties );
            AssertTranslated( s );
        }
    }

    [Fact]
    public void BoardFilterMessageKeepsTheTypedQueryVerbatim( )
    {
        var s = Start( ).Command( CommandNames.ToggleSceneList ).Text( "Page" );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual widget && widget.Detail == Text.Boards.Filter( "Page" ) );
        AssertTranslated( s );
    }

    [Fact]
    public void ToolPropertiesAndStatusTranslateForEveryTool( )
    {
        foreach ( var tool in Enum.GetValues<Tool>( ) )
        {
            var session = Session.Create( );
            session = session with { Tools = session.Tools with { CurrentTool = tool } };
            var s = Scenario.Start( session: session, size: new( 1920, 4000 ), uiText: Text );
            AssertTranslated( s );
            s.Command( CommandNames.OpenSelectionProperties );
            AssertTranslated( s );
        }
    }

    [Fact]
    public void ContextPanesUseTranslatedHeadingsAndDetails( )
    {
        var s = Start( ).Press( 600, 500, button: MouseButton.Right ).Release( button: MouseButton.Right );
        var panes = s.App.Build( ).Where( node => node.Payload is WidgetVisual { Opens: true } ).Select( node => node.Key ).ToArray( );
        AssertTranslated( s );
        foreach ( var pane in panes )
        {
            var menu = Start( ).Press( 600, 500, button: MouseButton.Right ).Release( button: MouseButton.Right );
            var row = menu.App.Build( ).Single( node => node.Key == pane );
            menu.Press( row.Bounds.Center.X, row.Bounds.Center.Y ).Release( );
            AssertTranslated( menu );
        }
    }

    [Theory]
    [InlineData( "toolbar:picker" )]
    [InlineData( "toolbar:pen-feel" )]
    [InlineData( "toolbar:overflow" )]
    public void PopoversCarryFinishedTranslatedPainterText( string owner )
    {
        var s = Start( );
        Click( s, owner );
        AssertTranslated( s );
    }

    [Fact]
    public void EveryTourStepAndEveryHelpCategoryUsesTheSelectedText( )
    {
        for ( var step = 0; step < 5; step++ )
        {
            var s = Start( );
            s.App.ConfigureOnboarding( new( ) { Step = step } );
            AssertTranslated( s );
        }

        var app = Start( ).App;
        Assert.All( app.Commands.Help( ), command =>
        {
            AssertSelected( command.Label );
            AssertSelected( command.Category );
        } );
    }

    [Fact]
    public void SavedNamesAndChromeLanguageHintsAreIndependent( )
    {
        var s = Start( ).Command( CommandNames.RenameScene, "Original page" ).Command( CommandNames.ToggleSceneList );
        Assert.Equal( "Original page", s.Scene.Name );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual widget && widget.Label.Contains( "Original page", StringComparison.Ordinal ) );
        AssertTranslated( s );
    }

    [Fact]
    public void UnmarkedEnglishIsRejectedByTheBehaviourOracle( ) => Assert.True( HasEnglish( "Skip tour" ) );

    internal static void AssertTranslated( Scenario s )
    {
        var literals = s.Session.Document.Boards.Select( board => board.Name )
            .Concat( s.Session.Document.Scenes.Select( page => page.Name ) )
            .Concat( s.App.State.StyleLibrary.Palettes.Select( palette => palette.Name ) )
            .SelectMany( name => new[] { name, name.ToUpperInvariant( ) } )
            .Concat( s.Session.Document.Scenes.SelectMany( page => page.Shapes ).OfType<TextShape>( ).Select( shape => shape.Text ) )
            .Concat( s.App.State.Surfaces.Items.Select( surface => surface.TextInput?.Text ?? "" ) )
            .Concat( s.App.Commands.Help( ).SelectMany( command => s.App.Commands.Bindings( command.Id ).Select( binding => binding.Display ) ) )
            .Concat( ["Wayscriber", "Sans", "Serif", "Monospace", "Ctrl", "Shift", "Alt", "Super", "Escape", "Esc", "Enter", "Tab",
                "Backspace", "Delete", "Menu", "F2"] )
            .OrderByDescending( value => value.Length ).ToArray( );
        foreach ( var node in s.App.Build( ) )
        {
            if ( node.Key.Layer < NodeLayer.Chrome && node.Payload is WidgetVisual )
            {
                // Selection grips carry dispatch IDs in Label; their painter draws geometry only.
                continue;
            }

            foreach ( var label in Labels( node.Payload ) )
            {
                var remainder = OutsideMarkers( label );
                if ( s.App.UiText.Language == UiLanguageNames.SimplifiedChinese && ContainsHan( label ) )
                {
                    remainder = "";
                }

                remainder = Regex.Replace( remainder, "#[0-9A-Fa-f]{6,8}", "" );
                // Numeric engineering readouts and file-format names are invariant.
                remainder = Regex.Replace( remainder, @"\b[0-9]+(?:\.[0-9]+)? ?(?:px|pt|ms|s|KiB|MiB|MB)\b|\b(?:PNG|PDF)\b", "" );
                foreach ( var value in literals )
                {
                    if ( value.Length > 0 )
                    {
                        remainder = Regex.Replace( remainder, @"(?<![\p{L}\p{N}])" + Regex.Escape( value ) + @"(?![\p{L}\p{N}])", "" );
                    }
                }

                Assert.False( HasEnglish( remainder ), node.Key.Owner + ": " + label + " (untranslated: " + remainder + ")" );
                Assert.Equal( s.App.UiText.Language, node.Language );
            }
        }
    }

    private void AssertSelected( string value )
    {
        if ( Text.Language == UiLanguageNames.SimplifiedChinese )
        {
            Assert.True( ContainsHan( value ), value );

            return;
        }

        Assert.StartsWith( "[!!", value, StringComparison.Ordinal );
    }

    private static bool ContainsHan( string value ) => value.EnumerateRunes( ).Any( rune => rune.Value is >= 0x3400 and <= 0x9fff );

    private static bool HasEnglish( string text ) => Regex.IsMatch( text, "[A-Za-z]" );

    private static string OutsideMarkers( string text )
    {
        var result = new StringBuilder( );
        var depth = 0;
        for ( var index = 0; index < text.Length; index++ )
        {
            if ( text.AsSpan( index ).StartsWith( "[!!", StringComparison.Ordinal ) )
            {
                depth++;
                index += 2;
            }
            else if ( depth > 0 && text.AsSpan( index ).StartsWith( "!!]", StringComparison.Ordinal ) )
            {
                depth--;
                index += 2;
            }
            else if ( depth == 0 )
            {
                result.Append( text[index] );
            }
        }

        return result.ToString( );
    }

    private static IEnumerable<string> Labels( object payload ) => payload switch
    {
        WidgetVisual widget => [widget.Label, widget.Detail ?? "", widget.FontPreview?.Sample ?? "", widget.Slider?.Readout ?? ""],
        ValueEntryVisual entry => [entry.Title, entry.Hint, entry.Unit],
        SliderVisual slider => [slider.Readout],
        StatusVisual status => status.Segments.SelectMany( segment => new[] { segment.Label, segment.Tooltip ?? "" } ),
        ChipVisual chip => [chip.Label],
        SizeBadgeVisual badge => [badge.Text],
        ScreenRegionVisual region => [region.Legend ?? ""],
        ColorPickerVisual picker => [picker.Labels.Title, picker.Labels.Original, picker.Labels.Preview, picker.Labels.Lightness, picker.Labels.Chroma,
            picker.Labels.Hue, picker.Labels.Alpha],
        PenFeelVisual pen => new[] { pen.Title }.Concat( pen.Meters.SelectMany( meter => new[] { meter.Title, meter.Level, meter.Hint } ) ),
        RadialMenuVisual radial => radial.Tools.Concat( radial.Children ).Select( choice => choice.Label ),
        TourCardVisual tour => new[] { tour.Eyebrow, tour.Title, tour.NextLabel, tour.SkipLabel }
            .Concat( tour.Body ).Concat( tour.Tasks.Select( task => task.Label ) ),
        _ => []
    };

    private Scenario Start( ) => Scenario.Start( size: new( 1920, 4000 ), uiText: Text );

    internal static void Click( Scenario s, string owner )
    {
        var center = s.App.Build( ).Single( node => node.Key.Owner == owner ).Bounds.Center;
        s.Press( center.X, center.Y ).Release( );
    }
}
