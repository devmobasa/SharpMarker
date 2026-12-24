using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

public sealed partial class TourText
{
    internal const int IntegrationPartCount = 3;

    /// <summary>Each step in order, with the goals that finish it and the command whose key a goal shows beside it.</summary>
    private static readonly (TourStepId Step, (TourGoal Goal, string? Command)[] Goals)[] StepGoals =
    [
        (TourStepId.DrawAndUndo, [(TourGoal.Draw, null), (TourGoal.Undo, CommandNames.Undo)]),
        (TourStepId.ColourAndSize, [(TourGoal.Color, null), (TourGoal.Size, null)]),
        (TourStepId.Menus, [(TourGoal.Menu, null)]),
        (TourStepId.FindAnything, [(TourGoal.Palette, CommandNames.OpenCommandPalette), (TourGoal.Help, CommandNames.ToggleHelp)]),
        (TourStepId.HideAndComeBack, [(TourGoal.Hide, CommandNames.Exit)])
    ];

    private ImmutableArray<TourStep> _steps;

    private FrozenDictionary<int, string>? _bodies;

    private TourStep? _backgroundStep;

    public required IReadOnlyDictionary<TourStepId, string> TitleCaptions { get; init; }

    public required IReadOnlyDictionary<TourGoal, string> GoalCaptions { get; init; }

    public required IReadOnlyDictionary<TourStepId, string> BodyCaptions { get; init; }

    public required IReadOnlyDictionary<DiscoveryTip, string> DiscoveryMessages { get; init; }

    public required string PlainBody { get; init; }

    public required string RedBodyFormat { get; init; }

    public required string SizeBodyFormat { get; init; }

    public required string BothBodyFormat { get; init; }

    public required string DrawPlainBody { get; init; }

    public required string DrawAndClearBodyFormat { get; init; }

    public required string HideWithKeyBodyFormat { get; init; }

    public required string HidePlainBody { get; init; }

    public required string PositionFormat { get; init; }

    public required string TipFormat { get; init; }

    public required string PaletteTipFormat { get; init; }

    public required string TouchTapUndo { get; init; }

    public required string Completed { get; init; }

    public required string Skipped { get; init; }

    public required string Finish { get; init; }

    public required string Next { get; init; }

    public required string Back { get; init; }

    public required string ReadyTitle { get; init; }

    public required string ReadyBody { get; init; }

    public required string ReadyAtLogin { get; init; }

    public required string ShowHideOverlay { get; init; }

    public required string Unbound { get; init; }

    public required string TryAgain { get; init; }

    public required string SetupPosition { get; init; }

    public required string PermissionTitle { get; init; }

    public required string PermissionBody { get; init; }

    public required string PermissionAllow { get; init; }

    public required string ImportTitle { get; init; }

    public required string ImportCopied { get; init; }

    public required string ImportCopyCommand { get; init; }

    public required string ImportCopyPrompt { get; init; }

    public required string ImportSkip { get; init; }

    public required string ImportPreviewFormat { get; init; }

    public required string ImportPromptFormat { get; init; }

    public required string IntegrationProgressFormat { get; init; }

    public required string PracticeBoard { get; init; }

    public required string PracticeSample { get; init; }

    public required string ContinueHintFormat { get; init; }

    public required string Skip { get; init; }

    public required string GotIt { get; init; }

    public required string BackgroundBody { get; init; }

    public required string IntegrationSetup { get; init; }

    public required string BackgroundLater { get; init; }

    public required string BackgroundDaemonDisabled { get; init; }

    public required string BackgroundSucceededFormat { get; init; }

    public required string BackgroundFailedFormat { get; init; }

    internal ImmutableArray<TourStep> Steps
    {
        get
        {
            if ( _steps.IsDefault )
            {
                _steps = BuildSteps( TitleCaptions, GoalCaptions );
            }

            return _steps;
        }
    }

    /// <summary>
    /// Each step's text by its index, except those that <see cref="DrawBody"/>, <see cref="ColorAndSizeBody"/> and <see cref="HideBody"/> compose.
    /// </summary>
    public IReadOnlyDictionary<int, string> Bodies => _bodies ??= BuildBodies( BodyCaptions );

    internal TourStep BackgroundStep => _backgroundStep ??= new( IntegrationProgress( 0 ), [], true );

    /// <summary>What to try first, and the key that clears everything, since it is a plain letter beside other keys.</summary>
    /// <param name="clear">The key that clears all drawings, or null when there is none.</param>
    public string DrawBody( string? clear ) =>
        clear is null ? DrawPlainBody : string.Format( CultureInfo.InvariantCulture, DrawAndClearBodyFormat, clear );

    public string ColorAndSizeBody( string? red, string? larger, string? smaller )
    {
        if ( larger is not null && smaller is not null )
        {
            return SizeBody( red, larger, smaller );
        }

        return red is null ? PlainBody : string.Format( CultureInfo.InvariantCulture, RedBodyFormat, red );
    }

    /// <summary>How to hide the overlay and bring it back.</summary>
    /// <param name="showHide">The desktop's shortcut that opens the overlay, or null when there is none.</param>
    public string HideBody( string? showHide ) =>
        showHide is null ? HidePlainBody : string.Format( CultureInfo.InvariantCulture, HideWithKeyBodyFormat, showHide );

    public string Position( int position, int count ) =>
        string.Format( CultureInfo.InvariantCulture, PositionFormat, position, count );

    public string Tip( string key, string command ) =>
        string.Format( CultureInfo.InvariantCulture, TipFormat, key, command );

    public string PaletteTip( string key, string command ) =>
        string.Format( CultureInfo.InvariantCulture, PaletteTipFormat, key, command );

    public string ImportPreview( int settings, int drawings ) =>
        string.Format( CultureInfo.InvariantCulture, ImportPreviewFormat, settings, drawings );

    public string ImportPrompt( string command, string dryRun ) =>
        string.Format( CultureInfo.InvariantCulture, ImportPromptFormat, command, dryRun );

    public string IntegrationProgress( int done ) =>
        string.Format( CultureInfo.InvariantCulture, IntegrationProgressFormat, done, IntegrationPartCount );

    public string ContinueHint( string action ) =>
        string.Format( CultureInfo.InvariantCulture, ContinueHintFormat, action );

    public string TouchGestures( bool tapUndo )
    {
        var zoom = DiscoveryMessages[DiscoveryTip.TouchGestures];

        return tapUndo ? string.Join( ' ', zoom, TouchTapUndo ) : zoom;
    }

    public string BackgroundSucceeded( string path ) =>
        string.Format( CultureInfo.InvariantCulture, BackgroundSucceededFormat, path );

    public string BackgroundFailed( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, BackgroundFailedFormat, reason );

    private string SizeBody( string? red, string larger, string smaller )
    {
        if ( red is null )
        {
            return string.Format( CultureInfo.InvariantCulture, SizeBodyFormat, larger, smaller );
        }

        return string.Format( CultureInfo.InvariantCulture, BothBodyFormat, red, larger, smaller );
    }

    private static ImmutableArray<TourStep> BuildSteps( IReadOnlyDictionary<TourStepId, string> titles,
        IReadOnlyDictionary<TourGoal, string> goals ) => [.. StepGoals.Select( step => Step( titles[step.Step], step.Goals, goals ) )];

    private static TourStep Step( string title, (TourGoal Goal, string? Command)[] tasks, IReadOnlyDictionary<TourGoal, string> goals ) =>
        new( title, [.. tasks.Select( task => new TourTask( task.Goal, goals[task.Goal], task.Command ) )] );

    private static FrozenDictionary<int, string> BuildBodies( IReadOnlyDictionary<TourStepId, string> bodies )
    {
        var texts = new Dictionary<int, string>( );
        for ( var index = 0; index < StepGoals.Length; index++ )
        {
            var step = StepGoals[index].Step;
            if ( HasFixedBody( step ) )
            {
                texts[index] = bodies[step];
            }
        }

        return texts.ToFrozenDictionary( );
    }

    /// <summary>The texts of these three steps name the configured keys, so they have no fixed text.</summary>
    private static bool HasFixedBody( TourStepId step ) => step is not (TourStepId.DrawAndUndo or TourStepId.ColourAndSize or TourStepId.HideAndComeBack);
}
