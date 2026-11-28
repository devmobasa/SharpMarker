using Avalonia;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// What the page pane shows: the selected section's page, the Changed view, the search results, or a result opened from them with Back
/// and Forward. The selected section and the search box's words stay where they are kept; this says which of the four the pane shows,
/// which section the results are limited to, and what Back and Forward hold. <see cref="After"/> is the only way to another view.
/// </summary>
internal abstract record PaneView
{
    private PaneView( )
    {
    }

    /// <summary>The selected section's page.</summary>
    internal sealed record Section : PaneView;

    /// <summary>The settings that differ from their defaults, in every section.</summary>
    internal sealed record Changed : PaneView;

    /// <summary>The results of the box's words, limited to the section <paramref name="Scope"/> when set; Forward opens <paramref name="Ahead"/>.</summary>
    internal sealed record Results( string? Scope, SearchResult? Ahead ) : PaneView;

    /// <summary>
    /// A section's page opened from the results, which keep their words and scope; Back returns to them scrolled to
    /// <paramref name="ResultsOffset"/> with <paramref name="Result"/> focused.
    /// </summary>
    internal sealed record Opened( string? Scope, SearchResult Result, Vector ResultsOffset ) : PaneView;

    /// <summary>The section the results are limited to, kept while the results or a result opened from them show.</summary>
    internal string? ResultsScope => this switch
    {
        Results results => results.Scope,
        Opened opened => opened.Scope,
        _ => null
    };

    /// <summary>
    /// The view an event leads to. Editing the query starts the results afresh, which clears Forward; clearing it leaves for the selected
    /// section, and the words "changed" or "modified" show Changed. Choosing a scope shows its results; opening a result keeps the query for
    /// Back, which returns to the results with Forward to that result. A section chosen with the box empty shows its page, and while a result
    /// is open or the results show, the pane keeps them. Changed shows Changed, and a scope the results no longer reach is lifted.
    /// </summary>
    internal PaneView After( PaneEvent change ) => change switch
    {
        PaneEvent.QueryEdited { Changed: true } => new Changed( ),
        PaneEvent.QueryEdited { Words: true } => new Results( ResultsScope, null ),
        PaneEvent.QueryEdited => new Section( ),
        PaneEvent.ScopeChosen chosen => new Results( chosen.Scope, null ),
        PaneEvent.ResultOpened opened => new Opened( ResultsScope, opened.Result, opened.ResultsOffset ),
        PaneEvent.Back when this is Opened opened => new Results( opened.Scope, opened.Result ),
        PaneEvent.SectionChosen when this is Results or Opened => this,
        PaneEvent.SectionChosen => new Section( ),
        PaneEvent.ChangedChosen => new Changed( ),
        PaneEvent.ScopeLifted when this is Results results => results with { Scope = null },
        PaneEvent.ScopeLifted when this is Opened opened => opened with { Scope = null },
        _ => this
    };
}

/// <summary>What changes the page pane's view; <see cref="PaneView.After"/> says where each leads.</summary>
internal abstract record PaneEvent
{
    private PaneEvent( )
    {
    }

    /// <summary>The search box's text changed: it has words to search for, or it asks for Changed, or neither once cleared.</summary>
    internal sealed record QueryEdited( bool Words, bool Changed ) : PaneEvent;

    /// <summary>A scope was chosen in the sidebar: one section, or every section for null.</summary>
    internal sealed record ScopeChosen( string? Scope ) : PaneEvent;

    /// <summary>A result was opened from the results, which were scrolled to <paramref name="ResultsOffset"/>.</summary>
    internal sealed record ResultOpened( SearchResult Result, Vector ResultsOffset ) : PaneEvent;

    /// <summary>Back: Alt+Left, the mouse's back button or the Back button above the page.</summary>
    internal sealed record Back : PaneEvent;

    /// <summary>A section was chosen, from the sidebar, a link or a fix.</summary>
    internal sealed record SectionChosen : PaneEvent;

    /// <summary>Changed was chosen in the sidebar.</summary>
    internal sealed record ChangedChosen : PaneEvent;

    /// <summary>The results no longer reach the scope's section.</summary>
    internal sealed record ScopeLifted : PaneEvent;
}
