using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of the user's hold on the desktop freeze against every event: a hold of every monitor or of one replaces whatever held
/// before, a blur that freezes every monitor widens a hold of one, and a release ends any hold.
/// </summary>
public sealed class UserFreezeTests
{
    private const string None = nameof( UserFreeze.None );

    private const string Every = nameof( UserFreeze.EveryMonitor );

    private const string One = nameof( UserFreeze.OneMonitor );

    private const string HeldEvery = nameof( UserFreezeEvent.HeldEveryMonitor );

    private const string HeldOne = nameof( UserFreezeEvent.HeldOneMonitor );

    private const string Widened = nameof( UserFreezeEvent.Widened );

    private const string Released = nameof( UserFreezeEvent.Released );

    public static TheoryData<string, string, string> Transitions => new( )
    {
        { None, HeldEvery, Every },
        { None, HeldOne, One },
        { None, Widened, None },
        { None, Released, None },
        { Every, HeldEvery, Every },
        { Every, HeldOne, One },
        { Every, Widened, Every },
        { Every, Released, None },
        { One, HeldEvery, Every },
        { One, HeldOne, One },
        { One, Widened, Every },
        { One, Released, None }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachStateAnswersEachEventAsTheTableSays( string hold, string change, string expected )
    {
        var after = DesktopFreeze.After( Enum.Parse<UserFreeze>( hold ), Enum.Parse<UserFreezeEvent>( change ) );

        Assert.Equal( Enum.Parse<UserFreeze>( expected ), after );
    }

    /// <summary>Each holder answers for itself: the user's freeze is the user's, and a zoom's freeze is the zoom's.</summary>
    [Fact]
    public void EachHolderAnswersForItselfOnly( )
    {
        var held = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleFreeze );

        var zoomed = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ZoomIn );

        Assert.True( held.App.State.Freeze.IsHeld( FreezeHolders.User ) );
        Assert.False( held.App.State.Freeze.IsHeld( FreezeHolders.Zoom | FreezeHolders.Picker | FreezeHolders.Blur ) );
        Assert.True( zoomed.App.State.Freeze.IsHeld( FreezeHolders.Zoom ) );
        Assert.False( zoomed.App.State.Freeze.IsHeld( FreezeHolders.User | FreezeHolders.Picker | FreezeHolders.Blur ) );
    }
}
