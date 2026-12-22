using System.Collections.Frozen;
using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Notices;

namespace SharpMarker.Interaction.Localization;

/// <summary>The tour's steps, in order: the key list each language names the step titles and texts by.</summary>
internal enum TourStepId
{
    DrawAndUndo, ColourAndSize, Menus, FindAnything, HideAndComeBack
}

public abstract partial class TourText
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

    /// <param name="transform">The language's construction-time transform, applied once to each text.</param>
    /// <param name="titles">The language's title for each step.</param>
    /// <param name="goals">The language's label for each goal.</param>
    /// <param name="bodies">The language's text for each step that has a fixed one.</param>
    /// <param name="discovery">The language's message for each discovery tip.</param>
    private protected TourText( Func<string, string>? transform, IReadOnlyDictionary<TourStepId, string> titles,
        IReadOnlyDictionary<TourGoal, string> goals, IReadOnlyDictionary<TourStepId, string> bodies, IReadOnlyDictionary<DiscoveryTip, string> discovery )
    {
        transform ??= static value => value;
        Steps = BuildSteps( transform, titles, goals );
        Bodies = BuildBodies( transform, bodies );
        DiscoveryMessages = Enum.GetValues<DiscoveryTip>( ).ToFrozenDictionary( tip => tip, tip => transform( discovery[tip] ) );
    }

    internal ImmutableArray<TourStep> Steps { get; }

    /// <summary>
    /// Each step's text by its index, except those that <see cref="DrawBody"/>, <see cref="ColorAndSizeBody"/> and <see cref="HideBody"/> compose.
    /// </summary>
    public IReadOnlyDictionary<int, string> Bodies { get; }

    /// <summary>What to try first, and the key that clears everything, since it is a plain letter beside other keys.</summary>
    /// <param name="clear">The key that clears all drawings, or null when there is none.</param>
    public abstract string DrawBody( string? clear );

    public abstract string ColorAndSizeBody( string? red, string? larger, string? smaller );

    /// <summary>How to hide the overlay and bring it back.</summary>
    /// <param name="showHide">The desktop's shortcut that opens the overlay, or null when there is none.</param>
    public abstract string HideBody( string? showHide );

    public abstract string Position( int position, int count );

    public abstract string Tip( string key, string command );

    public abstract string PaletteTip( string key, string command );

    public abstract string Completed { get; }

    public abstract string Skipped { get; }

    public abstract string Finish { get; }

    public abstract string Next { get; }

    public abstract string Back { get; }

    public abstract string ReadyTitle { get; }

    public abstract string ReadyBody { get; }

    public abstract string ReadyAtLogin { get; }

    public abstract string ShowHideOverlay { get; }

    public abstract string Unbound { get; }

    public abstract string TryAgain { get; }

    public abstract string SetupPosition { get; }

    public abstract string PermissionTitle { get; }

    public abstract string PermissionBody { get; }

    public abstract string PermissionAllow { get; }

    public abstract string ImportTitle { get; }

    public abstract string ImportCopied { get; }

    public abstract string ImportCopyCommand { get; }

    public abstract string ImportCopyPrompt { get; }

    public abstract string ImportSkip { get; }

    public abstract string ImportPreview( int settings, int drawings );

    public abstract string ImportPrompt( string command, string dryRun );

    public abstract string IntegrationProgress( int done );

    public abstract string PracticeBoard { get; }

    public abstract string PracticeSample { get; }


    public abstract string ContinueHint( string action );

    public abstract string Skip { get; }

    public abstract string GotIt { get; }

    private static ImmutableArray<TourStep> BuildSteps( Func<string, string> transform, IReadOnlyDictionary<TourStepId, string> titles,
        IReadOnlyDictionary<TourGoal, string> goals ) => [.. StepGoals.Select( step => Step( transform, titles[step.Step], step.Goals, goals ) )];

    private static TourStep Step( Func<string, string> transform, string title, (TourGoal Goal, string? Command)[] tasks,
        IReadOnlyDictionary<TourGoal, string> goals ) =>
        new( transform( title ), [.. tasks.Select( task => new TourTask( task.Goal, transform( goals[task.Goal] ), task.Command ) )] );

    private static FrozenDictionary<int, string> BuildBodies( Func<string, string> transform, IReadOnlyDictionary<TourStepId, string> bodies )
    {
        var texts = new Dictionary<int, string>( );
        for ( var index = 0; index < StepGoals.Length; index++ )
        {
            var step = StepGoals[index].Step;
            if ( HasFixedBody( step ) )
            {
                texts[index] = transform( bodies[step] );
            }
        }

        return texts.ToFrozenDictionary( );
    }

    /// <summary>The texts of these three steps name the configured keys, so they have no fixed text.</summary>
    private static bool HasFixedBody( TourStepId step ) => step is not (TourStepId.DrawAndUndo or TourStepId.ColourAndSize or TourStepId.HideAndComeBack);
}
