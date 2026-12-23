using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Notices;

internal sealed partial class Onboarding
{
    private const int PracticeStepCount = 2;

    internal Session? SessionBeforePractice => _practice.DocumentForSave;

    internal string? FileActionRefusal => SessionBeforePractice is null ? null : UiText.SessionActions.SkipTourFirst;

    internal Availability CommandAvailability( CommandDef command, CommandContext context )
    {
        if ( UsesDrawingFilesOrClipboard( command ) && SessionBeforePractice is not null )
        {
            return new( RefusalReason.Busy, context.UiText.SessionActions.SkipTourFirst );
        }

        return command.CanRun( context );
    }

    private static bool UsesDrawingFilesOrClipboard( CommandDef command ) =>
        command.Operation is { UsesDrawingFilesOrClipboard: true } || command.Name is CommandNames.SaveSession or CommandNames.SaveSanitizedCopy;

    internal bool RefuseFileAction( )
    {
        if ( FileActionRefusal is not { } refusal )
        {
            return false;
        }

        State.Notices.Tell( refusal );

        return true;
    }

    private Outcome SettlePractice( )
    {
        var wanted = _showing && Touring && _saved.Step < PracticeStepCount && !ChromeHidden && owner.Publisher.Question is null;

        return _practice.Settle( wanted, wanted && SessionBeforePractice is null && Quiet && !ModalOpen );
    }

    internal Outcome EndPractice( ) => _practice.Restore( );

    internal void ReloadDrawingBeforePractice( DrawingConfig previous, DrawingConfig drawing ) => _practice.ReloadDrawingSettings( previous, drawing );

    /// <summary>Whether the tour runs, and from what baseline; only <see cref="Tour"/> changes it.</summary>
    private TourRun _tour = TourRun.Idle;

    private bool _automaticTourDeferred;

    /// <summary>The tool settings last compared with those the tour started with, so an input that changes none compares nothing.</summary>
    private ToolSettings? _compared;

    internal void SetAutomaticTourDeferred( bool deferred ) => _automaticTourDeferred = deferred;

    /// <summary>Starts the tour over from its first step; Replay the tour runs it even with hints off.</summary>
    internal Outcome ReplayTour( )
    {
        var previous = EndPractice( );

        Load( OnboardingLoadEvent.TourReplayed );
        ChangeTourCard( _saved with { Tour = TourProgress.Pending, Step = 0, Goals = [] } );
        Start( replayed: true );

        return previous.Combine( Outcome.Consumed );
    }

    /// <summary>The tour starts, by itself or replayed, from the tools as they are now; a tip waiting or showing gives way to it.</summary>
    private void Start( bool replayed )
    {
        var tools = State.Session.Tools;
        var baseline = new TourBaseline( tools.Styles, tools.Text.Size, tools.Redaction.Strength, State.NextNoteColor );

        Tour( replayed ? new TourEvent.Replayed( baseline ) : new TourEvent.Started( baseline ) );
        _compared = null;
        _tip = null;
        State.Surfaces.Remove( ShortcutTipSurface.SurfaceId );
        Advance( Math.Min( _saved.Step, Steps.Length - 1 ) );
    }

    internal void Back( ) => Move( Math.Max( 0, Math.Min( _saved.Step, Steps.Length - 1 ) - 1 ) );

    internal Outcome Continue( )
    {
        if ( BackgroundStep )
        {
            return AnswerBackground( false );
        }

        if ( ImportStep )
        {
            AnswerImport( );

            return Outcome.Consumed;
        }

        Advance( _saved.Step + 1 );

        return Outcome.Consumed;
    }

    /// <summary>Skip tour or Shift+Escape on the card.</summary>
    internal void Skip( ) => Finish( TourProgress.Skipped );

    /// <summary>
    /// Shift+Escape while the card shows skips the tour, before any key binding, a text being typed or a playback sees it; the text stays
    /// open, and a playback stops as for any key.
    /// </summary>
    internal Outcome SkipFromKey( )
    {
        var halted = owner.Playback.Running ? owner.Playback.Stop( ) : Outcome.Ignored;
        Skip( );

        return halted
            .Combine( Settle( ) )
            .Combine( Outcome.Consumed );
    }

    internal void Meet( TourGoal goal, bool counts = true )
    {
        if ( !counts || owner.Publisher.Question is not null || !Touring || Met( goal ) )
        {
            return;
        }

        _saved = _saved with { Goals = _saved.Goals.Add( goal.ToString( ) ) };
        _dirty = true;
        Advance( _saved.Step );
    }

    /// <summary>
    /// A property of a shape that changed meets its goal when it is a colour or a size, as a tool's change does: a fill or a note's background
    /// is a colour too, and a text's font size, a redaction's strength and a callout's radius are sizes.
    /// </summary>
    internal void Styled( string property )
    {
        if ( property is DomainTokens.DrawingPropertyNames.Stroke or DomainTokens.DrawingPropertyNames.Fill or DomainTokens.DrawingPropertyNames.Background )
        {
            Meet( TourGoal.Color );
        }
        else if ( IsSize( property ) )
        {
            Meet( TourGoal.Size );
        }
    }

    private static bool IsSize( string property ) =>
        property is DomainTokens.DrawingPropertyNames.Width or DomainTokens.DrawingPropertyNames.FontSize or DomainTokens.DrawingPropertyNames.Strength or
            DomainTokens.DrawingPropertyNames.Radius;

    private void ObserveTourStyles( )
    {
        if ( owner.Publisher.Question is not null )
        {
            return;
        }

        var tools = State.Session.Tools;
        if ( _tour is RunningTour { Started: var started } && !ReferenceEquals( tools, _compared ) && (!Met( TourGoal.Color ) || !Met( TourGoal.Size )) )
        {
            _compared = tools;

            // A redaction's size is its strength.
            if ( tools.Text.Size != started.TextSize || tools.Redaction.Strength != started.Strength )
            {
                Meet( TourGoal.Size );
            }

            foreach ( var (tool, style) in tools.Styles )
            {
                if ( started.Styles.TryGetValue( tool, out var was ) )
                {
                    if ( was.Stroke != style.Stroke || was.Fill != style.Fill )
                    {
                        Meet( TourGoal.Color );
                    }

                    if ( was.Width != style.Width )
                    {
                        Meet( TourGoal.Size );
                    }
                }
            }
        }

        // The next note's colour is the overlay's, not a tool's: chosen before a note is typed, it is a colour change too.
        if ( _tour is RunningTour { Started: var chosen } && State.NextNoteColor != chosen.NoteColor )
        {
            Meet( TourGoal.Color );
        }

    }

    /// <summary>Steps whose tasks are all done are passed over; past the last, the tour is complete.</summary>
    private void Advance( int step )
    {
        while ( step < Steps.Length && !Steps[step].RequiresAnswer &&
                Steps[step]
                    .Tasks.All( task => Met( task.Goal ) ) )
        {
            step++;
        }

        Move( step );
    }

    private void Move( int step )
    {
        if ( step >= Steps.Length )
        {
            Finish( TourProgress.Completed );

            return;
        }

        if ( step != _saved.Step )
        {
            ChangeTourCard( _saved with { Step = step } );
        }
    }

    private void Finish( TourProgress how )
    {
        if ( !Tour( TourEvent.Finish ) )
        {
            return;
        }

        ChangeTourCard( _saved with { Tour = how, Step = 0, Goals = [] } );
        State.Notices.Tell( how == TourProgress.Completed ? UiText.Tour.Completed : UiText.Tour.Skipped );
    }

    /// <summary>The only writer of the tour's run; true when the change moved it.</summary>
    private bool Tour( TourEvent change )
    {
        var next = _tour.After( change );
        if ( ReferenceEquals( next, _tour ) )
        {
            return false;
        }

        _tour = next;

        return true;
    }
}
