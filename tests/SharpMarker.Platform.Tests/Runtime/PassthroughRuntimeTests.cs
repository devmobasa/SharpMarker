using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// Passthrough reaches the compositor with the commit that shows it: the input region shrinks to the chip and the layer surface stops
/// asking for the keyboard. Ending it from the chip's Draw gives the whole surface its input back and asks for the keyboard exclusively,
/// as after a dialog, until the overlay has it again.
/// </summary>
[Collection( "Native environment" )]
public sealed class PassthroughRuntimeTests
{
    [Fact]
    public void PassthroughTakesInputOnTheChipAloneAndGivesUpTheKeyboardUntilDraw( )
    {
        using var fixture = new RuntimeFixture( );
        fixture.Controller.Execute( CommandNames.ReturnToTransparent );
        Assert.True( fixture.Runtime.SupportsPassthrough );
        fixture.Controller.PassthroughSupported = fixture.Runtime.SupportsPassthrough;
        var before = fixture.Server.Requests.Count;

        fixture.Controller.Execute( CommandNames.TogglePassthrough );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );

        var entered = fixture
            .Server.Requests.Skip( before )
            .ToList( );

        var commit = entered.LastIndexOf( "wl_surface.commit" );
        Assert.InRange( entered.LastIndexOf( "input populated" ), 0, commit );
        Assert.InRange( entered.IndexOf( "zwlr_layer_surface_v1.set_keyboard_interactivity none" ), 0, commit );
        Assert.DoesNotContain( "input full", entered );

        var chip = fixture.Controller.InputArea!.Value.Center;
        before = fixture.Server.Requests.Count;
        fixture.Server.EnterPointer( ( int ) chip.X, ( int ) chip.Y );
        fixture.Server.LeftButton( true );
        fixture.Server.LeftButton( false );
        fixture.Pump( );

        // Draw takes input back without leaving passthrough, and keeps the keyboard exclusively while drawing.
        Assert.True( fixture.Controller.Passthrough );
        Assert.Null( fixture.Controller.InputArea );
        var drawing = fixture
            .Server.Requests.Skip( before )
            .ToList( );

        commit = drawing.LastIndexOf( "wl_surface.commit" );
        Assert.InRange( drawing.LastIndexOf( "input full" ), 0, commit );
        Assert.InRange( drawing.IndexOf( "zwlr_layer_surface_v1.set_keyboard_interactivity exclusive" ), 0, commit );

        before = fixture.Server.Requests.Count;
        fixture.Controller.Execute( CommandNames.PassthroughDrawToggle );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );

        var passing = fixture
            .Server.Requests.Skip( before )
            .ToList( );

        commit = passing.LastIndexOf( "wl_surface.commit" );
        Assert.InRange( passing.LastIndexOf( "input populated" ), 0, commit );
        Assert.InRange( passing.IndexOf( "zwlr_layer_surface_v1.set_keyboard_interactivity none" ), 0, commit );
    }

    /// <summary>
    /// A dialog that unmaps the overlay resets its role state, and remapping asks for the keyboard again; while passthrough holds, the
    /// overlay gives it up once more, before the commit that remaps it.
    /// </summary>
    [Fact]
    public void RemappingAfterADialogKeepsPassthroughWithoutTheKeyboard( )
    {
        using var fixture = new RuntimeFixture( );
        fixture.Controller.Execute( CommandNames.ReturnToTransparent );
        fixture.Controller.PassthroughSupported = fixture.Runtime.SupportsPassthrough;
        fixture.Controller.Execute( CommandNames.TogglePassthrough );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );
        fixture.Runtime.UnmapForDialog( );
        fixture.Pump( );
        var before = fixture.Server.Requests.Count;

        fixture.Runtime.RemapAfterDialog( );
        fixture.Pump( );

        var remap = fixture
            .Server.Requests.Skip( before )
            .ToList( );

        var keyboard = remap
            .Where( request => request.StartsWith( "zwlr_layer_surface_v1.set_keyboard_interactivity", StringComparison.Ordinal ) )
            .ToList( );

        Assert.Equal( "zwlr_layer_surface_v1.set_keyboard_interactivity none", keyboard.Last( ) );
        Assert.True( remap.LastIndexOf( keyboard.Last( ) ) < remap.IndexOf( "wl_surface.commit" ) );
        Assert.True( fixture.Controller.Passthrough );
    }

    /// <summary>
    /// Drawing keeps the keyboard exclusively for as long as it lasts: unlike the claim after a dialog, neither input nor time turns it
    /// into an on-demand request.
    /// </summary>
    [Fact]
    public void DrawingKeepsTheKeyboardExclusivePastInputAndTheDialogClaimsDeadlines( )
    {
        using var fixture = new RuntimeFixture( );
        fixture.Controller.Execute( CommandNames.ReturnToTransparent );
        fixture.Controller.PassthroughSupported = fixture.Runtime.SupportsPassthrough;
        fixture.Controller.Execute( CommandNames.PassthroughDrawToggle );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );
        var before = fixture.Server.Requests.Count;

        fixture.Server.EnterKeyboard( );
        fixture.Server.Key( 30, true );
        fixture.Server.Key( 30, false );
        fixture.Server.EnterPointer( 200, 300 );
        fixture.Server.LeftButton( true );
        fixture.Server.LeftButton( false );
        fixture.Pump( );
        fixture.Clock.Advance( TimeSpan.FromSeconds( 5 ) );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );

        Assert.True( fixture.Controller.Passthrough );
        Assert.DoesNotContain( "zwlr_layer_surface_v1.set_keyboard_interactivity on_demand", fixture.Server.Requests.Skip( before ) );
    }

    /// <summary>
    /// The input and opaque regions are surface state the compositor keeps from commit to commit, so the frames of a stroke, which change
    /// neither, send none, and a frame that changes the input area sends it again.
    /// </summary>
    [Fact]
    public void FramesThatChangeNoRegionSendNone( )
    {
        using var fixture = new RuntimeFixture( );
        fixture.Server.EnterPointer( 100, 100 );
        fixture.Server.LeftButton( true );
        fixture.Pump( );
        var before = fixture.Server.Requests.Count;

        for ( var index = 0; index < UnchangedFrames; index++ )
        {
            fixture.Server.MovePointer( 110 + index * 10, 100 + index * 5 );
            fixture.Pump( );
        }

        fixture.Server.LeftButton( false );
        fixture.Pump( );

        var unchanged = fixture
            .Server.Requests.Skip( before )
            .ToList( );

        Assert.True( unchanged.Count( request => request == "wl_surface.commit" ) >= UnchangedFrames );
        Assert.DoesNotContain( unchanged, request => request.StartsWith( "input ", StringComparison.Ordinal ) );
        Assert.DoesNotContain( unchanged, request => request.StartsWith( "opaque ", StringComparison.Ordinal ) );

        fixture.Controller.Execute( CommandNames.ReturnToTransparent );
        fixture.Controller.PassthroughSupported = fixture.Runtime.SupportsPassthrough;
        fixture.Controller.Execute( CommandNames.TogglePassthrough );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );

        Assert.Equal( "input populated", fixture.Server.Requests.Last( request => request.StartsWith( "input ", StringComparison.Ordinal ) ) );
    }

    private const int UnchangedFrames = 10;
}
