namespace SharpMarker.Configurator;

/// <summary>Selected text for the Keybindings controls and their feedback.</summary>
public abstract partial class KeybindingsText
{
    public abstract SharpMarker.Config.DragShortcutText Drags { get; }

    public abstract string ListSeparator { get; }

    public abstract string Title { get; }

    public abstract string UnsupportedTitle { get; }

    public abstract string UnsupportedKnown { get; }

    public abstract string UnsupportedUnknown { get; }

    public abstract string Remove { get; }

    public abstract string Search { get; }

    public abstract string SearchPlaceholder { get; }

    public abstract string NoKeyHint { get; }

    public abstract string Find { get; }

    public abstract string ClearFind { get; }

    public abstract string ResetShown { get; }

    public abstract string ResetAll { get; }

    public abstract string Reset { get; }

    public abstract string Cancel { get; }

    public abstract string Apply { get; }

    public abstract string All { get; }

    public abstract string Modified { get; }

    public abstract string Conflicts { get; }

    public abstract string Unbound { get; }

    public abstract string Conflict { get; }

    public abstract string Invalid { get; }

    public abstract string Keep { get; }

    public abstract string KeepTip { get; }

    public abstract string EditAsText { get; }

    public abstract string NoShortcut { get; }

    public abstract string NoDefault { get; }

    public abstract string RecordingPrompt { get; }

    public abstract string Waiting { get; }

    public abstract string ChipTip { get; }

    public abstract string TextLabel { get; }

    public abstract string TextPlaceholder { get; }

    public abstract string Replace { get; }

    public abstract string ReplaceTip { get; }

    public abstract string CancelTip { get; }

    public abstract string Swap { get; }

    public abstract string Show { get; }

    public abstract string NoModified { get; }

    public abstract string NoConflicts { get; }

    public abstract string NoUnbound { get; }

    public abstract string NoBindings { get; }

    public abstract string SuperRefusal { get; }

    public abstract string PrimaryMouseRefusal { get; }

    public abstract string EmptyBinding { get; }

    public abstract string NoTokens { get; }

    public abstract string UnsupportedTitleFor( string id );

    public abstract string RemoveItem( string value );

    public abstract string AddShortcut( string label );

    public abstract string ResetShortcut( string label );

    public abstract string EditShortcuts( string label );

    public abstract string KeepShortcut( string label );

    public abstract string CommandId( string id );

    public abstract string DefaultCaption( string chords );

    public abstract string ResetDefault( string chords );

    public abstract string RecordingName( string label );

    public abstract string ChipName( string chord, string label );

    public abstract string ShowingChord( string chord );

    public abstract string FilterCount( string label, int count );

    public abstract string ShownCount( int count );

    public abstract string GoTo( string category );

    public abstract string NoSearchMatch( string query );

    public abstract string NoChordMatch( string chord );

    public abstract string SwapTip( string label );

    public abstract string ShowCommand( string label );

    public abstract string ScrollTo( string label );

    public abstract string ConflictSentence( string chord, string names );

    public abstract string ListLast( string first, string last );

    public abstract string CannotBind( string key );

    public abstract string ShiftRefusal( string token );

    public abstract string RecorderRefusal( string reason );

    public abstract string MultipleKeys( string input );

    public abstract string UnsupportedKey( string token );

    public abstract string NoKey( string input );

    public abstract string TextProblem( string token, string reason );

    public abstract string UnknownCommand( string id );

    public abstract string UnsupportedBinding( string label, string input );

    public abstract string ExplicitCollision( string chord, string label, string winner );

    public abstract string DefaultCollision( string chord, string label, string winner );

    public abstract string ResetOne( int count );

    public abstract string ResetMany( int count );

    public abstract string ResetOneTaking( int count, string chords );

    public abstract string ResetManyTaking( int count, string chords );

}
