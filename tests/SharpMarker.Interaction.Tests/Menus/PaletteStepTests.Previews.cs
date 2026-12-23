using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class PaletteStepTests
{
    [Fact]
    public void TheCurrentFontCheckUsesTheCataloguesCaseInsensitiveFamilyIdentity( )
    {
        var s = Ready( );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { FontFamily = "sAnS" } } );
        s.Command( PaletteCommandNames.Font );
        Assert.Equal( "Sans", Focused( s ).Label );
        Assert.True( Focused( s ).Checked );
    }

    [Fact]
    public void FontArrowsCoalesceUntilEightyMillisecondsAfterTheLastChoice( )
    {
        var s = Step( PaletteCommandNames.Font );
        var session = s.Session;
        var original = s.Session.Tools.Text.Family;
        s
            .Key( TestKeys.Home )
            .Key( TestKeys.Down )
            .Advance( 60 )
            .Key( TestKeys.Down )
            .Advance( 79 );

        Assert.Null( s.App.State.PreviewTools );
        s.Advance( 1 );
        Assert.Equal( Focused( s ).Label, s.App.State.PreviewTools!.Text.Family );
        Assert.Same( session, s.Session );
        s.Key( TestKeys.Escape );
        Assert.Null( s.App.State.PreviewTools );
        Assert.Equal( original, s.Session.Tools.Text.Family );
    }

    /// <summary>
    /// A font preview a key scheduled still applies when the pointer then crosses the palette away from its rows and leaves the overlay:
    /// leaving ends only a preview the pointer started.
    /// </summary>
    [Fact]
    public void LeavingThePaletteKeepsAFontPreviewAKeyScheduled( )
    {
        var s = Step( PaletteCommandNames.Font );
        s
            .Key( TestKeys.Home )
            .Key( TestKeys.Down );

        var query = s
            .App.Build( )
            .Single( node => node.Key.Owner == "palette:query" ).Bounds.Center;

        s
            .Move( query.X, query.Y )
            .Send( new PointerLeft( s.App.State.Clock.Timestamp ) )
            .Advance( 80 );

        Assert.Equal( Focused( s ).Label, s.App.State.PreviewTools?.Text.Family );
    }

    [Fact]
    public void ASelectedTextFontPreviewsWithoutAnUndoAndConfirmsWithOne( )
    {
        var s = Ready( )
            .Command( CommandNames.EnterTextMode )
            .Press( 100, 300 )
            .Release( )
            .Text( "Lesson" )
            .Key( TestKeys.Escape );

        s
            .Command( CommandNames.EnterSelectMode )
            .Press( 110, 305 )
            .Release( );
        Assert.Single( s.App.State.Selection );
        var before = s.Session;
        var depth = s.UndoCount;
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Font…" )
            .Key( TestKeys.Enter )
            .Key( TestKeys.Home )
            .Advance( 80 );

        var expected = Focused( s ).Label;
        Assert.Equal( expected, Assert.IsType<TextShape>( s.App.State.Preview!.Shapes[0] ).TextStyle.Family );
        Assert.Same( before, s.Session );
        s.Key( TestKeys.Enter );
        Assert.Equal( expected, Assert.IsType<TextShape>( s.Scene.Shapes[0] ).TextStyle.Family );
        Assert.Equal( depth + 1, s.UndoCount );
    }

    [Fact]
    public void NamedPresetPreviewRestoresAndTheSelectedShapesCommitTogether( )
    {
        var s = Selected( );
        var session = s.Session;
        var depth = s.UndoCount;
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Apply preset…" )
            .Key( TestKeys.Enter )
            .Key( TestKeys.Home )
            .Key( TestKeys.Down );

        Assert.NotNull( s.App.State.Preview );
        Assert.Same( session, s.Session );
        s.Key( TestKeys.Escape );
        Assert.Null( s.App.State.Preview );
        Assert.Same( session, s.Session );
        s.Key( TestKeys.Escape );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Apply preset…" )
            .Key( TestKeys.Enter )
            .Text( "Lecture ink" )
            .Key( TestKeys.Enter );

        Assert.Equal( "#FF8000", s.Scene.Shapes[0].Style.Stroke.ToHex( ) );
        Assert.Equal( depth + 1, s.UndoCount );
    }

    [Fact]
    public void ProfilePreviewRecoloursTheDrawingAndCancelsWithoutChangingTheActiveProfile( )
    {
        var s = Step( PaletteCommandNames.Profile );
        var session = s.Session;
        var config = s.App.State.Config;
        var colors = s.App.Colors;
        s.Key( TestKeys.Down );
        Assert.NotSame( colors, s.App.Colors );
        Assert.Equal( "normal", s.App.State.RenderProfileId );
        Assert.Same( config, s.App.State.Config );
        s.Key( TestKeys.Escape );
        Assert.Same( colors, s.App.Colors );
        Assert.Same( session, s.Session );
        Assert.Empty( s.Effects );
    }

    [Theory]
    [InlineData( PaletteCommandNames.Board )]
    [InlineData( PaletteCommandNames.Page )]
    [InlineData( PaletteCommandNames.Template )]
    public void NavigationPreviewsShowSceneThumbnailsAndNeverNavigateUntilConfirmation( string command )
    {
        var s = Step( command );
        var session = s.Session;
        s.Key( TestKeys.End );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "palette:thumbnail" && node.Payload is SceneThumbnailVisual );
        Assert.Same( session, s.Session );
        s.Key( TestKeys.Escape );
        Assert.Same( session, s.Session );
    }

    [Fact]
    public void MissingSessionsStayGreyWithTheReasonAndCannotOpen( )
    {
        var s = Ready( );
        s.App.ConfigureSessions( new( "Current", Recent: [new( "Gone lesson", "gone", Missing: true )], FileOperationsAvailable: true ) );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Gone lesson" );
        Assert.False( Focused( s ).Enabled );
        Assert.NotEmpty( Focused( s ).Detail! );
        s.Key( TestKeys.Enter );
        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Empty( s.Effects.OfType<SessionFileRequest>( ) );
    }

    [Fact]
    public void PresenterLockRefusesSlotPreviewsAndConfirmation( )
    {
        var s = Ready( );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { PresenterToolBehavior = PresenterToolBehavior.LaserLocked } } );
        s.Command( CommandNames.TogglePresenterMode );
        var session = s.Session;
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Apply preset…" )
            .Key( TestKeys.Enter )
            .Text( "preset 1" );

        var slot = Focused( s );
        Assert.False( slot.Enabled );
        Assert.Contains( "Presenter", slot.Detail!, StringComparison.Ordinal );
        s.Key( TestKeys.Enter );
        Assert.Null( s.App.State.PreviewTools );
        Assert.Same( session, s.Session );
    }

    [Fact]
    public void EmptySlotsStayUnavailableAndEnterDoesNotCloseTheStep( )
    {
        var s = Step( PaletteCommandNames.Preset )
            .Text( "preset 2" );
        Assert.False( Focused( s ).Enabled );
        Assert.NotEmpty( Focused( s ).Detail! );
        s.Key( TestKeys.Enter );
        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Null( s.App.State.PreviewTools );
    }

    [Fact]
    public void DisabledToolbarLayoutsUseTheNormalRefusalBeforePreview( )
    {
        var s = Ready( );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Toolbar = config.Toolbar with { Enabled = false } } );
        s.Command( PaletteCommandNames.Layout );
        Assert.False( Focused( s ).Enabled );
        Assert.NotEmpty( Focused( s ).Detail! );
        s.Key( TestKeys.End );
        Assert.Equal( ToolbarLayout.Regular, s.App.State.Toolbar.Layout );
        s.Key( TestKeys.Enter );
        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
    }

    [Fact]
    public void TheSessionStepStartsOnTheCurrentSessionWithoutReopeningItsFile( )
    {
        var s = Step( PaletteCommandNames.Session );
        Assert.Equal( "Current", Focused( s ).Label );
        Assert.True( Focused( s ).Checked );
        s.Key( TestKeys.Enter );
        Assert.Empty( s.Effects.OfType<SessionFileRequest>( ) );
    }

    [Fact]
    public void AFontCatalogueArrivingDuringAStepRefreshesItsSearchResults( )
    {
        var s = Step( PaletteCommandNames.Font )
            .Text( "Later Face" );
        Assert.DoesNotContain( Rows( s ), row => row.Label == "Later Face" );
        s.App.ConfigureFonts( new( [new( "Later Face" )] ) );
        Assert.Equal( "Later Face", Focused( s ).Label );
        s.Key( TestKeys.Enter );
        Assert.Equal( "Later Face", s.Session.Tools.Text.Family );
    }

    /// <summary>The wheel moves the focus off a previewed font; the font it brings into focus is previewed in its place.</summary>
    [Fact]
    public void WheelScrollingPreviewsTheFontItBringsIntoFocus( )
    {
        var s = Step( PaletteCommandNames.Font );
        var fonts = Enumerable.Range( 1, 40 ).Select( index => new FontFamily( "Font" + index.ToString( "00", CultureInfo.InvariantCulture ) ) );
        s.App.ConfigureFonts( new( fonts ) );

        // The focus stays on the current font, which is now near the end, and the wheel needs rows below it.
        s
            .Key( TestKeys.Home )
            .Key( TestKeys.Down )
            .Advance( 200 );

        var before = Focused( s ).Label;
        Assert.Equal( before, s.App.State.PreviewTools?.Text.Family );

        s
            .Scroll( -20 )
            .Advance( 200 );

        var focused = Focused( s ).Label;
        Assert.NotEqual( before, focused );
        Assert.Equal( focused, s.App.State.PreviewTools?.Text.Family );
    }

    [Fact]
    public void ChineseQueriesAndEnglishAliasesFindTheSameSettingsStep( )
    {
        var s = Ready( );
        s.App.ApplyConfiguration( s.App.State.Config, UiText.SimplifiedChinese );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "界面主题" )
            .Key( TestKeys.Enter );

        Assert.Equal( "界面主题", Chip( s )!.Label );
        s.Text( "Light" );
        Assert.Equal( "浅色", Focused( s ).Label );
        s.Key( TestKeys.Enter );
        Assert.True( s.App.LightChrome );
    }
}
