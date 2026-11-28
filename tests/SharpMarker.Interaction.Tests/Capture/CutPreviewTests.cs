using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of a review's cut preview against every event: clearing the cuts leaves none, starting work prepares it, the awaited work's
/// image makes it ready and its failure or timeout makes it failed, and a stale result or timeout changes nothing. None throws.
/// </summary>
public sealed class CutPreviewTests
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
    public void EachStateAnswersEachEventAsTheTableSays( string state, string change, string expected )
    {
        var after = State( state )
            .After( Event( change ) );

        Assert.Equal( expected, Describe( after ) );
        Assert.Equal( expected is None or Ready, after.Usable );
    }

    private static readonly OperationId Awaited = new( 1 );

    private static readonly OperationId Other = new( 2 );

    private static readonly ReviewImage Image = new( new byte[] { 1 }, new byte[] { 2 }, 4, 3, new DiagnosticWorkerNotice( "Cuts" ) );

    private static readonly string[] Events = [Cleared, StartedOther, PreparedImage, PreparedFailure, StalePrepared, TimedOut, StaleTimedOut];

    private static readonly Dictionary<string, string[]> Expected = new( )
    {
        [None] = [None, PreparingOther, None, None, None, None, None],
        [Preparing] = [None, PreparingOther, Ready, Failed, Preparing, Failed, Preparing],
        [Ready] = [None, PreparingOther, Ready, Ready, Ready, Ready, Ready],
        [Failed] = [None, PreparingOther, Failed, Failed, Failed, Failed, Failed]
    };

    private static CutPreview State( string state ) => state switch
    {
        Preparing => CutPreview.None.After( CutPreviewEvent.Started( Awaited ) ),
        Ready => State( Preparing )
            .After( CutPreviewEvent.Prepared( Awaited, Image ) ),
        Failed => CutPreview.Failed,
        _ => CutPreview.None
    };

    private static CutPreviewEvent Event( string change ) => change switch
    {
        Cleared => CutPreviewEvent.Cleared,
        StartedOther => CutPreviewEvent.Started( Other ),
        PreparedImage => CutPreviewEvent.Prepared( Awaited, Image ),
        PreparedFailure => CutPreviewEvent.Prepared( Awaited, null ),
        StalePrepared => CutPreviewEvent.Prepared( Other, Image ),
        TimedOut => CutPreviewEvent.TimedOut( Awaited ),
        _ => CutPreviewEvent.TimedOut( Other )
    };

    private static string Describe( CutPreview preview ) => preview switch
    {
        CutPreview.Uncut => None,
        CutPreview.Preparing { Work.Value: 1 } => Preparing,
        CutPreview.Preparing { Work.Value: 2 } => PreparingOther,
        CutPreview.Ready ready when ReferenceEquals( ready.Image, Image ) => Ready,
        CutPreview.Failure => Failed,
        _ => "unexpected"
    };

    private const string None = "none";

    private const string Preparing = "preparing the awaited work";

    private const string PreparingOther = "preparing other work";

    private const string Ready = "ready";

    private const string Failed = "failed";

    private const string Cleared = "cuts cleared";

    private const string StartedOther = "other work started";

    private const string PreparedImage = "awaited work prepared an image";

    private const string PreparedFailure = "awaited work failed";

    private const string StalePrepared = "other work prepared an image";

    private const string TimedOut = "awaited work timed out";

    private const string StaleTimedOut = "other work timed out";
}
