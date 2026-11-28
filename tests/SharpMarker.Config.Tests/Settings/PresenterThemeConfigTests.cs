using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

/// <summary>
/// Wayscriber's presenter_mode options as <c>overlay.presenter…</c>, and its ui theme and reduced_motion as <c>ui.theme</c> and
/// <c>ui.reducedMotion</c>.
/// </summary>
public sealed class PresenterThemeConfigTests
{
    [Fact]
    public void DefaultsKeepPresenterModeAsItWasAndTheChromeDarkAndMoving( )
    {
        var presenter = new PresentationConfig( ).Normalize( );
        var ui = new UiConfig( ).Normalize( );

        Assert.True( presenter.PresenterHideStatusBar );
        Assert.True( presenter.PresenterHideToolbar );
        Assert.True( presenter.PresenterHideToolPreview );
        Assert.Equal( PresenterToolbar.Hidden, presenter.PresenterToolbarMode );
        Assert.True( presenter.PresenterCloseHelp );
        Assert.True( presenter.PresenterClickHighlights );
        Assert.False( presenter.PresenterInputHud );
        Assert.Equal( PresenterToolBehavior.Keep, presenter.PresenterToolBehavior );
        Assert.True( presenter.PresenterNotice );
        Assert.Equal( UiTheme.Auto, ui.Theme );
        Assert.Equal( ReducedMotion.Auto, ui.ReducedMotion );
        Assert.False( ui.LightChrome );
        Assert.False( ui.MotionReduced );
    }

    [Fact]
    public void OutOfRangeChoicesFallBackToTheirDefaults( )
    {
        var presenter = new PresentationConfig { PresenterToolbarMode = ( PresenterToolbar ) 9, PresenterToolBehavior = ( PresenterToolBehavior ) 9 }
            .Normalize( );
        var ui = new UiConfig { Theme = ( UiTheme ) 9, ReducedMotion = ( ReducedMotion ) 9 }.Normalize( );

        Assert.Equal( PresenterToolbar.Hidden, presenter.PresenterToolbarMode );
        Assert.Equal( PresenterToolBehavior.Keep, presenter.PresenterToolBehavior );
        Assert.Equal( UiTheme.Auto, ui.Theme );
        Assert.Equal( ReducedMotion.Auto, ui.ReducedMotion );
    }

    [Theory]
    [InlineData( "dark", UiTheme.Dark, false )]
    [InlineData( "light", UiTheme.Light, true )]
    [InlineData( "auto", UiTheme.Auto, false )]
    public void OnlyTheLightThemeLightensTheChrome( string written, UiTheme theme, bool light )
    {
        var loaded = Load( "{\"ui\":{\"theme\":\"" + written + "\"}}" );

        Assert.Equal( theme, loaded.Ui.Theme );
        Assert.Equal( light, loaded.Ui.LightChrome );
    }

    [Fact]
    public void AuthoredOptionsRoundTripThroughTheStoreInTheirWrittenForms( )
    {
        const string written = """
                               {"ui":{"theme":"light","reducedMotion":"on"},
                                "overlay":{"presenterHideStatusBar":false,"presenterHideToolbar":true,"presenterToolbarMode":"Micro","presenterCloseHelp":false,
                                           "presenterHideToolPreview":false,
                                           "presenterClickHighlights":false,"presenterInputHud":true,"presenterToolBehavior":"LaserLocked","presenterNotice":false}}
                               """;

        var root = Directory.CreateTempSubdirectory( "sm-presenter-theme-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, written );

            var loaded = store.Load( );
            Assert.Empty( loaded.Issues );
            Assert.True( loaded.Config.Ui.MotionReduced );
            Assert.True( store.Save( loaded.Config ).Success );

            var saved = JsonNode.Parse( File.ReadAllText( paths.Config ) )!;
            Assert.Equal( "light", saved["ui"]!["theme"]!.GetValue<string>( ) );
            Assert.Equal( "on", saved["ui"]!["reducedMotion"]!.GetValue<string>( ) );
            var presenter = saved["overlay"]!;
            Assert.False( presenter["presenterHideStatusBar"]!.GetValue<bool>( ) );
            Assert.Equal( "Micro", presenter["presenterToolbarMode"]!.GetValue<string>( ) );
            Assert.False( loaded.Config.Overlay.PresenterHideToolPreview );
            Assert.False( presenter["presenterHideToolPreview"]!.GetValue<bool>( ) );
            Assert.False( presenter["presenterCloseHelp"]!.GetValue<bool>( ) );
            Assert.False( presenter["presenterClickHighlights"]!.GetValue<bool>( ) );
            Assert.True( presenter["presenterInputHud"]!.GetValue<bool>( ) );
            Assert.Equal( "LaserLocked", presenter["presenterToolBehavior"]!.GetValue<string>( ) );
            Assert.False( presenter["presenterNotice"]!.GetValue<bool>( ) );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    [Fact]
    public void AnUnknownThemeIsAnIssueAndKeepsTheDefault( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-presenter-theme-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, """{"ui":{"theme":"sepia","reducedMotion":"on"}}""" );

            var loaded = store.Load( );

            Assert.NotEmpty( loaded.Issues );
            Assert.Equal( UiTheme.Auto, loaded.Config.Ui.Theme );
            Assert.Equal( ReducedMotion.On, loaded.Config.Ui.ReducedMotion );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    private static AppConfig Load( string json )
    {
        var root = Directory.CreateTempSubdirectory( "sm-presenter-theme-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, json );
            var loaded = new ConfigurationStore( paths ).Load( );
            Assert.Empty( loaded.Issues );

            return loaded.Config;
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }
}
