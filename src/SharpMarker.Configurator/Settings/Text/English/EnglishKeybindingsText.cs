using System.Globalization;

namespace SharpMarker.Configurator;

/// <summary>The immutable English keybinding catalogue.</summary>
public sealed partial class EnglishKeybindingsText : KeybindingsText
{
    public override SharpMarker.Config.DragShortcutText Drags { get; }

    private readonly string _unsupportedTitleFor;

    private readonly string _removeItem;

    private readonly string _addShortcut;

    private readonly string _resetShortcut;

    private readonly string _editShortcuts;

    private readonly string _keepShortcut;

    private readonly string _commandId;

    private readonly string _defaultCaption;

    private readonly string _resetDefault;

    private readonly string _recordingName;

    private readonly string _chipName;

    private readonly string _showingChord;

    private readonly string _filterCount;

    private readonly string _shownCount;

    private readonly string _goTo;

    private readonly string _noSearchMatch;

    private readonly string _noChordMatch;

    private readonly string _swapTip;

    private readonly string _showCommand;

    private readonly string _scrollTo;

    private readonly string _conflictSentence;

    private readonly string _listLast;

    private readonly string _cannotBind;

    private readonly string _shiftRefusal;

    private readonly string _recorderRefusal;

    private readonly string _multipleKeys;

    private readonly string _unsupportedKey;

    private readonly string _noKey;

    private readonly string _textProblem;

    private readonly string _unknownCommand;

    private readonly string _unsupportedBinding;

    private readonly string _explicitCollision;

    private readonly string _defaultCollision;

    private readonly string _resetOne;

    private readonly string _resetMany;

    private readonly string _resetOneTaking;

    private readonly string _resetManyTaking;

    public EnglishKeybindingsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _transform = transform;
        Drags = new SharpMarker.Config.EnglishDragShortcutText( transform );
        ListSeparator = transform( ", " );
        Title = transform( "Keybindings" );
        UnsupportedTitle = transform( "Unsupported bindings" );
        UnsupportedKnown = transform( "This command cannot have a key binding." );
        UnsupportedUnknown = transform( "No command has this ID. Remove it to save the file without it." );
        Remove = transform( "Remove" );
        Search = transform( "Search keybindings" );
        SearchPlaceholder = transform( "Search by name, category or key" );
        NoKeyHint = transform( "A command with no key is still in the command palette: search for it there." );
        Find = transform( "Find by shortcut" );
        ClearFind = transform( "Clear the shortcut filter" );
        ResetShown = transform( "Reset shown" );
        ResetAll = transform( "Reset all keybindings" );
        Reset = transform( "Reset" );
        Cancel = transform( "Cancel" );
        Apply = transform( "Apply" );
        All = transform( "All" );
        Modified = transform( "Modified" );
        Conflicts = transform( "Conflicts" );
        Unbound = transform( "Unbound" );
        Conflict = transform( "Conflict" );
        Invalid = transform( "Invalid" );
        Keep = transform( "Keep it here" );
        KeepTip = transform( "Keep the shared shortcut on this command and take it from the others" );
        EditAsText = transform( "Edit as text" );
        NoShortcut = transform( "No shortcut" );
        NoDefault = transform( "none" );
        RecordingPrompt = transform( "Press keys… Esc cancels" );
        Waiting = transform( "…" );
        ChipTip = transform( "Click to record a different shortcut. Delete removes it." );
        TextLabel = transform( "Shortcuts as text, separated by commas or new lines" );
        TextPlaceholder = transform( "Ctrl+K, Alt+Escape" );
        Replace = transform( "Replace" );
        ReplaceTip = transform( "Replace the other shortcuts" );
        CancelTip = transform( "Leave the shortcuts as they are" );
        Swap = transform( "Swap" );
        Show = transform( "Show" );
        NoModified = transform( "No shortcut has been changed." );
        NoConflicts = transform( "No keybinding conflicts." );
        NoUnbound = transform( "Every command has a shortcut." );
        NoBindings = transform( "No keybindings." );
        SuperRefusal = transform( "Super cannot be part of a binding" );
        PrimaryMouseRefusal = transform( "The left, right and middle buttons draw and click; bind a side button instead" );
        EmptyBinding = transform( "Binding is empty." );
        NoTokens = transform( "Binding contains no tokens." );
        _unsupportedTitleFor = transform( "Unsupported binding · {0}" );
        _removeItem = transform( "Remove {0}" );
        _addShortcut = transform( "Add a shortcut for {0}" );
        _resetShortcut = transform( "Reset {0} to its default shortcut" );
        _editShortcuts = transform( "Edit {0} shortcuts as text" );
        _keepShortcut = transform( "Keep the shared shortcut on {0}" );
        _commandId = transform( "Command ID: {0}" );
        _defaultCaption = transform( "Default: {0}" );
        _resetDefault = transform( "Reset to default: {0}" );
        _recordingName = transform( "Recording a shortcut for {0}. Press the keys, or Esc to cancel." );
        _chipName = transform( "{0}, shortcut for {1}" );
        _showingChord = transform( "Showing commands bound to {0}" );
        _filterCount = transform( "{0}, {1}" );
        _shownCount = transform( "Reset shown ({0})" );
        _goTo = transform( "Go to {0}" );
        _noSearchMatch = transform( "No keybindings match “{0}”." );
        _noChordMatch = transform( "No command uses {0}." );
        _swapTip = transform( "Give {0} the shortcut this one had" );
        _showCommand = transform( "Show {0}" );
        _scrollTo = transform( "Scroll to {0}" );
        _conflictSentence = transform( "{0} is used by {1}." );
        _listLast = transform( "{0} and {1}" );
        _cannotBind = transform( "{0} cannot be bound" );
        _shiftRefusal = transform( "Shift turns {0} into another character, so the shortcut would never trigger" );
        _recorderRefusal = transform( "{0}. Try another key, or press Esc to cancel." );
        _multipleKeys = transform( "Multiple keys specified in binding '{0}'." );
        _unsupportedKey = transform( "Unsupported key '{0}'." );
        _noKey = transform( "No key specified in binding '{0}'." );
        _textProblem = transform( "{0}: {1}" );
        _unknownCommand = transform( "Unknown command: {0}" );
        _unsupportedBinding = transform( "{0}: unsupported binding '{1}'" );
        _explicitCollision = transform( "{0}: {1} conflicts with {2}; {2} wins (explicit binding)" );
        _defaultCollision = transform( "{0}: {1} conflicts with {2}; {2} wins (default binding)" );
        _resetOne = transform( "Reset {0} shortcut?" );
        _resetMany = transform( "Reset {0} shortcuts?" );
        _resetOneTaking = transform( "Reset {0} shortcut? This takes {1} from other commands." );
        _resetManyTaking = transform( "Reset {0} shortcuts? This takes {1} from other commands." );
    }

    public override string ListSeparator { get; }

    public override string Title { get; }

    public override string UnsupportedTitle { get; }

    public override string UnsupportedKnown { get; }

    public override string UnsupportedUnknown { get; }

    public override string Remove { get; }

    public override string Search { get; }

    public override string SearchPlaceholder { get; }

    public override string NoKeyHint { get; }

    public override string Find { get; }

    public override string ClearFind { get; }

    public override string ResetShown { get; }

    public override string ResetAll { get; }

    public override string Reset { get; }

    public override string Cancel { get; }

    public override string Apply { get; }

    public override string All { get; }

    public override string Modified { get; }

    public override string Conflicts { get; }

    public override string Unbound { get; }

    public override string Conflict { get; }

    public override string Invalid { get; }

    public override string Keep { get; }

    public override string KeepTip { get; }

    public override string EditAsText { get; }

    public override string NoShortcut { get; }

    public override string NoDefault { get; }

    public override string RecordingPrompt { get; }

    public override string Waiting { get; }

    public override string ChipTip { get; }

    public override string TextLabel { get; }

    public override string TextPlaceholder { get; }

    public override string Replace { get; }

    public override string ReplaceTip { get; }

    public override string CancelTip { get; }

    public override string Swap { get; }

    public override string Show { get; }

    public override string NoModified { get; }

    public override string NoConflicts { get; }

    public override string NoUnbound { get; }

    public override string NoBindings { get; }

    public override string SuperRefusal { get; }

    public override string PrimaryMouseRefusal { get; }

    public override string EmptyBinding { get; }

    public override string NoTokens { get; }

    public override string UnsupportedTitleFor( string id ) => string.Format( CultureInfo.InvariantCulture, _unsupportedTitleFor, id );

    public override string RemoveItem( string value ) => string.Format( CultureInfo.InvariantCulture, _removeItem, value );

    public override string AddShortcut( string label ) => string.Format( CultureInfo.InvariantCulture, _addShortcut, label );

    public override string ResetShortcut( string label ) => string.Format( CultureInfo.InvariantCulture, _resetShortcut, label );

    public override string EditShortcuts( string label ) => string.Format( CultureInfo.InvariantCulture, _editShortcuts, label );

    public override string KeepShortcut( string label ) => string.Format( CultureInfo.InvariantCulture, _keepShortcut, label );

    public override string CommandId( string id ) => string.Format( CultureInfo.InvariantCulture, _commandId, id );

    public override string DefaultCaption( string chords ) => string.Format( CultureInfo.InvariantCulture, _defaultCaption, chords );

    public override string ResetDefault( string chords ) => string.Format( CultureInfo.InvariantCulture, _resetDefault, chords );

    public override string RecordingName( string label ) => string.Format( CultureInfo.InvariantCulture, _recordingName, label );

    public override string ChipName( string chord, string label ) => string.Format( CultureInfo.InvariantCulture, _chipName, chord, label );

    public override string ShowingChord( string chord ) => string.Format( CultureInfo.InvariantCulture, _showingChord, chord );

    public override string FilterCount( string label, int count ) => string.Format( CultureInfo.InvariantCulture, _filterCount, label, count );

    public override string ShownCount( int count ) => string.Format( CultureInfo.InvariantCulture, _shownCount, count );

    public override string GoTo( string category ) => string.Format( CultureInfo.InvariantCulture, _goTo, category );

    public override string NoSearchMatch( string query ) => string.Format( CultureInfo.InvariantCulture, _noSearchMatch, query );

    public override string NoChordMatch( string chord ) => string.Format( CultureInfo.InvariantCulture, _noChordMatch, chord );

    public override string SwapTip( string label ) => string.Format( CultureInfo.InvariantCulture, _swapTip, label );

    public override string ShowCommand( string label ) => string.Format( CultureInfo.InvariantCulture, _showCommand, label );

    public override string ScrollTo( string label ) => string.Format( CultureInfo.InvariantCulture, _scrollTo, label );

    public override string ConflictSentence( string chord, string names ) => string.Format( CultureInfo.InvariantCulture, _conflictSentence, chord, names );

    public override string ListLast( string first, string last ) => string.Format( CultureInfo.InvariantCulture, _listLast, first, last );

    public override string CannotBind( string key ) => string.Format( CultureInfo.InvariantCulture, _cannotBind, key );

    public override string ShiftRefusal( string token ) => string.Format( CultureInfo.InvariantCulture, _shiftRefusal, token );

    public override string RecorderRefusal( string reason ) => string.Format( CultureInfo.InvariantCulture, _recorderRefusal, reason );

    public override string MultipleKeys( string input ) => string.Format( CultureInfo.InvariantCulture, _multipleKeys, input );

    public override string UnsupportedKey( string token ) => string.Format( CultureInfo.InvariantCulture, _unsupportedKey, token );

    public override string NoKey( string input ) => string.Format( CultureInfo.InvariantCulture, _noKey, input );

    public override string TextProblem( string token, string reason ) => string.Format( CultureInfo.InvariantCulture, _textProblem, token, reason );

    public override string UnknownCommand( string id ) => string.Format( CultureInfo.InvariantCulture, _unknownCommand, id );

    public override string UnsupportedBinding( string label, string input ) => string.Format( CultureInfo.InvariantCulture, _unsupportedBinding, label, input );

    public override string ExplicitCollision( string chord, string label, string winner ) =>
        string.Format( CultureInfo.InvariantCulture, _explicitCollision, chord, label, winner );

    public override string DefaultCollision( string chord, string label, string winner ) =>
        string.Format( CultureInfo.InvariantCulture, _defaultCollision, chord, label, winner );

    public override string ResetOne( int count ) => string.Format( CultureInfo.InvariantCulture, _resetOne, count );

    public override string ResetMany( int count ) => string.Format( CultureInfo.InvariantCulture, _resetMany, count );

    public override string ResetOneTaking( int count, string chords ) => string.Format( CultureInfo.InvariantCulture, _resetOneTaking, count, chords );

    public override string ResetManyTaking( int count, string chords ) => string.Format( CultureInfo.InvariantCulture, _resetManyTaking, count, chords );

}
