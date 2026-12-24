using System.Text.Json.Nodes;
using Avalonia.Controls;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// What the window asks of a section's page, whichever page it is. The window builds a page when it first shows and builds every built page
/// again on a rebuild, as a language switch does; it asks the page to show the session's markers and issues, to reveal a setting, to
/// describe a value for the Changed view, to drop what it offered when the pane leaves it, to redraw for a new display scaling, and for the
/// drafts a language switch carries to the page built in the new words. A page with nothing to do for one of these keeps the default.
/// </summary>
internal interface ISettingsPage : IDisposable
{
    /// <summary>The page as the pane shows it.</summary>
    Control View { get; }

    /// <summary>The generated rows the page shows, which the window brings up to date after an edit; none for a page without any.</summary>
    GeneratedSettingsPage? Rows => null;

    /// <summary>Brings a setting or a card of the page into view, focuses it and spotlights it; says whether the page took it.</summary>
    bool Reveal( string key ) => false;

    /// <summary>A value of a setting as the page describes it, as the Changed view shows it; none to leave it to the window.</summary>
    string? Describe( string key, JsonNode? value ) => null;

    /// <summary>Shows what differs from the defaults, the issues that stop a save, and the page's reset, as the session holds them now.</summary>
    void Refresh( SettingsSession session )
    {
    }

    /// <summary>The pane leaves the page: what the page offered for a moment, such as an undo, goes.</summary>
    void Leave( )
    {
    }

    /// <summary>The display scaling changed: the page's previews render again.</summary>
    void Rescale( )
    {
    }

    /// <summary>
    /// What is wrong with each draft that the page shows and the document could not take. Such a draft is unsaved, and it stops a save, which
    /// would write the last usable value in its place.
    /// </summary>
    IEnumerable<SaveProblem> DraftProblems => [];

    /// <summary>The page's own drafts, which a language switch carries to the page built in the new words; none for a page without any.</summary>
    object? CaptureDrafts( ) => null;

    /// <summary>Takes back the drafts the page built in the old words captured.</summary>
    void RestoreDrafts( object drafts )
    {
    }

    void IDisposable.Dispose( )
    {
    }
}
