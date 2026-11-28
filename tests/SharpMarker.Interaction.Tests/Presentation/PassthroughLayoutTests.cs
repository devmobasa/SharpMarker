using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The passthrough settings: where the chip sits, a compact or hidden chip, what drawing uses and the entry notice. One layout feeds the
/// chip, its input region and the input HUD's obstacle.
/// </summary>
public sealed class PassthroughLayoutTests
{
    [Theory]
    [InlineData( PassthroughChipPosition.Top, 230, 8 )]
    [InlineData( PassthroughChipPosition.Bottom, 230, 556 )]
    [InlineData( PassthroughChipPosition.TopLeft, 8, 8 )]
    [InlineData( PassthroughChipPosition.TopRight, 452, 8 )]
    [InlineData( PassthroughChipPosition.BottomLeft, 8, 556 )]
    [InlineData( PassthroughChipPosition.BottomRight, 452, 556 )]
    public void TheChipSitsWhereItsPositionSaysAndItsInputRegionFollows( PassthroughChipPosition position, float left, float top )
    {
        var s = Supported( new( ) { ChipPosition = position } )
            .Command( CommandNames.TogglePassthrough );

        var chip = Assert.IsType<Rect2>( s.App.InputArea );

        Assert.Equal( (left, top, left + 340, top + 36), (chip.Left, chip.Top, chip.Right, chip.Bottom) );
        Assert.Equal( chip, s
            .App.Build( )
            .Single( node => node.Key.Owner == "passthrough-chip" )
            .Bounds );

        s
            .Press( chip.Center.X, chip.Center.Y )
            .Release( );

        Assert.Equal( DrawRequest.Sticky, s.App.State.Drawing.Requested );
    }

    [Fact]
    public void ACompactChipHasItsButtonsWithoutTheLabel( )
    {
        var s = Supported( new( ) { Chip = PassthroughChip.Compact } )
            .Command( CommandNames.TogglePassthrough );

        var chip = Assert.IsType<Rect2>( s.App.InputArea );
        Assert.Equal( 112, chip.Width );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "passthrough-chip:label" );

        PassthroughTests.Click( s, "draw" );
        Assert.Equal( DrawRequest.Sticky, s.App.State.Drawing.Requested );
        PassthroughTests.Click( s, "close" );
        Assert.False( s.App.Passthrough );
    }

    [Fact]
    public void AHiddenChipTakesNoInputFitsAnyOutputAndNamesTheWayOut( )
    {
        var s = Supported( new( ) { Chip = PassthroughChip.Hidden }, new( 100, 50 ) )
            .Command( CommandNames.TogglePassthrough );

        Assert.True( s.App.Passthrough );
        Assert.Equal( default( Rect2 ), s.App.InputArea );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "passthrough-chip", StringComparison.Ordinal ) );
        Assert.Contains( "wayscriber --passthrough", s.App.State.Notices.Text, StringComparison.Ordinal );
        s
            .Press( 50, 25 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void WithoutTheNoticePassthroughStartsQuietly( )
    {
        var s = Supported( new( ) { Notice = false } );
        var before = s.App.State.Notices.Text;

        s.Command( CommandNames.TogglePassthrough );

        Assert.True( s.App.Passthrough );
        Assert.Equal( before, s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( PassthroughDrawTool.Highlighter, Tool.Highlighter, PresentationMode.None )]
    [InlineData( PassthroughDrawTool.Laser, Tool.Rectangle, PresentationMode.Laser )]
    public void TheDrawingToolSettingChoosesWhatPassthroughDrawsWithAndLeavingRestoresTheTool( PassthroughDrawTool setting, Tool tool, PresentationMode mode )
    {
        var s = Supported( new( ) { DrawTool = setting } )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.TogglePassthrough );

        Assert.Equal( tool, s.App.State.Session.Tools.CurrentTool );
        Assert.Equal( mode, s.App.PresentationMode );

        s.Command( CommandNames.TogglePassthrough );

        Assert.Equal( Tool.Rectangle, s.App.State.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
    }

    [Fact]
    public void ABottomChipKeepsTheHudClearWhileDrawing( )
    {
        var config = new AppConfig
        {
            InputHud = new( ) { Enabled = true, Position = InputHudPosition.BottomCenter },
            Passthrough = new( ) { ChipPosition = PassthroughChipPosition.Bottom }
        };

        var s = Scenario.Start( config );
        s.App.PassthroughSupported = true;
        s
            .Command( CommandNames.PassthroughDrawToggle )
            .Key( "Ctrl+Alt+Shift+F12" );

        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "passthrough-chip" ).Bounds;

        var hud = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) )
            .ToArray( );

        Assert.NotEmpty( hud );
        Assert.All( hud, node => Assert.False( node.Bounds.Intersect( chip ) is { Width: > 0, Height: > 0 } ) );
    }

    [Fact]
    public void AReloadMovesTheChipAndItsInputRegionAtOnce( )
    {
        var s = Supported( new( ) )
            .Command( CommandNames.TogglePassthrough );

        s.App.ApplyConfiguration( s.App.State.Config with { Passthrough = new( ) { ChipPosition = PassthroughChipPosition.BottomLeft } } );

        Assert.Equal( 8, Assert.IsType<Rect2>( s.App.InputArea )
            .Left );

        Assert.Equal( 556, Assert.IsType<Rect2>( s.App.InputArea )
            .Top );
    }

    private static Scenario Supported( PassthroughConfig passthrough, Size2? size = null )
    {
        var s = Scenario.Start( new AppConfig { Passthrough = passthrough }, size: size ?? new( 800, 600 ) );
        s.App.PassthroughSupported = true;

        return s;
    }
}
