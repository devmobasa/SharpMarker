using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TextWeightPaletteTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RowsUseTheirWeightsInTheCurrentFamilyMarkTheCurrentWeightAndLocalize( bool chinese )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var config = TextFormattingCommandTests.InitialConfig( );
        config = config with { Drawing = config.Drawing with { FontFamily = "Monospace" } };
        var s = Scenario.StartCanvas( config, uiText: ui );
        s.Command( PaletteCommandNames.TextWeight );
        var rows = Rows( s );

        Assert.Equal( WeightNames( chinese ), rows.Select( row => row.Label ) );
        Assert.Equal( [300, 400, 500, 600, 700, 900], rows.Select( row => Assert.IsType<TextWeightVisual>( row.Decoration ).Weight ) );
        Assert.All( rows, row => Assert.Equal( "Monospace", Assert.IsType<TextWeightVisual>( row.Decoration ).Family ) );
        Assert.Equal( "400", Assert.Single( rows, row => row.Checked == true ).Detail );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void WeightStepPreviewsTheSelectionOrEditorAndEscapeRestoresWhileEnterCommits( bool editing, bool commit )
    {
        var s = TextFormattingCommandTests.SelectedPair( );
        if ( editing )
        {
            s.Key( TestKeys.Escape ).Press( 305, 300 ).Release( ).Command( CommandNames.EditSelectionText );
            Assert.IsType<TextShape>( s.App.Widgets.TypedShape );
        }

        var before = s.Scene;
        var undo = s.UndoCount;
        var draft = s.App.Widgets.TypedShape;
        var tools = s.Session.Tools;
        s.Command( PaletteCommandNames.TextWeight ).Key( TestKeys.End );
        s.App.Build( );
        Assert.Equal( before, s.Scene );
        Assert.Equal( undo, s.UndoCount );
        Assert.Equal( tools, s.Session.Tools );
        if ( editing )
        {
            Assert.Equal( 900, Assert.IsType<TextShape>( s.App.Widgets.TypedShape ).TextStyle.Weight );
        }
        else
        {
            Assert.All( s.App.State.Preview!.Shapes.OfType<TextShape>( ), shape => Assert.Equal( 900, shape.TextStyle.Weight ) );
        }

        s.Key( commit ? TestKeys.Enter : TestKeys.Escape );
        if ( !commit )
        {
            Assert.Contains( "palette", s.Surfaces );
            s.Key( TestKeys.Escape );
        }

        Assert.DoesNotContain( "palette", s.Surfaces );
        if ( editing )
        {
            Assert.Equal( commit ? 900 : 400, Assert.IsType<TextShape>( s.App.Widgets.TypedShape ).TextStyle.Weight );
            Assert.Equal( before, s.Scene );
            Assert.Equal( undo, s.UndoCount );
            if ( !commit )
            {
                Assert.Equal( draft, s.App.Widgets.TypedShape );
            }
        }
        else
        {
            Assert.All( s.Scene.Shapes.OfType<TextShape>( ), shape => Assert.Equal( commit ? 900 : 400, shape.TextStyle.Weight ) );
            Assert.Equal( undo + (commit ? 1 : 0), s.UndoCount );
        }

        Assert.Equal( commit ? 900 : 400, s.Session.Tools.Text.Weight );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheSharedFontPalettePreviewAlsoReachesTheEditedBox( bool commit )
    {
        var s = TextFormattingCommandTests.Start( );
        s.App.ConfigureFonts( new( [] ) );
        TextFormattingCommandTests.BeginText( s, 300 );
        s.Text( "draft" );
        var original = s.App.Widgets.TypedShape;
        s.Command( PaletteCommandNames.Font ).Key( TestKeys.End ).Advance( 80 );
        var family = Assert.IsType<TextShape>( s.App.Widgets.TypedShape ).TextStyle.Family;
        Assert.NotEqual( "Sans", family );
        Assert.Equal( "Sans", s.Session.Tools.Text.Family );
        Assert.Equal( 0, s.UndoCount );
        s.Key( commit ? TestKeys.Enter : TestKeys.Escape );
        Assert.Equal( commit ? family : "Sans", s.Session.Tools.Text.Family );
        Assert.Equal( commit ? family : "Sans", Assert.IsType<TextShape>( s.App.Widgets.TypedShape ).TextStyle.Family );
        if ( !commit )
        {
            Assert.Equal( original, s.App.Widgets.TypedShape );
        }
    }

    [Fact]
    public void NewTextWeightPreviewIsReversibleAndCommitSetsTheNextBox( )
    {
        var s = TextFormattingCommandTests.Start( ).Command( PaletteCommandNames.TextWeight ).Key( TestKeys.End );
        s.App.Build( );
        Assert.Equal( 900, s.App.State.PreviewTools!.Text.Weight );
        Assert.Equal( 400, s.Session.Tools.Text.Weight );
        s.Key( TestKeys.Escape );
        Assert.Null( s.App.State.PreviewTools );
        s.Command( PaletteCommandNames.TextWeight ).Key( TestKeys.End ).Key( TestKeys.Enter );
        TextFormattingCommandTests.BeginText( s, 300 );
        s.Text( "new" ).Key( TestKeys.Enter );
        Assert.Equal( 900, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).TextStyle.Weight );
    }

    [Theory]
    [InlineData( "Bold", "Not bold", 700, false, false )]
    [InlineData( "Italic", "Not italic", 400, true, false )]
    [InlineData( "Turn on text halo", "Turn off text halo", 400, false, true )]
    public void PaletteTogglesApplyAndOfferTheirOffLabels( string on, string off, int weight, bool italic, bool halo )
    {
        var s = TextFormattingCommandTests.Start( ).Command( CommandNames.OpenCommandPalette ).Text( on );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKind.Command } row && row.Label == on );
        s.Key( TestKeys.Enter );
        Assert.Equal( weight, s.Session.Tools.Text.Weight );
        Assert.Equal( italic, s.Session.Tools.Text.Italic );
        Assert.Equal( halo, s.Session.Tools.Text.Halo );
        s.Command( CommandNames.OpenCommandPalette ).Text( off );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual row && row.Label == off );
        s.Key( TestKeys.Enter );
        Assert.Equal( 400, s.Session.Tools.Text.Weight );
        Assert.False( s.Session.Tools.Text.Italic );
        Assert.False( s.Session.Tools.Text.Halo );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void HelpAndQuickHelpDescribeTypingShortcutsAndWholeBoxStyling( bool quick )
    {
        var s = TextFormattingCommandTests.Start( ).Command( quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp );
        var rows = s.App.Build( ).Select( node => node.Payload ).OfType<WidgetVisual>( ).ToArray( );

        Assert.Contains( rows, row => row.Label == "Ctrl+B / Ctrl+I while typing" && row.Detail == "Bold / italic" );
        Assert.Contains( rows, row => row.Detail == "Style applies to the whole text box." );
    }

    private static string[] WeightNames( bool chinese )
    {
        if ( chinese )
        {
            return ["细体", "常规", "中等", "半粗体", "粗体", "特粗体"];
        }

        return ["Light", "Regular", "Medium", "Semibold", "Bold", "Black"];
    }

    private static WidgetVisual[] Rows( Scenario s ) => s.App.Build( )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Where( row => row.Decoration is TextWeightVisual )
        .ToArray( );
}
