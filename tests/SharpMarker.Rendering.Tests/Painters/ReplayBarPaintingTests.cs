using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The replay bar's timeline tells the range from the rest of the track, and shows on any page.</summary>
public sealed class ReplayBarPaintingTests
{
    private const int Width = 1280;

    private const int Height = 720;

    [Fact]
    public void TheRangeStandsOutFromTheRestOfTheTrack( )
    {
        var s = Drawn( ).Command( CommandNames.ExportReplayGif );
        Drag( s, 0, 0.25f );
        Drag( s, 1, 0.75f );

        var line = Line( s );
        using var frame = Frame( s, "replay-bar.png" );
        var before = frame.GetPixel( ( int ) (line.Left + line.Width * 0.1f), ( int ) line.Center.Y );
        var inside = frame.GetPixel( ( int ) (line.Left + line.Width * 0.4f), ( int ) line.Center.Y );
        var after = frame.GetPixel( ( int ) (line.Left + line.Width * 0.9f), ( int ) line.Center.Y );

        Assert.Equal( before, after );
        Assert.NotEqual( before, inside );
    }

    /// <summary>A mark shows as a flag above the track, which a drag of the handles leaves where it is.</summary>
    [Fact]
    public void AMarkFliesAFlagOnTheTimeline( )
    {
        var plain = Drawn( ).Command( CommandNames.ReplayDrawing ).Key( TestKeys.Home );
        var marked = Drawn( ).Command( CommandNames.MarkReplayStart );
        for ( var index = 0; index < 4; index++ )
        {
            marked.Press( 200, 500 + index * 8 ).Move( 900, 500 + index * 8 ).Release( );
        }

        marked.Command( CommandNames.ReplayDrawing );
        var line = Line( marked );
        var flag = line.Left + line.Width * Flag( marked ) + 5;
        using var shown = Frame( marked, "replay-flag.png" );
        using var bare = Frame( plain, "replay-bare.png" );

        Assert.NotEqual( bare.GetPixel( ( int ) flag, ( int ) line.Top + 2 ), shown.GetPixel( ( int ) flag, ( int ) line.Top + 2 ) );
    }

    /// <summary>While a cut is being chosen the track shades what it will take, up to the place shown and no further.</summary>
    [Fact]
    public void ACutInProgressShadesWhatItWillTake( )
    {
        var s = Drawn( ).Command( CommandNames.ExportReplayGif ).Key( TestKeys.Home );
        s.Key( TestKeys.Right ).Key( TestKeys.LowerC ).Key( TestKeys.Right ).Key( TestKeys.Right ).Key( TestKeys.Right );

        var line = Line( s );
        var visual = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<ReplayTimelineVisual>( )
            .Single( );

        var y = ( int ) line.Center.Y - 4;
        var inside = ( int ) (line.Left + line.Width * (visual.CutStart!.Value + visual.Position) / 2);
        var beyond = ( int ) (line.Left + line.Width * (visual.Position + 0.1f));
        var before = ( int ) (line.Left + line.Width * (visual.CutStart!.Value / 2));
        using var frame = Frame( s, "replay-cut-choosing.png" );

        Assert.NotEqual( frame.GetPixel( beyond, y ), frame.GetPixel( inside, y ) );
        Assert.Equal( frame.GetPixel( before, y ), frame.GetPixel( beyond, y ) );
    }

    /// <summary>A refused cut says why in the status line, which stays in sight below the bar.</summary>
    [Fact]
    public void ARefusedCutIsToldOnScreen( )
    {
        var s = Drawn( ).Command( CommandNames.ExportReplayGif ).Key( TestKeys.Home );
        using var unmarked = Frame( s, "replay-cut-from.png" );
        s.Key( TestKeys.LowerC ).Key( TestKeys.Right ).Key( TestKeys.LowerC );

        var nodes = s.App.Build( );
        var panel = nodes
            .Single( node => node.Key.Owner == "replay-bar:panel" ).Bounds;

        var status = nodes.Single( node => node.Payload is StatusVisual { Notice: "A cut needs to span at least two steps" } );
        using var frame = Frame( s, "replay-cut-refused.png" );

        Assert.True( status.Bounds.Top >= panel.Bottom, $"The notice {status.Bounds} falls on the bar {panel}" );
    }

    private static float Flag( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<ReplayTimelineVisual>( )
        .Single( ).MarkStart!.Value;

    [Fact]
    public void TheRangeMenuOpensAboveTheBar( )
    {
        var s = Drawn( ).Command( CommandNames.ReplayDrawing );
        var range = s
            .App.Build( )
            .Single( node => node.Key.Owner == "replay-bar:range" ).Bounds.Center;

        s.Press( range.X, range.Y ).Release( );

        var nodes = s.App.Build( );
        var panel = nodes
            .Single( node => node.Key.Owner == "replay-bar:panel" ).Bounds;

        var row = nodes.Last( node => node.Payload is WidgetVisual { Label: "Last 10 steps" } );

        using var frame = Frame( s, "replay-menu.png" );
        Assert.True( row.Bounds.Bottom <= panel.Top, $"The row {row.Bounds} falls on the bar {panel}" );
    }

    /// <summary>The key list opens above the bar, with each key beside what it does.</summary>
    [Fact]
    public void TheKeyListOpensAboveTheBar( )
    {
        var s = Drawn( ).Command( CommandNames.ReplayDrawing );
        var button = s
            .App.Build( )
            .Single( node => node.Key.Owner == "replay-bar:keys" ).Bounds.Center;

        s.Press( button.X, button.Y ).Release( );

        var nodes = s.App.Build( );
        var panel = nodes
            .Single( node => node.Key.Owner == "replay-bar:panel" ).Bounds;

        var row = nodes.Last( node => node.Payload is WidgetVisual { Label: "Close", Shortcut: "Esc" } );

        using var frame = Frame( s, "replay-keys.png" );
        Assert.True( row.Bounds.Bottom <= panel.Top, $"The row {row.Bounds} falls on the bar {panel}" );
    }

    private static Scenario Drawn( )
    {
        var s = Scenario.Start( new AppConfig { Ui = new( ) { ReducedMotion = ReducedMotion.On } }, size: new( Width, Height ) );
        for ( var index = 0; index < 8; index++ )
        {
            var y = 100 + index * 40;
            s.Press( 200, y ).Move( 900, y + 20 ).Release( );
        }

        return s;
    }

    private static Rect2 Line( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Payload is ReplayTimelineVisual ).Bounds;

    private static void Drag( Scenario s, float from, float to )
    {
        var line = Line( s );
        s
            .Press( line.Left + line.Width * from, line.Center.Y )
            .Move( line.Left + line.Width * to, line.Center.Y )
            .Release( );
    }

    private static SKBitmap Frame( Scenario s, string name )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var bitmap = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, s.App.Build( ), s.App.State.Viewport, 1 );
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is { } folder )
        {
            Directory.CreateDirectory( folder );
            using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
            File.WriteAllBytes( Path.Combine( folder, name ), encoded.ToArray( ) );
        }

        return bitmap;
    }
}
