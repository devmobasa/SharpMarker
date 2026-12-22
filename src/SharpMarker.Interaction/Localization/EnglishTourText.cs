using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishTourText : TourText
{
    private readonly string _plain;

    private readonly string _red;

    private readonly string _size;

    private readonly string _both;

    private readonly string _draw;

    private readonly string _drawAndClear;

    private readonly string _hideWithKey;

    private readonly string _hide;

    private readonly string _position;

    private readonly string _tip;

    private readonly string _continueHint;

    private readonly string _paletteTip;

    public EnglishTourText( Func<string, string>? transform = null ) : base( transform, TitleCaptions, GoalCaptions, BodyCaptions, DiscoveryCaptions )
    {
        transform ??= static value => value;
        _plain = transform( "Pick both on the toolbar or in a menu." );
        _red = transform( "Pick both on the toolbar or in a menu, or press {0} for red." );
        _size = transform( "Pick both on the toolbar or in a menu and {0} or {1} for the size." );
        _both = transform( "Pick both on the toolbar or in a menu, or press {0} for red and {1} or {2} for the size." );
        _draw = transform( "Circle the mistake on the practice board, then undo your mark." );
        _drawAndClear = transform( "Circle the mistake on the practice board, then undo your mark. {0} clears all your drawings, and undo brings them back." );
        _hideWithKey = transform( "Press Escape to hide the overlay. Press {0} to open it again and see your shortcuts." );
        _hide = transform( "Press Escape to hide the overlay. To open it again, start Wayscriber from the app launcher or its tray icon." );
        _position = transform( "Tour · {0} of {1}" );
        _tip = transform( "Tip: {0} runs {1}" );
        _paletteTip = transform( "Tip: press {0} and type {1}" );
        TouchTapUndo = transform( "Tap with two fingers to undo." );
        Completed = transform( "Tour complete · Replay the tour from the command palette" );
        Skipped = transform( "Tour skipped · Replay the tour from the command palette" );
        Finish = transform( "Done" );
        Next = transform( "Next" );
        Back = transform( "Back" );
        ReadyTitle = transform( "Wayscriber is ready" );
        ReadyBody = transform( "Open the command palette to find more tools." );
        ReadyAtLogin = transform( "Wayscriber starts at login. Open the command palette to find more tools." );
        ShowHideOverlay = transform( "Show or hide overlay" );
        Unbound = transform( "No shortcut" );
        TryAgain = transform( "Try again" );
        SetupPosition = transform( "First run" );
        PermissionTitle = transform( "Screen Recording · 0 of 1 granted" );
        PermissionBody = transform( "Wayscriber reads your screen for screenshots and drawing tools and processes the pixels on this Mac." );
        PermissionAllow = transform( "Allow…" );
        ImportTitle = transform( "Bring your Wayscriber 0.9 work" );
        ImportCopied = transform( "Copied the import instructions." );
        ImportCopyCommand = transform( "Copy command" );
        ImportCopyPrompt = transform( "Copy prompt" );
        ImportSkip = transform( "Skip import" );
        _importPreview = transform(
            "Dry run found {0} settings and {1} drawings. Your 0.9 files stay in place. Set up custom boards and old toolbar layouts by hand." );
        _importPrompt = transform( "Preview my Wayscriber 0.9 import with {1}. Show me the report and wait for my approval before running {0}." );
        _integrationProgress = transform( "Desktop integration · {0} of {1} done" );
        PracticeBoard = transform( "Practice board" );
        PracticeSample = transform( "4 + 3 = 8" );
        _continueHint = transform( "{0} · Space" );
        Skip = transform( "Skip tour" );
        GotIt = transform( "Got it" );
        BackgroundStep = new( IntegrationProgress( 0 ), [], true );
        BackgroundBody = transform( "Set up the service, desktop entry and shortcut. Press Y to install the service and desktop entry now." );
        IntegrationSetup = transform( "Set up…" );
        BackgroundLater = transform( "Set up background mode later in Settings › Background." );
        BackgroundDaemonDisabled = transform( "Daemon mode is disabled. Enable it in Settings › Daemon first." );
        _backgroundSucceeded = transform( "Background mode enabled for the next login. Service file: {0}" );
        _backgroundFailed = transform( "Background mode could not be enabled: {0}" );
    }

    public override string TouchTapUndo { get; }

    public override string Completed { get; }

    public override string Skipped { get; }

    public override string Finish { get; }

    public override string Next { get; }

    public override string Back { get; }

    public override string ReadyTitle { get; }

    public override string ReadyBody { get; }

    public override string ReadyAtLogin { get; }

    public override string ShowHideOverlay { get; }

    public override string Unbound { get; }

    public override string TryAgain { get; }

    public override string SetupPosition { get; }

    public override string PermissionTitle { get; }

    public override string PermissionBody { get; }

    public override string PermissionAllow { get; }

    public override string ImportTitle { get; }

    public override string ImportCopied { get; }

    public override string ImportCopyCommand { get; }

    public override string ImportCopyPrompt { get; }

    public override string ImportSkip { get; }

    private readonly string _importPreview;

    private readonly string _importPrompt;

    public override string ImportPreview( int settings, int drawings ) => string.Format( CultureInfo.InvariantCulture, _importPreview, settings, drawings );

    public override string ImportPrompt( string command, string dryRun ) =>
        string.Format( CultureInfo.InvariantCulture, _importPrompt, command, dryRun );

    private readonly string _integrationProgress;

    public override string IntegrationProgress( int done ) => string.Format( CultureInfo.InvariantCulture, _integrationProgress, done, IntegrationPartCount );

    public override string PracticeBoard { get; }

    public override string PracticeSample { get; }

    public override string ContinueHint( string action ) => string.Format( CultureInfo.InvariantCulture, _continueHint, action );

    public override string Skip { get; }

    public override string GotIt { get; }

    public override string ColorAndSizeBody( string? red, string? larger, string? smaller )
    {
        if ( larger is not null && smaller is not null )
        {
            return SizeBody( red, larger, smaller );
        }

        return red is null ? _plain : string.Format( CultureInfo.InvariantCulture, _red, red );
    }

    public override string DrawBody( string? clear ) =>
        clear is null ? _draw : string.Format( CultureInfo.InvariantCulture, _drawAndClear, clear );

    public override string HideBody( string? showHide ) =>
        showHide is null ? _hide : string.Format( CultureInfo.InvariantCulture, _hideWithKey, showHide );

    private string SizeBody( string? red, string larger, string smaller )
    {
        if ( red is null )
        {
            return string.Format( CultureInfo.InvariantCulture, _size, larger, smaller );
        }

        return string.Format( CultureInfo.InvariantCulture, _both, red, larger, smaller );
    }

    public override string Position( int position, int count ) => string.Format( CultureInfo.InvariantCulture, _position, position, count );

    public override string Tip( string key, string command ) => string.Format( CultureInfo.InvariantCulture, _tip, key, command );

    public override string PaletteTip( string key, string command ) => string.Format( CultureInfo.InvariantCulture, _paletteTip, key, command );
}
