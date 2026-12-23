using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A showing across three monitors side by side for the monitor policy's tests, and the display owner that hosts them: A, B and C at x =
/// 0, 400 and 800, on outputs 1, 2 and 3, which match the roles "A", "B" and "C". The toolbar starts on A. What the policy asks the
/// owner to carry out is recorded, not carried out.
/// </summary>
internal sealed class MonitorPolicyFixture : IMonitorPolicyOwner
{
    public MonitorPolicyFixture( Session? session = null, string? pinned = null, Size2? size = null )
    {
        S = Scenario.Start( session: session, size: size ?? new( 400, 240 ) );
        S.App.ConfigureOutputs( "A", 3, views: 3 );
        Policy = new( S.App, Clock, this, ( ) => PagePerMonitor );
        Policy.Open( A );
        Policy.Join( B );
        Policy.Join( C );
        Policy.ShareCanvas( );
        Policy.TakeArrangement( new( [new( 1, "A" ), new( 2, "B" ), new( 3, "C" )] ) { ToolbarRole = pinned } );
    }

    public Scenario S { get; }

    public MonitorPolicy<StandInHost> Policy { get; }

    public StandInHost A { get; } = new( "A", new( 0, 0 ), 1 );

    public StandInHost B { get; } = new( "B", new( 400, 0 ), 2 );

    public StandInHost C { get; } = new( "C", new( 800, 0 ), 3 );

    /// <summary>The clock the pointer's rest is measured by, which only a test moves on.</summary>
    public ManualTimeProvider Clock { get; } = new( );

    /// <summary>Whether something ties the toolbar to its monitor, as the display owner answers now.</summary>
    public bool IsOutputBusy { get; set; }

    /// <summary>Whether each monitor keeps a page of its own, as the setting says now.</summary>
    public bool PagePerMonitor { get; set; }

    /// <summary>The outcomes the policy asked the owner to carry out, in order.</summary>
    public List<Outcome> Performed { get; } = [];

    public void Perform( Outcome outcome ) => Performed.Add( outcome );

    /// <summary>A session with <paramref name="pages"/> added to the first one, each with a history, the first still active.</summary>
    public static Session WithPages( params Scene[] pages )
    {
        var initial = Session.Create( );

        return initial with
        {
            Document = initial.Document with { Scenes = initial.Document.Scenes.AddRange( pages ) },
            Histories = pages.Aggregate( initial.Histories, ( histories, page ) => histories.SetItem( page.Id, SceneHistory.Empty ) )
        };
    }
}
