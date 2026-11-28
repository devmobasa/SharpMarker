using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DocumentDecisionTests
{
    [Theory]
    [InlineData( "Keep" )]
    [InlineData( "Clear" )]
    public void RestoredDrawingsWaitForTheChoiceAndClearCanBeUndone( string choice )
    {
        var s = Scenario
            .StartCanvas( )
            .Press( 300, 300 )
            .Move( 350, 350 )
            .Release( );
        Assert.True( s.App.AnnounceRestoredDrawings( ) );

        Assert.Contains( "Keep", s.DisplayText( ), StringComparison.Ordinal );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Clear", Destructive: true } );
        Assert.DoesNotContain( "restored", s.Surfaces );
        s.Advance( 60000 );
        Click( s, choice );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
        if ( choice == "Clear" )
        {
            Assert.Empty( s.Scene.Shapes );
            s.Command( CommandNames.Undo );
        }

        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void TheRestoredCardEndsWhenItsPageChanges( )
    {
        var s = Scenario
            .StartCanvas( )
            .Press( 300, 300 )
            .Move( 350, 350 )
            .Release( );
        s.App.AnnounceRestoredDrawings( );
        s.Command( CommandNames.NewScene );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
    }

    [Fact]
    public void ARefusedClearLeavesTheRestoredDrawingChoiceAvailable( )
    {
        var drawn = Scenario
            .StartCanvas( )
            .Press( 300, 300 )
            .Move( 350, 350 )
            .Release( );
        var locked = drawn.Scene.Shapes[0] with { Locked = true };
        var page = drawn.Scene with { Shapes = [locked] };
        var session = drawn.Session with { Document = drawn.Session.Document with { Scenes = [page] } };
        var s = Scenario.StartCanvas( session: session );
        Assert.True( s.App.AnnounceRestoredDrawings( ) );
        Click( s, "Clear" );

        Assert.Single( s.Scene.Shapes );
        Assert.Contains( "recoveries", s.Surfaces );
    }

    [Fact]
    public void MissingChineseFontsOfferTheLanguageFieldAndEndWithEnglish( )
    {
        var s = Scenario.Start( );
        s.App.ApplyConfiguration( s.App.State.Config, UiText.SimplifiedChinese );
        s.App.ReportInterfaceFontCoverage( _ => false );

        Assert.Contains( "CJK", s.DisplayText( ), StringComparison.Ordinal );
        Assert.Contains( "--doctor", s.DisplayText( ), StringComparison.Ordinal );
        Assert.Contains( "recoveries", s.Surfaces );
        Click( s, UiText.SimplifiedChinese.Feedback.Settings );
        var launch = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( "ui", launch.Section );
        Assert.Equal( "ui.language", launch.Field?.ToString( ) );
        Assert.Contains( "recoveries", s.Surfaces );

        s.App.ApplyConfiguration( s.App.State.Config, UiText.English );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
    }

    [Fact]
    public void APageOverTheShapeLimitShowsTheCountAndTheExactSetting( )
    {
        var drawn = Scenario.StartCanvas( );
        for ( var index = 0; index < 3; index++ )
        {
            drawn
                .Press( 300, 100 + index * 30 )
                .Move( 350, 120 + index * 30 )
                .Release( );
        }

        var overfull = drawn.Scene.Name;
        drawn.Command( CommandNames.NewScene );
        var config = new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } };
        var app = new InteractionController( config, new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ), drawn.Session );
        app.ObserveSessionLimits( );
        app.Handle( new Tick( 0 ) );
        var message = Text( app );

        Assert.Contains( "3", message, StringComparison.Ordinal );
        Assert.Contains( "1", message, StringComparison.Ordinal );
        Assert.Contains( overfull, message, StringComparison.Ordinal );
        Assert.Equal( drawn.Scene.Id, app.State.Scene.Id );
        Assert.Contains( app.State.Surfaces.Items, surface => surface.Id.Value == "recoveries" );
        var result = Click( app, "Settings" );
        var launch = Assert.Single( result.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( "session", launch.Section );
        Assert.Equal( "session.maxShapesPerPage", launch.Field?.ToString( ) );

        app.ApplyConfiguration( config with { Session = config.Session with { MaxShapesPerPage = 3 } } );

        Assert.DoesNotContain( app.State.Surfaces.Items, surface => surface.Id.Value == "recoveries" );
    }

    internal static void Click( Scenario s, string label )
    {
        var labels = s.App.Build( )
            .Where( node => node.Payload is WidgetVisual { Kind: WidgetKinds.ActionButton or WidgetKinds.Command } )
            .Select( node => (( WidgetVisual ) node.Payload).Label );
        Assert.Contains( label, labels );
        var node = s.App
            .Build( )
            .Single( node => node.Payload is WidgetVisual visual && visual.Label == label );
        var point = node.Bounds.Center + node.Offset;
        s
            .Press( point.X, point.Y )
            .Release( );
    }

    internal static Outcome Click( InteractionController app, string label )
    {
        var node = app
            .Build( )
            .Single( node => node.Payload is WidgetVisual { Kind: WidgetKinds.ActionButton } visual && visual.Label == label );
        var point = node.Bounds.Center + node.Offset;
        app.Handle( new PointerButton( 0, point, MouseButton.Left, true, Modifiers.None ) );

        return app.Handle( new PointerButton( 0, point, MouseButton.Left, false, Modifiers.None ) );
    }

    private static string Text( InteractionController app ) => string.Join( " ", app.Build( )
        .Where( node => node.Payload is WidgetVisual )
        .Select( node => (( WidgetVisual ) node.Payload).Label ) );
}
