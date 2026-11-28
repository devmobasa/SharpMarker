using Avalonia;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Where each event leads the page pane from each of its four views; nothing else changes the view.</summary>
public sealed class PaneViewTests
{
    private const string Drawing = SettingsCatalogNames.Drawing;

    private const string Capture = SettingsCatalogNames.Capture;

    private static readonly SearchResult Left = Result( "pen" );

    private static readonly SearchResult Shown = Result( "eraser" );

    private static readonly SearchResult Chosen = Result( "marker" );

    private static readonly Vector Before = new( 0, 40 );

    private static readonly Vector Now = new( 0, 10 );

    [Fact]
    public void EachEventLeadsFromEachViewWhereTheTableSays( )
    {
        PaneView section = new PaneView.Section( );
        PaneView changed = new PaneView.Changed( );
        PaneView results = new PaneView.Results( Drawing, Left );
        PaneView opened = new PaneView.Opened( Drawing, Shown, Before );
        PaneEvent[] events =
        [
            new PaneEvent.QueryEdited( Words: true, Changed: false ),
            new PaneEvent.QueryEdited( Words: true, Changed: true ),
            new PaneEvent.QueryEdited( Words: false, Changed: false ),
            new PaneEvent.ScopeChosen( Capture ),
            new PaneEvent.ResultOpened( Chosen, Now ),
            new PaneEvent.Back( ),
            new PaneEvent.SectionChosen( ),
            new PaneEvent.ChangedChosen( ),
            new PaneEvent.ScopeLifted( )
        ];

        // Each row lists the view each event above leads to, in the same order.
        (PaneView From, PaneView[] To)[] table =
        [
            (section, [Results( null, null ), changed, section, Results( Capture, null ), Opened( null ), section, section, changed, section]),
            (changed, [Results( null, null ), changed, section, Results( Capture, null ), Opened( null ), changed, section, changed, changed]),
            (results, [Results( Drawing, null ), changed, section, Results( Capture, null ), Opened( Drawing ), results, results, changed,
                Results( null, Left )]),
            (opened, [Results( Drawing, null ), changed, section, Results( Capture, null ), Opened( Drawing ), Results( Drawing, Shown ), opened,
                changed, new PaneView.Opened( null, Shown, Before )])
        ];

        foreach ( var (from, expected) in table )
        {
            Assert.Equal( events.Length, expected.Length );
            for ( var index = 0; index < events.Length; index++ )
            {
                var after = from.After( events[index] );
                Assert.True( Equals( expected[index], after ), $"{from} after {events[index]}: expected {expected[index]}, got {after}" );
            }
        }
    }

    [Fact]
    public void OnlyTheResultsAndAResultOpenedFromThemKeepAScope( )
    {
        Assert.Null( new PaneView.Section( ).ResultsScope );
        Assert.Null( new PaneView.Changed( ).ResultsScope );
        Assert.Equal( Drawing, new PaneView.Results( Drawing, null ).ResultsScope );
        Assert.Equal( Drawing, new PaneView.Opened( Drawing, Shown, Before ).ResultsScope );
    }

    private static PaneView Results( string? scope, SearchResult? ahead ) => new PaneView.Results( scope, ahead );

    private static PaneView Opened( string? scope ) => new PaneView.Opened( scope, Chosen, Now );

    private static SearchResult Result( string key ) => new( Drawing, SearchKind.Setting, key, "", key, key );
}
