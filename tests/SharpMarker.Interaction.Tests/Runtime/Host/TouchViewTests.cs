using System.Globalization;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of a two-finger view gesture's lease against every event: a pinch leases the view and shows each step; a zoom past 100%
/// over the live desktop asks once for its pixels, or takes the user's freeze on its way, and shows nothing until they come; a lift
/// before they come settles, and a pinch on the same page chains from it; a cancel restores the view, or goes back to what a chained
/// pinch began from; a revoke ends the lease; a lost capture is told once per lease. Every other pair leaves the state as it was.
/// </summary>
public sealed class TouchViewTests
{
    public static TheoryData<string, string, string> Transitions
    {
        get
        {
            var rows = new TheoryData<string, string, string>( );
            foreach ( var (state, results) in Expected )
            {
                for ( var index = 0; index < Events.Length; index++ )
                {
                    rows.Add( state, Events[index], results[index] );
                }
            }

            return rows;
        }
    }

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachEventLeadsFromEachStateWhereTheTableSays( string state, string change, string expected )
    {
        var step = State( state )
            .After( Event( change ) );

        Assert.Equal( expected, Describe( step ) );
    }

    [Fact]
    public void TheTableListsEveryStateAgainstEveryEvent( )
    {
        Assert.Equal( [Inactive, Tracking, TrackingAsked, Awaiting, AwaitingBorrowed, AwaitingChained, Settling, SettlingChained, SettlingTold],
            Expected.Keys );

        Assert.All( Expected.Values, results => Assert.Equal( Events.Length, results.Length ) );
    }

    private static readonly SceneId Here = Scene.Create( "Here" ).Id;

    private static readonly SceneId Elsewhere = Scene.Create( "Elsewhere" ).Id;

    private static readonly TouchLease Lease = new( 1, Here, false, true, false, false );

    private static readonly OperationId Own = new( 5 );

    private static readonly string[] Events =
    [
        StartedHere, StartedElsewhere, Moved, Zoomed, ZoomedWhileTheUserCaptures, CaptureAsked, PixelsCame, PixelsLost, Lifted, Cancelled,
        RevokedStale, Revoked, FailureFound
    ];

    private static readonly Dictionary<string, string[]> Expected = new( )
    {
        [Inactive] =
        [
            NewPinch, NewPinch, NoLease, NoLease, NoLease, NoLease, NoLease, NoLease, NoLease, NoLease, NoLease, NoLease, NoLease
        ],
        [Tracking] =
        [
            "tracking g1 1x", "tracking g1 1x", "tracking g1 1x; shows 1x", "tracking g1 2x asked; asks", "awaiting g1 2x c9 borrowed",
            "awaiting g1 1x c7", "tracking g1 1x", "tracking g1 1x", Ends, RestoresAndEnds, Ends, Ends, "tracking g1 1x told; tells"
        ],
        [TrackingAsked] =
        [
            TrackingAt2, TrackingAt2, TrackingAt2 + "; shows 2x", "tracking g1 4x asked; shows 4x", "tracking g1 4x asked; shows 4x",
            "awaiting g1 2x c7", TrackingAt2, TrackingAt2, Ends, RestoresAndEnds, Ends, Ends, TrackingAt2 + " told; tells"
        ],
        [Awaiting] =
        [
            AwaitingAt2, AwaitingAt2, AwaitingAt2, "awaiting g1 4x c5", "awaiting g1 4x c5", AwaitingAt2, Arrived2, TellsAndEnds,
            "settling g1 2x c5", CancelsRestoresAndEnds, TellsCancelsAndEnds, CancelsAndEnds, AwaitingAt2 + " told; tells"
        ],
        [AwaitingBorrowed] =
        [
            BorrowedAt2, BorrowedAt2, BorrowedAt2, "awaiting g1 4x c5 borrowed", "awaiting g1 4x c5 borrowed", BorrowedAt2, Arrived2,
            TellsAndEnds, "settling g1 2x c5 borrowed", RestoresAndEnds, TellsAndEnds, Ends, BorrowedAt2 + " told; tells"
        ],
        [AwaitingChained] =
        [
            ChainedAt3, ChainedAt3, ChainedAt3, "awaiting g1 6x c5 from 2x", "awaiting g1 6x c5 from 2x", ChainedAt3,
            "tracking g1 3x asked; shows 3x", TellsAndEnds, "settling g1 3x c5 from 2x", "settling g1 2x c5 from 2x", TellsCancelsAndEnds,
            CancelsAndEnds, ChainedAt3 + " told; tells"
        ],
        [Settling] =
        [
            "awaiting g2 2x c5 from 2x; begins", NewPinch, SettlingAt2, SettlingAt2, SettlingAt2, SettlingAt2, "inactive; ends; shows 2x",
            TellsAndEnds, SettlingAt2, CancelsRestoresAndEnds, TellsCancelsAndEnds, CancelsAndEnds, SettlingAt2 + " told; tells"
        ],
        [SettlingChained] =
        [
            "awaiting g2 3x c5 from 3x; begins", NewPinch, SettledAt3, SettledAt3, SettledAt3, SettledAt3, "inactive; ends; shows 3x",
            TellsAndEnds, SettledAt3, "settling g1 2x c5 from 2x", TellsCancelsAndEnds, CancelsAndEnds, SettledAt3 + " told; tells"
        ],
        [SettlingTold] =
        [
            "awaiting g2 2x c5 from 2x told; begins", NewPinch, ToldAt2, ToldAt2, ToldAt2, ToldAt2, "inactive; ends; shows 2x", Ends, ToldAt2,
            CancelsRestoresAndEnds, CancelsAndEnds, CancelsAndEnds, ToldAt2
        ]
    };

    private static Viewport View( float zoom ) => new( new( 800, 600 ) ) { Zoom = zoom };

    private static TouchView State( string state ) => state switch
    {
        Tracking => new TouchView.Tracking( Lease, View( 1 ), View( 1 ), 1, false ),
        TrackingAsked => new TouchView.Tracking( Lease, View( 1 ), View( 2 ), 2, true ),
        Awaiting => new TouchView.AwaitingPixels( Lease, View( 1 ), View( 2 ), 2, Own, false, null ),
        AwaitingBorrowed => new TouchView.AwaitingPixels( Lease, View( 1 ), View( 2 ), 2, Own, true, null ),
        AwaitingChained => new TouchView.AwaitingPixels( Lease, View( 2 ), View( 3 ), 3, Own, false, 2 ),
        Settling => new TouchView.Settling( Lease, View( 1 ), View( 2 ), 2, Own, false, null ),
        SettlingChained => new TouchView.Settling( Lease, View( 2 ), View( 3 ), 3, Own, false, 2 ),
        SettlingTold => new TouchView.Settling( Lease with { FailureReported = true }, View( 1 ), View( 2 ), 2, Own, false, null ),
        _ => TouchView.Inactive
    };

    private static TouchMove Move( float scale, OperationId? userCapture = null ) => new( new( 400, 300 ), new( 400, 300 ), scale, false, null, userCapture );

    private static TouchViewEvent Event( string change ) => change switch
    {
        StartedHere => TouchViewEvent.Started( new( 2, Here, View( 1 ), false, true, false ), Move( 1 ) ),
        StartedElsewhere => TouchViewEvent.Started( new( 2, Elsewhere, View( 1 ), false, true, false ), Move( 1 ) ),
        Moved => TouchViewEvent.Updated( Move( 1 ) ),
        Zoomed => TouchViewEvent.Updated( Move( 2 ) ),
        ZoomedWhileTheUserCaptures => TouchViewEvent.Updated( Move( 2, new( 9 ) ) ),
        CaptureAsked => TouchViewEvent.CaptureAsked( new( 7 ) ),
        PixelsCame => TouchViewEvent.CaptureRetired( true, null ),
        PixelsLost => TouchViewEvent.CaptureRetired( false, null ),
        Lifted => TouchViewEvent.Lifted,
        Cancelled => TouchViewEvent.Cancelled,
        RevokedStale => TouchViewEvent.Revoked( true ),
        Revoked => TouchViewEvent.Revoked( false ),
        _ => TouchViewEvent.FailureFound
    };

    private static string Describe( TouchViewStep step )
    {
        var state = step.Next switch
        {
            TouchView.Tracking tracking => "tracking g" + tracking.Lease.Gesture + " " + Zoom( tracking.Pending ) + (tracking.Asked ? " asked" : ""),
            TouchView.AwaitingPixels awaiting => "awaiting" + Waiting( awaiting ),
            TouchView.Settling settling => "settling" + Waiting( settling ),
            _ => "inactive"
        };

        var told = step.Next is TouchView.Holding { Lease.FailureReported: true } ? " told" : "";
        var shows = step.Shows is { } view ? "; shows " + Zoom( view ) : "";

        return state + told + Work( step.Work ) + shows;
    }

    private static string Waiting( TouchView.Waiting waiting )
    {
        var borrowed = waiting.Borrowed ? " borrowed" : "";
        var chained = waiting.ChainedFrom is { } target ? " from " + Zoom( target ) : "";

        return " g" + waiting.Lease.Gesture + " " + Zoom( waiting.Pending ) + " c" + waiting.Capture.Value + borrowed + chained;
    }

    private static string Zoom( Viewport view ) => Zoom( view.Zoom );

    private static string Zoom( double zoom ) => string.Create( CultureInfo.InvariantCulture, $"{zoom:0.##}x" );

    private static string Work( TouchViewWork work )
    {
        string[] names = ["begins", "asks", "tells", "cancels", "restores", "ends"];
        TouchViewWork[] flags =
        [
            TouchViewWork.Begin, TouchViewWork.AskCapture, TouchViewWork.TellFailure, TouchViewWork.CancelCapture, TouchViewWork.Restore,
            TouchViewWork.Finish
        ];

        var done = Enumerable
            .Range( 0, flags.Length )
            .Where( index => work.HasFlag( flags[index] ) )
            .Select( index => "; " + names[index] );

        return string.Concat( done );
    }

    private const string Inactive = "inactive";

    private const string Tracking = "tracking";

    private const string TrackingAsked = "tracking, pixels asked for";

    private const string Awaiting = "awaiting pixels";

    private const string AwaitingBorrowed = "awaiting the user's pixels";

    private const string AwaitingChained = "awaiting pixels, chained";

    private const string Settling = "settling";

    private const string SettlingChained = "settling, chained";

    private const string SettlingTold = "settling, failure told";

    private const string NoLease = "inactive";

    private const string NewPinch = "tracking g2 1x; begins; shows 1x";

    private const string Ends = "inactive; ends";

    private const string RestoresAndEnds = "inactive; restores; ends";

    private const string TellsAndEnds = "inactive; tells; ends";

    private const string CancelsAndEnds = "inactive; cancels; ends";

    private const string CancelsRestoresAndEnds = "inactive; cancels; restores; ends";

    private const string TellsCancelsAndEnds = "inactive; tells; cancels; ends";

    private const string TrackingAt2 = "tracking g1 2x asked";

    private const string AwaitingAt2 = "awaiting g1 2x c5";

    private const string BorrowedAt2 = "awaiting g1 2x c5 borrowed";

    private const string ChainedAt3 = "awaiting g1 3x c5 from 2x";

    private const string SettlingAt2 = "settling g1 2x c5";

    private const string SettledAt3 = "settling g1 3x c5 from 2x";

    private const string ToldAt2 = "settling g1 2x c5 told";

    private const string Arrived2 = "tracking g1 2x asked; shows 2x";

    private const string StartedHere = "a pinch began on the lease's page";

    private const string StartedElsewhere = "a pinch began on another page";

    private const string Moved = "moved";

    private const string Zoomed = "zoomed in";

    private const string ZoomedWhileTheUserCaptures = "zoomed in while the user's freeze is on its way";

    private const string CaptureAsked = "capture asked";

    private const string PixelsCame = "capture retired with pixels";

    private const string PixelsLost = "capture retired without pixels";

    private const string Lifted = "lifted";

    private const string Cancelled = "cancelled";

    private const string RevokedStale = "revoked, pixels stale";

    private const string Revoked = "revoked";

    private const string FailureFound = "failure found";
}
