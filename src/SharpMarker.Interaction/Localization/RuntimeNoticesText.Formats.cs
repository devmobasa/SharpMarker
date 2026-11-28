namespace SharpMarker.Interaction.Localization;

public abstract partial class RuntimeNoticesText
{
    public abstract string Picked( string value );

    public abstract string SkippedLockedObjectS( int skipped );

    public abstract string PaletteSize( int percent );

    public abstract string ToolbarSize( int percent );

    public abstract string PageLimitOfReached( int sceneLimit );

    public abstract string BoardLimitOfReached( int maxCount );

    public abstract string Imported( string name );

    public abstract string ImportedPdf( string name, int pages, int leftOut );

    public abstract string AlreadyItsShortcut( string display );

    public abstract string AlreadyRuns( string display, string label );

    public abstract string HasNoShortcutNow( string label );

    public abstract string NowRunsOn( string label, string after );

    public abstract string HasNoShortcut( string label );

    public abstract string ShortcutClearedWithPrevious( string label, string value );

    public abstract string NotResetCannotBeItsShortcut( string display );

    public abstract string NotResetConfigurationAlsoGives( string display, string label );

    public abstract string NotResetRunsNow( string display, string label );

    public abstract string AlreadyHasItsDefaultShortcut( string label );

    public abstract string ShortcutRestored( string label, string keys, string previous );

    public abstract string RunsNow( string display, string label );

    public abstract string NotChangedWouldBeRemovedFrom( string display, string label );

    public abstract string NotChangedWouldBeAddedTo( string display, string label );
}

public sealed partial class EnglishRuntimeNoticesText
{
    private readonly string _picked;

    private readonly string _skippedLockedObjectS;

    private readonly string _paletteSize;

    private readonly string _toolbarSize;

    private readonly string _pageLimitOfReached;

    private readonly string _boardLimitOfReached;

    private readonly string _imported;

    private readonly string _importedPdf;

    private readonly string _importedPdfPartly;

    private readonly string _isAlreadyItsShortcut;

    private readonly string _alreadyRuns;

    private readonly string _hasNoShortcutNow;

    private readonly string _nowRunsOn;

    private readonly string _hasNoShortcut;

    private readonly string _shortcutClearedWithPrevious;

    private readonly string _notResetCannotBeItsShortcut;

    private readonly string _notResetConfigurationAlsoGives;

    private readonly string _notResetRunsNow;

    private readonly string _alreadyHasItsDefaultShortcut;

    private readonly string _isBackTo;

    private readonly string _runsNow;

    private readonly string _notChangedWouldBeRemovedFrom;

    private readonly string _notChangedWouldBeAddedTo;

    public override string Picked( string value ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _picked, value );

    public override string SkippedLockedObjectS( int skipped ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _skippedLockedObjectS, skipped );

    public override string PaletteSize( int percent ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _paletteSize, percent );

    public override string ToolbarSize( int percent ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _toolbarSize, percent );

    public override string PageLimitOfReached( int sceneLimit ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _pageLimitOfReached, sceneLimit );

    public override string BoardLimitOfReached( int maxCount ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _boardLimitOfReached, maxCount );

    public override string ImportedPdf( string name, int pages, int leftOut ) => leftOut > 0
        ? string.Format( System.Globalization.CultureInfo.InvariantCulture, _importedPdfPartly, name, pages, leftOut )
        : string.Format( System.Globalization.CultureInfo.InvariantCulture, _importedPdf, name, pages );

    public override string Imported( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _imported, name );

    public override string AlreadyItsShortcut( string display ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _isAlreadyItsShortcut, display );

    public override string AlreadyRuns( string display, string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _alreadyRuns, display, label );

    public override string HasNoShortcutNow( string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _hasNoShortcutNow, label );

    public override string NowRunsOn( string label, string after ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _nowRunsOn, label, after );

    public override string HasNoShortcut( string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _hasNoShortcut, label );

    public override string ShortcutClearedWithPrevious( string label, string value ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _shortcutClearedWithPrevious, label, value );

    public override string NotResetCannotBeItsShortcut( string display ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _notResetCannotBeItsShortcut, display );

    public override string NotResetConfigurationAlsoGives( string display, string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _notResetConfigurationAlsoGives, display, label );

    public override string NotResetRunsNow( string display, string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _notResetRunsNow, display, label );

    public override string AlreadyHasItsDefaultShortcut( string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _alreadyHasItsDefaultShortcut, label );

    public override string ShortcutRestored( string label, string keys, string previous ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _isBackTo, label, keys, previous );

    public override string RunsNow( string display, string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _runsNow, display, label );

    public override string NotChangedWouldBeRemovedFrom( string display, string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _notChangedWouldBeRemovedFrom, display, label );

    public override string NotChangedWouldBeAddedTo( string display, string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _notChangedWouldBeAddedTo, display, label );
}
