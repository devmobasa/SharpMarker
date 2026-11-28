using System.Globalization;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Panels speak in plain words, and the review screen's buttons look and act like buttons.</summary>
public sealed class PlainWordsTests
{
    [Fact]
    public void TheSessionsSummaryCountsScenesInWordsAndShowsLocalTimeAndImageSize( )
    {
        var saved = new DateTimeOffset( 2026, 10, 8, 11, 31, 58,
            TimeSpan.Zero );

        var local = saved
            .ToLocalTime( )
            .ToString( "d MMM, HH:mm", CultureInfo.InvariantCulture );

        Assert.Equal( "1 page · not saved yet", Info( 1, new( "Notes" ) ) );
        Assert.Equal( $"2 pages · saved {local} · 500 KiB of images", Info( 2, new( "Notes", saved, 500 * 1024 ) ) );
        Assert.Equal( $"3 pages · saved {local} · 1.5 MB of images", Info( 3, new( "Notes", saved, 3 * 512 * 1024 ) ) );
    }

    [Fact]
    public void EachPageCardShowsAPictureOfItsPageAboveItsName( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        s.App.SettleVisualTransitions( );
        var pictures = s
            .App.Build( )
            .Where( node => node.Payload is SceneThumbnailVisual )
            .ToArray( );

        Assert.Equal( s.Session.Document.Scenes.Select( scene => scene.Id ), pictures.Select( node => (( SceneThumbnailVisual ) node.Payload).Scene.Id ) );
        var cards = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.BoardsCard )
            .Take( pictures.Length )
            .ToArray( );

        Assert.All( pictures.Zip( cards ),
            pair => Assert.True( pair.Second.Bounds.Contains( pair.First.Bounds.Center ) && pair.First.Bounds.Bottom < pair.Second.Bounds.Bottom - 16 ) );
    }

    private static string Info( int scenes, SessionPanelInfo info )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        for ( var scene = 1; scene < scenes; scene++ )
        {
            s.Command( CommandNames.NewScene );
        }

        s.App.ConfigureSessions( info );
        s.Command( CommandNames.OpenSessionPanel );

        return Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "sessions:info" )
                .Payload ).Label;
    }

    [Fact]
    public void ReviewButtonsAreRaisedWithCopyAsThePrimaryAndTheStatusPillStepsAside( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == TestNodeNames.Status );

        s.Command( CommandNames.ReviewCanvasPng );
        var review = s
            .Effects.OfType<StartReviewPreparation>( )
            .Last( );

        s.Complete( review, new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 400, 300, new DiagnosticWorkerNotice( "Canvas" ) ) );

        var buttons = new[] { "reset", "copy", "save", "close" }
            .Select( name => Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "review:" + name )
                .Payload ) )
            .ToArray( );

        Assert.All( buttons, button => Assert.Equal( Widgets.WidgetLook.Pill, button.Look ) );
        Assert.Equal( [false, true, false, false], buttons.Select( button => button.Checked == true ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == TestNodeNames.Status );
    }
}
