using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every stage of a held eraser against every event: the first holder starts a hold that waits, a gap between contacts lets a waiting
/// hold take over, what a hold brings back can change or forget its mode while it waits or erases, and an end leaves no hold.
/// </summary>
public sealed class EraserHoldTests
{
    public static TheoryData<string, string, string> Transitions => new( )
    {
        { None, Held, WaitingPen },
        { None, TakeOver, None },
        { None, ModeAfter, None },
        { None, ForgotLaser, None },
        { None, ForgotSpotlight, None },
        { None, End, None },
        { WaitingLaser, Held, WaitingLaser },
        { WaitingLaser, TakeOver, ErasingLaser },
        { WaitingLaser, ModeAfter, WaitingSpotlight },
        { WaitingLaser, ForgotLaser, WaitingNoMode },
        { WaitingLaser, ForgotSpotlight, WaitingLaser },
        { WaitingLaser, End, None },
        { ErasingLaser, Held, ErasingLaser },
        { ErasingLaser, TakeOver, ErasingLaser },
        { ErasingLaser, ModeAfter, ErasingSpotlight },
        { ErasingLaser, ForgotLaser, ErasingNoMode },
        { ErasingLaser, ForgotSpotlight, ErasingLaser },
        { ErasingLaser, End, None }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachStageAnswersEachEventAsTheTableSays( string stage, string change, string expected )
    {
        var after = Stage( stage )
            .After( Event( change ) );

        Assert.Equal( Stage( expected ), after );
    }

    private const string None = "none";

    private const string WaitingPen = "waiting, bringing back the Pen";

    private const string WaitingLaser = "waiting, bringing back the Laser";

    private const string WaitingSpotlight = "waiting, bringing back the Spotlight";

    private const string WaitingNoMode = "waiting, bringing back no mode";

    private const string ErasingLaser = "erasing, bringing back the Laser";

    private const string ErasingSpotlight = "erasing, bringing back the Spotlight";

    private const string ErasingNoMode = "erasing, bringing back no mode";

    private const string Held = "held";

    private const string TakeOver = "take over";

    private const string ModeAfter = "Spotlight after the hold";

    private const string ForgotLaser = "forgot the Laser";

    private const string ForgotSpotlight = "forgot the Spotlight";

    private const string End = "end";

    private static readonly RestoreTarget Pen = new( Tool.Pen, false, PresentationMode.None );

    private static readonly RestoreTarget Highlighter = new( Tool.Highlighter, true, PresentationMode.Laser );

    private static EraserHold Stage( string name ) => name switch
    {
        None => EraserHold.None,
        WaitingPen => new WaitingHold( Pen ),
        WaitingLaser => new WaitingHold( Highlighter ),
        WaitingSpotlight => new WaitingHold( Highlighter with { Mode = PresentationMode.Spotlight } ),
        WaitingNoMode => new WaitingHold( Highlighter with { Mode = PresentationMode.None } ),
        ErasingLaser => new ErasingHold( Highlighter ),
        ErasingSpotlight => new ErasingHold( Highlighter with { Mode = PresentationMode.Spotlight } ),
        _ => new ErasingHold( Highlighter with { Mode = PresentationMode.None } )
    };

    private static EraserHoldEvent Event( string name ) => name switch
    {
        Held => new EraserHoldEvent.Held( Pen ),
        TakeOver => EraserHoldEvent.TakeOver,
        ModeAfter => new EraserHoldEvent.ModeAfter( PresentationMode.Spotlight ),
        ForgotLaser => new EraserHoldEvent.Forgot( PresentationMode.Laser ),
        ForgotSpotlight => new EraserHoldEvent.Forgot( PresentationMode.Spotlight ),
        _ => EraserHoldEvent.End
    };
}
