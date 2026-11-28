using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Wayscriber's keyboard window choice in the region picker: once windows are listed, Space switches to choosing them, Super+arrows move
/// between them and Enter or a click picks one; Space again returns to dragging. Outside it the keys keep their earlier meaning.
/// </summary>
public sealed class RegionPickerWindowKeyTests
{
    private static readonly AssetId Pixels = new( new string( 'e', 64 ) );

    private static readonly Rect2 Left = new( 0, 0, 200, 200 );

    private static readonly Rect2 Middle = new( 300, 0, 500, 200 );

    private static readonly Rect2 Right = new( 600, 0, 800, 200 );

    private static readonly Rect2 Below = new( 300, 300, 500, 500 );

    /// <summary>A picker over a verified freeze, its pointer at <paramref name="x"/>, <paramref name="y"/>, with the windows listed.</summary>
    private static Scenario Picking( float x, float y, params Rect2[] windows )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false } } );
        s.App.DirectCapture = true;
        s
            .Move( x, y )
            .Command( CommandNames.CaptureSelection );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        if ( windows.Length > 0 )
        {
            s.App.ShowPickerWindows( s
                .Effects.OfType<ListWindows>( )
                .Last( )
                .Picker, [.. windows.Select( window => new PickerWindow( window ) )] );
        }

        return s;
    }

    private static ScreenRegionVisual Visual( Scenario s ) => ( ScreenRegionVisual ) s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.RegionPicker ).Payload;

    private static Scenario Super( Scenario s, KeyCode arrow ) => s.Send( new KeyEvent( 0, arrow, "", true, false, Modifiers.Super ) );

    private static Rect2 Picked( Scenario s ) => Assert.Single( s.Effects.OfType<CaptureScreen>( ) ).Region!.Value;

    [Fact]
    public void SpaceFramesEveryWindowAndEnterPicksTheOneUnderThePointer( )
    {
        var s = Picking( 400, 100, Left, Middle, Right );
        Assert.Equal( "Drag a region or click a window · Ctrl+A whole screen · Space windows · Esc cancels", Visual( s )
            .Legend );

        s.Key( TestKeys.Space );

        var visual = Visual( s );
        Assert.Equal( (Middle, true, "200 × 200"), (visual.Region, visual.Window, visual.Size) );
        Assert.Equal( new[] { Left, Middle, Right }, visual.Candidates );
        Assert.Equal( "Click a window · Super+arrows choose · Enter picks · Space region · Esc cancels", visual.Legend );

        s.Key( TestKeys.Enter );

        Assert.Equal( Middle, Picked( s ) );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
    }

    /// <summary>An arrow moves to the nearest window whose centre lies that way, counting distance across the arrow 1.75 times.</summary>
    [Fact]
    public void SuperArrowsStepToTheNearestWindowThatWayAndStopAtTheLast( )
    {
        var s = Picking( 400, 100, Left, Middle, Right, Below )
            .Key( TestKeys.Space );

        Super( s, KeyCode.ArrowRight );
        Assert.Equal( Right, Visual( s )
            .Region );

        Super( Super( s, KeyCode.ArrowLeft ), KeyCode.ArrowLeft );
        Assert.Equal( Left, Visual( s )
            .Region );

        Super( s, KeyCode.ArrowLeft );
        Assert.Equal( Left, Visual( s )
            .Region );

        Super( s, KeyCode.ArrowDown )
            .Key( TestKeys.Enter );

        Assert.Equal( Below, Picked( s ) );
    }

    /// <summary>Before a window is outlined the arrows start from the pointer, and of two windows the same distance away the topmost wins.</summary>
    [Fact]
    public void ArrowsStartFromThePointerAndTheTopmostWindowWinsATie( )
    {
        var front = new Rect2( 500, 250, 700, 350 );
        var behind = new Rect2( 450, 200, 750, 400 );
        var s = Picking( 100, 300, front, behind )
            .Key( TestKeys.Space );

        Assert.Null( Visual( s )
            .Region );

        Super( s, KeyCode.ArrowRight )
            .Key( TestKeys.Enter );

        Assert.Equal( front, Picked( s ) );
    }

    [Fact]
    public void AClickWhileChoosingWindowsPicksTheWindowUnderItAndElsewhereTheChoiceStaysOpen( )
    {
        var s = Picking( 400, 100, Left, Middle )
            .Key( TestKeys.Space );

        s
            .Press( 400, 400 )
            .Release( );

        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Null( Visual( s )
            .Region );

        s
            .Press( 100, 100 )
            .Move( 150, 150 )
            .Release( );

        Assert.Equal( Left, Picked( s ) );
    }

    /// <summary>The outline follows the pointer again once it moves, and a drag cannot start while windows are being chosen.</summary>
    [Fact]
    public void ThePointerMovesTheOutlineAndSpaceReturnsToDragging( )
    {
        var s = Picking( 400, 100, Left, Middle )
            .Key( TestKeys.Space );

        Super( s, KeyCode.ArrowLeft );
        s.Move( 410, 120 );
        Assert.Equal( Middle, Visual( s )
            .Region );

        s.Key( TestKeys.Space );
        Assert.True( Visual( s )
            .Candidates.IsDefault );

        s
            .Press( 210, 250 )
            .Move( 290, 290 )
            .Release( );

        Assert.Equal( new Rect2( 210, 250, 290, 290 ), Picked( s ) );
    }

    [Fact]
    public void AHeldSpaceSwitchesOnceRatherThanFlickering( )
    {
        var s = Picking( 400, 100, Left, Middle )
            .Key( TestKeys.Space )
            .Key( TestKeys.Space, repeat: true )
            .Key( TestKeys.Space, repeat: true );

        Assert.Equal( 2, Visual( s )
            .Candidates.Length );
    }

    /// <summary>Space ends a drag under way, as wayscriber re-arms its picker; that drag's release then picks nothing.</summary>
    [Fact]
    public void SpaceEndsADragUnderWay( )
    {
        var s = Picking( 50, 50, Left, Middle );

        s
            .Press( 320, 20 )
            .Move( 380, 80 )
            .Key( TestKeys.Space )
            .Release( );

        Assert.Empty( s.Effects.OfType<CaptureScreen>( ) );
        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Null( Visual( s )
            .Legend );
    }

    /// <summary>Without listed windows Space does nothing, and outside window choice Enter and Super+arrows do nothing, as in wayscriber.</summary>
    [Fact]
    public void WithoutWindowChoiceSpaceEnterAndArrowsLeaveThePickerAsItWas( )
    {
        var s = Picking( 400, 100 );
        s
            .Key( TestKeys.Space )
            .Key( TestKeys.Enter );

        Super( s, KeyCode.ArrowRight );

        Assert.Equal( "Drag a region or click a window · Ctrl+A whole screen · Esc cancels", Visual( s )
            .Legend );

        Assert.True( Visual( s )
            .Candidates.IsDefault );

        var listed = Picking( 400, 100, Middle )
            .Key( TestKeys.Enter );

        Super( listed, KeyCode.ArrowRight );

        Assert.Empty( listed.Effects.OfType<CaptureScreen>( ) );
        Assert.Contains( TestSurfaceNames.RegionPicker, listed.Surfaces );
    }

    [Theory]
    [InlineData( TestKeys.CtrlA )]
    [InlineData( TestKeys.Escape )]
    public void CtrlAAndEscapeKeepTheirMeaningWhileChoosingWindows( string key )
    {
        var s = Picking( 400, 100, Left, Middle )
            .Key( TestKeys.Space )
            .Key( key );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        if ( key == TestKeys.CtrlA )
        {
            Assert.Equal( new Rect2( 0, 0, 800, 600 ), Picked( s ) );
        }
        else
        {
            Assert.Empty( s.Effects.OfType<CaptureScreen>( ) );
        }
    }

    /// <summary>Copy text from screen and Capture region as image object choose windows by key too, each naming Space in its own legend.</summary>
    [Theory]
    [InlineData( CommandNames.CopyTextFromScreen, "Drag over text or click a window · Ctrl+A whole screen · Space windows · Esc cancels" )]
    [InlineData( CommandNames.CaptureRegionObject, "Drag a region or click a window to add it as an image · Space windows · Esc cancels" )]
    public void EveryPickerPurposeChoosesWindowsByKey( string command, string legend )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        s
            .Move( 400, 100 )
            .Command( command );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        s.App.ShowPickerWindows( s
            .Effects.OfType<ListWindows>( )
            .Last( )
            .Picker, [new( Middle )] );

        Assert.Equal( legend, Visual( s )
            .Legend );

        s
            .Key( TestKeys.Space )
            .Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
    }
}
