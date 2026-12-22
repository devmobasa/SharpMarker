using System.Collections.Immutable;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// The two documents the Settings window edits, together: the settings and the style library beside them, the save session over both, the
/// snapshot every refresh after an edit shares, and the guard that tells a control made by an earlier build or before a load from one that
/// still shows the documents. The window shows what this holds and asks it before it saves, reloads or writes an edit.
/// </summary>
internal sealed class SettingsSession
{
    private ConfigSnapshot? _snapshot;

    private (StyleLibrary Library, ImmutableArray<PresetIssue> Issues)? _styleIssues;

    /// <summary>Whether the window shows a setting, when it hides some, as the Windows preview does; the snapshots count the changes of those.</summary>
    private readonly Func<string, string, bool>? _shown;

    /// <summary>The edit of one setting that goes on: its section before the edit's first value, and as its last value left it.</summary>
    private (string Section, string Key, JsonObject Start, JsonObject Result)? _edit;

    private SettingsVersion? _foundConfig;

    private SettingsVersion? _foundStyles;

    internal SettingsSession( ConfigurationDocument document, StyleLibraryDocument styles, Func<string, string, bool>? shown = null )
    {
        Document = document;
        Styles = styles;
        _shown = shown;
    }

    internal ConfigurationDocument Document { get; }

    internal StyleLibraryDocument Styles { get; }

    /// <summary>The save bar's lifecycle: editing, asking whether to close, saving, reading or closing; only <see cref="Go"/> changes it.</summary>
    internal SaveSession Save { get; private set; } = new SaveSession.Editing( );

    /// <summary>
    /// How many times the window built its pages from the documents. A setting's control belongs to the build that made it and to the
    /// documents' content then, and what it reports after a later build or load edits nothing.
    /// </summary>
    internal int Builds { get; private set; }

    /// <summary>Whether either document holds edits the files do not.</summary>
    internal bool IsDirty => Document.Dirty || Styles.Dirty;

    /// <summary>Whether a save, a reload or a discard may start now: none is written or read and the window is not closing.</summary>
    internal bool AcceptsSave => Save is SaveSession.Editing or SaveSession.AskingToClose;

    /// <summary>The snapshot of the document's current configuration, which every refresh after an edit shares.</summary>
    internal ConfigSnapshot Snapshot
    {
        get
        {
            var config = Document.Config;
            if ( _snapshot is null || !ReferenceEquals( _snapshot.Config, config ) )
            {
                _snapshot = new ConfigSnapshot( config, _snapshot, _shown );
            }

            return _snapshot;
        }
    }

    /// <summary>A new build of the pages starts: every control made before it now reports to nothing.</summary>
    internal void StartBuild( ) => Builds++;

    /// <summary>
    /// Whether a control made now still shows what the documents hold: no later build has replaced it and neither the settings nor the style
    /// library has taken content from its file since. The generated rows' change handler and the pages with editors of their own ask it
    /// before they write, so a report that outlives its control, as a text box's does, edits nothing.
    /// </summary>
    internal Func<bool> CurrentBuild( )
    {
        var build = Builds;
        var loads = Document.Loads;
        var styleLoads = Styles.Loads;

        return ( ) => build == Builds && loads == Document.Loads && styleLoads == Styles.Loads;
    }

    /// <summary>What stops the style library from being saved: each problem with the card it belongs to, worked out once per library.</summary>
    internal ImmutableArray<PresetIssue> StyleIssues( )
    {
        var library = Styles.Library;
        if ( _styleIssues is not { } known || !ReferenceEquals( known.Library, library ) )
        {
            known = (library, PresetsValidation.Diagnose( library ));
            _styleIssues = known;
        }

        return known.Issues;
    }

    /// <summary>
    /// Writes one setting into the draft. Only the edited section is read back, from a copy of its JSON, so every other section stays the
    /// same instance. One setting can limit another, as the maximum thickness does the default thickness, and the draft holds every value on
    /// the way to the one meant, such as the 4 of a typed 40. So the values of one control apply to the section as it was before the first of
    /// them, until <see cref="EndEdit"/> or another change of the section.
    /// </summary>
    internal void Edit( string section, string key, JsonNode? edited )
    {
        var start = StartOfEdit( section, key );
        var settings = start
            .DeepClone( )
            .AsObject( );

        settings[key] = edited;
        Document.Update( config => SettingsJson.With( config, section, settings ) );
        _edit = new( section, key, start, Snapshot.Section( section ) );
    }

    /// <summary>
    /// The focus left the control that was edited: the value it holds is the one meant, with what it limits. A save takes the focus only
    /// while it runs, so an edit saved halfway goes on after it.
    /// </summary>
    internal void EndEdit( )
    {
        if ( Save is not SaveSession.Saving )
        {
            _edit = null;
        }
    }

    /// <summary>The section that a control's next value applies to: as the control found it, unless something else changed it since.</summary>
    private JsonObject StartOfEdit( string section, string key )
    {
        var current = Snapshot.Section( section );
        if ( _edit is { } edit && edit.Section == section && edit.Key == key && JsonNode.DeepEquals( edit.Result, current ) )
        {
            return edit.Start;
        }

        return current;
    }

    /// <summary>
    /// A save starts, which the caller asked <see cref="AcceptsSave"/> for: the session says it runs until <see cref="FinishSaving"/>.
    /// <paramref name="focus"/> names the control to focus again if the save rebuilds the window; a close question showing now shows again
    /// after the save if anything is left.
    /// </summary>
    internal SaveSession.Saving StartSaving( SaveRequest request, string? focus )
    {
        Go( new SaveSessionEvent.SaveStarted( request, focus ) );

        return ( SaveSession.Saving ) Save;
    }

    /// <summary>
    /// The save that runs has finished: <paramref name="complete"/> when it wrote everything it was asked to and left nothing unsaved. A
    /// close asked for, or taken back, while it ran changed whether the close question follows; the session holds that.
    /// </summary>
    internal void FinishSaving( bool complete, bool dirty ) => Go( new SaveSessionEvent.SaveFinished( complete, dirty ) );

    /// <summary>
    /// A close was asked for: it waits for the save that runs, or with unsaved edits for the close question, and says so; closing, or with
    /// nothing unsaved and no save running, it goes ahead. A close that waits for a save stops the process from ending mid-write, and the
    /// window closes once that save completes with nothing left unsaved.
    /// </summary>
    internal bool HoldClose( bool dirty )
    {
        Go( new SaveSessionEvent.CloseAsked( dirty ) );

        return Save.IsSaving || (dirty && Save.IsAskingToClose);
    }

    /// <summary>
    /// The close question asks only about something unsaved: once nothing is, as after a discard or a reload, it is taken back. Says whether
    /// the question shows.
    /// </summary>
    internal bool SettleCloseQuestion( bool dirty )
    {
        if ( !dirty )
        {
            Go( new SaveSessionEvent.NothingUnsaved( ) );
        }

        return Save.IsAskingToClose;
    }

    /// <summary>The close question is taken back; a save that runs no longer asks it again.</summary>
    internal void ContinueEditing( ) => Go( new SaveSessionEvent.KeepEditing( ) );

    /// <summary>
    /// Closes without saving, and says whether it may: while a save is being written it waits, as what it would discard may already be on
    /// its way to disk.
    /// </summary>
    internal bool CloseWithoutSaving( )
    {
        Go( new SaveSessionEvent.CloseWithoutSaving( ) );

        return Save is SaveSession.Closing;
    }

    /// <summary>
    /// A reload or a discard starts reading the files, unless a save or another read runs or the window is closing; says whether it may. The
    /// session reads until <see cref="ReadAsync"/> ends.
    /// </summary>
    internal bool StartReading( )
    {
        if ( !AcceptsSave )
        {
            return false;
        }

        Go( new SaveSessionEvent.ReadStarted( ) );

        return true;
    }

    /// <summary>The only writer of <see cref="Save"/>: the save session goes where its table says for the event.</summary>
    private void Go( SaveSessionEvent change ) => Save = Save.After( change );

    /// <summary>
    /// Writes the settings, then the style library, each when the request asks for it; each failure stays with its document, which keeps its
    /// edits. Reports whether every requested write succeeded and names the saved file when only one write succeeded.
    /// </summary>
    internal async Task<(bool Saved, string? PartialSaveFile)> WriteAsync( SaveRequest request )
    {
        bool? config = null;
        if ( request.Scope == SaveScope.Config || (request.Scope == SaveScope.Both && Document.Dirty) )
        {
            config = await Document.SaveAsync( request.Overwrite, request.ReplaceBrokenFile );
        }

        bool? styles = null;
        if ( request.Scope == SaveScope.Styles || (request.Scope == SaveScope.Both && Styles.Dirty) )
        {
            styles = await Styles.SaveAsync( request.Overwrite, request.ReplaceBrokenFile );
        }

        var partialSaveFile = (config, styles) switch
        {
            (true, false ) => PathNames.ConfigJson,
            (false, true ) => PathNames.StylesJson,
            _ => null
        };

        return (config != false && styles != false, partialSaveFile);
    }

    /// <summary>
    /// Reads the files of <paramref name="scope"/> again, taking back their edits when <paramref name="discard"/>; says whether either document
    /// took new text, which the pages then show.
    /// </summary>
    internal Task<bool> ReadAgainAsync( SaveScope scope, bool discard ) => ReadAsync( ( ) => ReloadAsync( scope, discard ) );

    /// <summary>Whether a file was found at another version than its document knows, which <see cref="FollowAsync"/> looks into.</summary>
    internal bool HasFoundChange => IsChange( _foundConfig, Document.Version ) || IsChange( _foundStyles, Styles.Version );

    /// <summary>The watch of the settings file found it at this version; the document's own save is found this way too.</summary>
    internal void FoundConfig( SettingsVersion? version ) => _foundConfig = version;

    internal void FoundStyles( SettingsVersion? version ) => _foundStyles = version;

    /// <summary>
    /// Follows each file that was found changed: its document takes it, or keeps its edits and reports the conflict. Says whether either
    /// document took new text. <paramref name="keep"/> when the pages hold something unsaved that the documents do not.
    /// </summary>
    internal async Task<bool> FollowAsync( bool keep )
    {
        var configChanged = IsChange( _foundConfig, Document.Version );
        var stylesChanged = IsChange( _foundStyles, Styles.Version );
        _foundConfig = null;
        _foundStyles = null;

        var config = configChanged && await Document.FollowAsync( keep );
        var styles = stylesChanged && await Styles.FollowAsync( keep );

        return config || styles;
    }

    private static bool IsChange( SettingsVersion? found, SettingsVersion? known ) => found is not null && found != known;

    private async Task<bool> ReloadAsync( SaveScope scope, bool discard )
    {
        var config = scope != SaveScope.Styles && await Document.ReloadAsync( discard );
        var styles = scope != SaveScope.Config && await Styles.ReloadAsync( discard );

        return config || styles;
    }

    /// <summary>
    /// Runs <paramref name="read"/>, which gives the documents new content and says whether either took it. The read that
    /// <see cref="StartReading"/> started ends here, whatever its outcome, and the close question that showed then shows again until a refresh
    /// finds nothing unsaved.
    /// </summary>
    internal async Task<bool> ReadAsync( Func<Task<bool>> read )
    {
        try
        {
            return await read( );
        }
        finally
        {
            Go( new SaveSessionEvent.ReadFinished( ) );
        }
    }
}
