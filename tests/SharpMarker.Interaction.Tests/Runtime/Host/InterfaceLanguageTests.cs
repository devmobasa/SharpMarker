using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class InterfaceLanguageTests
{
    [Fact]
    public void RuntimeTextIsIndependentAndReloadRetainsCompletedNotices( )
    {
        var english = Scenario.Start( );
        var pseudo = Scenario.Start( uiText: PseudoLocale.Text );
        Assert.Equal( "Undo", english.App.Commands.Get( CommandNames.Undo ).Label );
        Assert.Equal( "[!! Undo !!]", pseudo.App.Commands.Get( CommandNames.Undo ).Label );
        english.App.Tell( "Saved drawing" );
        english.App.ApplyConfiguration( english.App.State.Config, PseudoLocale.Text );
        Assert.Equal( "Saved drawing", english.App.State.Notices.Text );
        Assert.Equal( "[!! Undo !!]", english.App.Commands.Get( CommandNames.Undo ).Label );
        Assert.Equal( "qps-ploc", pseudo.App.UiText.Language );
        english.App.ApplyConfiguration( english.App.State.Config, UiText.English );
        Assert.Equal( "Undo", english.App.Commands.Get( CommandNames.Undo ).Label );
        Assert.Equal( "[!! Undo !!]", pseudo.App.Commands.Get( CommandNames.Undo ).Label );
    }

    [Fact]
    public void EveryCommandIdentityHasOneCaptionAndEnglishSpecificationsStayCanonical( )
    {
        var expected = CommandSpecifications.All.Select( command => command.Id ).OrderBy( id => id.Value, StringComparer.Ordinal );
        var actual = EnglishCommandText.Instance.Entries.Keys.OrderBy( id => id.Value, StringComparer.Ordinal );
        Assert.Equal( expected, actual );
        Assert.Equal( Enum.GetValues<SharpMarker.Domain.Tool>( ).Order( ), UiText.English.Labels.Tools.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<EraserMode>( ).Order( ), UiText.English.Labels.Erasers.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<SharpMarker.Domain.PaperKind>( ).Order( ), UiText.English.Labels.Papers.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<PresentationMode>( ).Order( ), UiText.English.Labels.Presentations.Keys.Order( ) );
        Assert.Equal( new[] { "tool", "selection", "background", "present", "zoom", "scenes", "insert", "share", "session", "new-board",
             "move-page", "copy-page", "view", "record" }.Order( ),
            UiText.English.Menus.Panes.Keys.Order( ) );
        var pseudo = Scenario.Start( uiText: PseudoLocale.Text );
        Assert.Equal( "Undo", CommandSpecifications.All.Single( command => command.Name == CommandNames.Undo ).Label );
        Assert.Equal( "[!! Undo !!]", pseudo.App.Commands.Get( CommandNames.Undo ).Label );
    }

    [Theory]
    [InlineData( CommandNames.OpenCommandPalette, TestSurfaceNames.Palette )]
    [InlineData( CommandNames.ToggleHelp, TestSurfaceNames.Help )]
    public void OpenCommandPanelsRetainTheirQueryAndOwnerWhileTheirRowsRefresh( string command, string id )
    {
        var s = Scenario.Start( );
        s.Command( command ).Text( "Undo" );
        var panel = s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == id );
        Assert.Equal( "Undo", panel.TextInput!.Text );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.Same( panel, s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == id ) );
        Assert.Equal( "Undo", panel.TextInput!.Text );
        Assert.Contains( "[!! Undo !!]", s.DisplayText( ) );
    }

    [Fact]
    public void ReloadCancelsACapturedMenuAndReopeningUsesNewText( )
    {
        var s = Scenario.Start( );
        s.Press( 400, 300, button: MouseButton.Right ).Release( button: MouseButton.Right );
        var menu = s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == TestSurfaceNames.Menu );
        var tool = s.App.Build( ).First( node => node.Payload is WidgetVisual { Label: "Tool" } ).Bounds.Center;
        s.Press( tool.X, tool.Y );
        Assert.NotNull( s.App.Router.Captured );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.Null( s.App.Router.Captured );
        Assert.DoesNotContain( menu, s.App.State.Surfaces.Items );
        s.Release( );
        s.Press( 400, 300, button: MouseButton.Right ).Release( button: MouseButton.Right );
        Assert.Contains( "[!! Tool !!]", s.DisplayText( ) );
    }

    [Fact]
    public void ReloadCancelsTheRadialPreviewBeforeClosingItsMenu( )
    {
        var s = Scenario
            .Start( )
            .Move( 400, 300 )
            .Command( CommandNames.ToggleRadialMenu );

        var width = s.Session.Tools.StyleFor( SharpMarker.Domain.Tool.Pen ).Width;
        s
            .Press( 400, 116 )
            .Move( 584, 300 );

        Assert.NotNull( s.App.Router.Captured );
        var preview = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<RadialMenuVisual>( )
            .Single( );

        Assert.True( preview.Size!.Dragging );
        Assert.True( preview.Size.Fraction > 0.8f );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.Null( s.App.Router.Captured );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Equal( width, s.Session.Tools.StyleFor( SharpMarker.Domain.Tool.Pen ).Width );
        s
            .Release( )
            .Move( 400, 300 )
            .Command( CommandNames.ToggleRadialMenu );

        Assert.Contains( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Contains( s.App.Build( ), node => node.Payload is RadialMenuVisual && node.Language == "qps-ploc" );
    }

    [Fact]
    public void ReloadCancelsAPopupPressWithoutExecutingItsOldRow( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        var overflow = s.App.Build( ).Single( node => node.Key.Owner == "toolbar:overflow" ).Bounds.Center;
        s
            .Press( overflow.X, overflow.Y )
            .Release( );

        var row = s.App.Build( ).Single( node => node.Key.Owner == "toolbar-popup:input.open-command-palette" ).Bounds.Center;
        s.Press( row.X, row.Y );
        Assert.NotNull( s.App.Router.Captured );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.Null( s.App.Router.Captured );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        s.Release( );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        s
            .Press( overflow.X, overflow.Y )
            .Release( );

        Assert.Contains( "[!! Opën commånd pålëttë… !!]", s.DisplayText( ) );
    }

    [Fact]
    public void ChromeNodesChangeLanguageWhileTheDocumentPathKeepsNoHint( )
    {
        var s = Scenario.Start( );
        var english = s.App.Build( );
        Assert.Contains( english, node => node.Key.Layer == NodeLayer.Chrome && node.Language == "en" );
        var englishPen = english.Single( node => node.Key.Owner == TestNodeNames.ToolbarPen );
        Assert.Equal( "Pen tool", Assert.IsType<WidgetVisual>( englishPen.Payload ).Label );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        var pseudo = s.App.Build( );
        var pseudoPen = pseudo.Single( node => node.Key == englishPen.Key );
        Assert.Equal( "[!! Pën tool !!]", Assert.IsType<WidgetVisual>( pseudoPen.Payload ).Label );
        Assert.All( pseudo.Where( node => node.Key.Layer >= NodeLayer.Chrome ), node => Assert.Equal( "qps-ploc", node.Language ) );
        Assert.All( pseudo.Where( node => node.Key.Layer < NodeLayer.Chrome ), node => Assert.Null( node.Language ) );
        var status = pseudo.Select( node => node.Payload ).OfType<StatusVisual>( ).Single( );
        Assert.Contains( "[!! Hëlp !!]", status.Text );
    }

    [Fact]
    public void ReloadCancelsAnUnconfirmedSwatchEditInsteadOfKeepingIt( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        var before = s.App.State.StyleLibrary.Palettes;
        var swatch = s.App.Build( ).Single( node => node.Key.Owner == "toolbar:swatch:2" ).Bounds.Center;
        s
            .Press( swatch.X, swatch.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right )
            .Text( "#123456" );

        Assert.NotEqual( before, s.App.State.StyleLibrary.Palettes );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Equal( before, s.App.State.StyleLibrary.Palettes );
    }

    [Fact]
    public void ANoticeKeptAcrossALanguageChangeIsPlacedWithTheNewLanguage( )
    {
        var changed = Noticed( UiText.English );
        var english = StatusWidth( changed );
        changed.ApplyConfiguration( changed.State.Config, PseudoLocale.Text );
        Assert.Equal( StatusWidth( Noticed( PseudoLocale.Text ) ), StatusWidth( changed ) );
        Assert.NotEqual( english, StatusWidth( changed ) );
    }

    private static InteractionController Noticed( UiText text )
    {
        var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), new LanguageWidths( ), new( 800, 600 ), uiText: text );
        app.Execute( CommandNames.ToggleStatusBar );
        app.Tell( "Saved drawing" );

        return app;
    }

    private static float StatusWidth( InteractionController app ) => app.Build( ).Single( node => node.Payload is StatusVisual ).Bounds.Width;

    /// <summary>Twice as wide under the test locale, so a layout kept from another language shows.</summary>
    private sealed class LanguageWidths : SharpMarker.Domain.ITextLayoutEngine
    {
        private readonly TestTextLayout _cells = new( );

        public SharpMarker.Domain.TextLayout Layout( string text, SharpMarker.Domain.TextStyle style, float? wrapWidth, string? language = null )
        {
            var layout = _cells.Layout( text, style, wrapWidth, language );

            return language == PseudoLocale.Text.Language ? layout with { Size = new( layout.Size.Width * 2, layout.Size.Height ) } : layout;
        }
    }
}
