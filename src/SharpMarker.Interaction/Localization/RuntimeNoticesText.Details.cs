namespace SharpMarker.Interaction.Localization;

public abstract partial class RuntimeNoticesText
{
    public abstract string Pasted( int count );

    public abstract string CopiedCharacters( int count, bool unreadable );

    public abstract string PreviousShortcut( string keys, bool removed );

    public abstract string NoShortcut { get; }

    public abstract string UndoProgress( int done, int total );

    public abstract string RedoProgress( int done, int total );
}

public sealed partial class EnglishRuntimeNoticesText
{
    private readonly string _pastedOne;

    private readonly string _pastedMany;

    public override string Pasted( int count ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         count == 1 ? _pastedOne : _pastedMany, count );

    private readonly string _copiedOne;

    private readonly string _copiedMany;

    private readonly string _unreadable;

    public override string CopiedCharacters( int count, bool unreadable ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, count == 1 ? _copiedOne : _copiedMany,
              count, unreadable ? _unreadable : "" );

    private readonly string _removedKeys;

    private readonly string _previousKeys;

    public override string PreviousShortcut( string keys, bool removed ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, removed ? _removedKeys : _previousKeys, keys );

    public override string NoShortcut { get; }

    private readonly string _undoProgress;

    public override string UndoProgress( int done, int total ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         _undoProgress, done, total );

    private readonly string _redoProgress;

    public override string RedoProgress( int done, int total ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         _redoProgress, done, total );
}
