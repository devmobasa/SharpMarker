using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The bar's Copy saves the replay as Save does and also puts the file on the clipboard. Enter and Ctrl+C copy, Save and Ctrl+S only save, and
/// the buttons' tooltips name what they do and their keys.
/// </summary>
public sealed class ReplayCopyTests
{
    private static readonly AppConfig Unanimated = new( ) { Drawing = new( ) { ReplayAnimateStrokes = false } };

    [Fact]
    public void CopySavesTheRangeAndAsksForTheFileOnTheClipboard( )
    {
        var s = Opened( );

        Click( s, "replay-bar:copy" );

        var saved = Assert.Single( s.Effects.OfType<SaveReplay>( ) );
        Assert.True( saved.Copy );
        Assert.Equal( ReplayFormat.Mp4, saved.Format );
    }

    [Fact]
    public void SaveOnlySaves( )
    {
        var s = Opened( );

        Click( s, "replay-bar:save" );

        Assert.False( Assert.Single( s.Effects.OfType<SaveReplay>( ) ).Copy );
    }

    [Theory]
    [InlineData( "Enter", true )]
    [InlineData( "Ctrl+C", true )]
    [InlineData( "Ctrl+S", false )]
    public void TheKeysSaveAndCopyOrOnlySave( string key, bool copy )
    {
        var s = Opened( );

        s.Key( key );

        Assert.Equal( copy, Assert.Single( s.Effects.OfType<SaveReplay>( ) ).Copy );
    }

    /// <summary>C without Ctrl still cuts, as it did before Ctrl+C copied.</summary>
    [Fact]
    public void CAloneStillCuts( )
    {
        var s = Opened( );

        s.Key( "C" );

        Assert.Empty( s.Effects.OfType<SaveReplay>( ) );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Cut to here" } );
    }

    /// <summary>A save after a copy saves only: the copy belonged to the save it asked for.</summary>
    [Fact]
    public void ALaterSaveDoesNotCopy( )
    {
        var s = Opened( );

        Click( s, "replay-bar:copy" );
        s.Complete( Assert.Single( s.Effects.OfType<SaveReplay>( ) ), new OperationMessage( "Saved" ) );
        s.Command( CommandNames.ExportReplayMp4 );
        Click( s, "replay-bar:save" );

        Assert.Equal( [true, false], s.Effects.OfType<SaveReplay>( ).Select( save => save.Copy ) );
    }

    [Theory]
    [InlineData( "replay-bar:play", "Play or pause · Space" )]
    [InlineData( "replay-bar:cut", "Cut out a section · C" )]
    [InlineData( "replay-bar:copy", "Save and copy the file · Enter / Ctrl+C" )]
    [InlineData( "replay-bar:save", "Save the range · Ctrl+S" )]
    [InlineData( "replay-bar:close", "Close · Esc" )]
    [InlineData( "replay-bar:keys", "Show these keys · ?" )]
    [InlineData( "replay-bar:more", "More options" )]
    public void AButtonsTooltipNamesWhatItDoesAndItsKey( string button, string tooltip )
    {
        var s = Opened( );
        var center = Node( s, button ).Bounds.Center;

        s.Move( center.X, center.Y ).Advance( 1_000 );

        Assert.Equal( tooltip, Assert.IsType<WidgetVisual>( Node( s, "replay-bar:tooltip" ).Payload ).Label );
    }

    /// <summary>On a small output Copy goes first, and its keys still copy; the buttons it had before stay.</summary>
    [Fact]
    public void ASmallOutputKeepsCutAndTheKeysAndCopiesByKey( )
    {
        var s = Scenario.StartCanvas( Unanimated, size: new( 800, 600 ) );
        s.Press( 100, 120 ).Move( 300, 120 ).Release( );
        s.Command( CommandNames.ExportReplayMp4 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "replay-bar:copy" );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "replay-bar:cut" );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "replay-bar:keys" );

        s.Key( "Ctrl+C" );

        Assert.True( Assert.Single( s.Effects.OfType<SaveReplay>( ) ).Copy );
    }

    [Fact]
    public void TheTooltipGoesWhenThePointerLeavesTheBar( )
    {
        var s = Opened( );
        var center = Node( s, "replay-bar:play" ).Bounds.Center;

        s.Move( center.X, center.Y ).Advance( 1_000 );
        s.Move( center.X, 20 ).Advance( 1_000 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "replay-bar:tooltip" );
    }

    [Fact]
    public void TheKeysListTellsSavingFromCopying( )
    {
        var s = Opened( );

        s.Key( "/", text: "?" );

        var rows = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Where( visual => visual.Shortcut is not null )
            .Select( visual => (visual.Label, visual.Shortcut) )
            .ToArray( );

        Assert.Contains( ("Save the range", "Ctrl+S"), rows );
        Assert.Contains( ("Save and copy the file", "Enter / Ctrl+C"), rows );
    }

    private static Scenario Opened( )
    {
        var s = Scenario.StartCanvas( Unanimated, size: new( 1280, 800 ) );
        for ( var index = 0; index < 3; index++ )
        {
            s.Press( 100, 120 + index * 12 ).Move( 300, 120 + index * 12 ).Release( );
        }

        return s.Command( CommandNames.ExportReplayMp4 );
    }

    private static DisplayNode Node( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner );

    private static void Click( Scenario s, string owner )
    {
        var center = Node( s, owner ).Bounds.Center;

        s.Press( center.X, center.Y ).Release( );
    }
}
